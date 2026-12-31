namespace NetEvolve.Schemas.XPath.Functions.Random;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:random-number-generator($seed as xs:anyAtomicType? := ()) as map(xs:string, item())</c> (Functions and Operators 3.1, 17.3): a map
/// with the entries <c>number</c> (an <c>xs:double</c> from 0 up to, not including, 1), <c>next</c> (a function that returns the next
/// generator), and <c>permute</c> (a function that returns its argument in a pseudo-random order). It exists from XPath 3.1 on. XPath 4.0 adds
/// the entry <c>take</c>, a function that returns the next <c>$count</c> numbers of the stream, the number of this generator first.
/// </summary>
/// <remarks>
/// The generator is SplitMix64 over a 64-bit state, so the same seed gives the same results on every target framework (<see cref="System.Random"/>
/// does not promise that). The state of a seed is the FNV-1a hash of its string value. The unseeded call uses the current dateTime of the
/// evaluation, which stays the same within one evaluation, so two unseeded calls of one evaluation agree.
/// </remarks>
internal sealed class RandomNumberGeneratorFunction : XPathFunction
{
    private static readonly string FunctionNamespace = XPathStaticContext.Default.DefaultFunctionNamespace;

    /// <summary>Initializes a new instance of the <see cref="RandomNumberGeneratorFunction"/> class.</summary>
    /// <param name="withSeed"><see langword="true"/> for the one-argument form.</param>
    /// <param name="version40"><see langword="true"/> for the form of XPath 4.0, whose map is labeled with its record type and has the <c>take</c> entry.</param>
    public RandomNumberGeneratorFunction(bool withSeed, bool version40 = false)
        : base(
            new XPathQName(FunctionNamespace, "random-number-generator"),
            withSeed ? 1 : 0,
            withSeed ? 1 : 0,
            withSeed ? [new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne)] : []
        ) => IsVersion40 = version40;

    /// <summary>Gets a value indicating whether the instance serves XPath 4.0.</summary>
    internal bool IsVersion40 { get; }

    /// <inheritdoc />
    public override XPathVersionMask Versions => IsVersion40 ? XPathVersionMask.V40 : XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var seed =
            invocation.Arguments.Length == 1 && !invocation.Arguments[0].IsEmpty
                ? StringFunction.OfAtomic(invocation.Arguments[0][0])
                : invocation.Context.CurrentDateTime.UtcTicks.ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                );

        invocation.Result = Generator(Hash(seed), IsVersion40).ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Creates the generator map for a state.</summary>
    /// <param name="state">The state.</param>
    /// <param name="labeled"><see langword="true"/> to label the map as <c>fn:random-number-generator-record</c> and add the <c>take</c> entry (XPath 4.0).</param>
    /// <returns>The map.</returns>
    internal static XdmMap Generator(ulong state, bool labeled = false)
    {
        var next = state;
        var number = ToDouble(Step(ref next));
        var map = XdmMap
            .Empty.Put(XdmItem.FromString("number"), XdmSequence.Create(XdmItem.FromDouble(number)))
            .Put(XdmItem.FromString("next"), XdmSequence.Create(XdmItem.FromFunction(new NextFunction(next, labeled))))
            .Put(XdmItem.FromString("permute"), XdmSequence.Create(XdmItem.FromFunction(new PermuteFunction(state))));
        if (!labeled)
        {
            return map;
        }

        return map.Put(XdmItem.FromString("take"), XdmSequence.Create(XdmItem.FromFunction(new TakeFunction(state))))
            .WithLabel(BuiltInRecordTypes.Get("random-number-generator-record"));
    }

    private static ulong Hash(string text)
    {
        var hash = 14695981039346656037UL;
        foreach (var c in text)
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return hash;
    }

    private static ulong Step(ref ulong state)
    {
        var z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static double ToDouble(ulong value) => (value >> 11) * (1.0 / (1UL << 53));

    private sealed class NextFunction(ulong state, bool labeled)
        : XdmFunction(
            null,
            new FunctionSignature(
                [],
                DeclaredResultTypes.Bind(labeled ? "fn:random-number-generator-record" : "map(xs:string, item())")
            )
        )
    {
        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
            Generator(state, labeled).ToSequence();
    }

    /// <summary><c>take($count as xs:nonNegativeInteger) as xs:double*</c>: the numbers of the next <c>$count</c> generators of the stream, this one first.</summary>
    private sealed class TakeFunction(ulong state)
        : XdmFunction(
            null,
            new FunctionSignature(
                [DeclaredResultTypes.Bind("xs:nonNegativeInteger")],
                DeclaredResultTypes.Bind("xs:double*")
            )
        )
    {
        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            var count = arguments[0];
            if (count.Count != 1 || !count[0].TryGetInteger(out var requested) || requested < 0)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            context.Limits.ThrowIfSequenceTooLarge(requested, default);
            var numbers = new XdmItem[(int)requested];
            var stream = state;
            for (var i = 0; i < numbers.Length; i++)
            {
                numbers[i] = XdmItem.FromDouble(ToDouble(Step(ref stream)));
            }

            return XdmSequence.Create(numbers);
        }
    }

    private sealed class PermuteFunction(ulong state)
        : XdmFunction(null, new FunctionSignature([SequenceTypeInfo.AnyItems], SequenceTypeInfo.AnyItems))
    {
        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            var input = arguments[0];
            var items = new XdmItem[input.Count];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = input[i];
            }

            // Fisher-Yates over a stream that is separate from the one of the number, so permute does not reveal the number.
            var stream = state ^ 0xD1B54A32D192ED03UL;
            for (var i = items.Length - 1; i > 0; i--)
            {
                var j = (int)(ToDouble(Step(ref stream)) * (i + 1));
                (items[i], items[j]) = (items[j], items[i]);
            }

            return XdmSequence.Create(items);
        }
    }
}
