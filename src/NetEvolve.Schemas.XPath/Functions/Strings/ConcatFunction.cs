namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Nodes;

/// <summary>
/// <c>fn:concat</c> (Functions and Operators 1.0, 7.2.1): the string values of two or more arguments joined; an empty sequence counts
/// as the zero-length string. The declared parameter type of the last argument repeats for every further one (variadic).
/// </summary>
/// <remarks>
/// Functions and Operators 4.0 takes any number of arguments, none included, and each one is a sequence of atomic items (<c>xs:anyAtomicType*</c>) that
/// contributes all its items; that form is a function of its own, visible in XPath 4.0 only, and XPath 3.1 and lower keep the form above.
/// </remarks>
internal sealed class ConcatFunction : TextFunction
{
    private const int InitialBuffer = 256;

    private readonly bool _sequences;

    /// <summary>Initializes a new instance of the <see cref="ConcatFunction"/> class.</summary>
    /// <param name="sequences"><see langword="true"/> for the XPath 4.0 form, which takes any number of sequences of atomic items.</param>
    public ConcatFunction(bool sequences = false)
        : base(
            "concat",
            sequences ? 0 : 2,
            int.MaxValue,
            sequences ? [AtomicItems] : [OptionalAtomic, OptionalAtomic]
        ) => _sequences = sequences;

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _sequences ? XPathVersionMask.V40 : XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        Span<char> initial = stackalloc char[InitialBuffer];
        var builder = new TextBuilder(initial, invocation.Context.Limits);
        try
        {
            for (var i = 0; i < invocation.Arguments.Length; i++)
            {
                var argument = invocation.Arguments[i];
                for (var k = 0; k < argument.Count; k++)
                {
                    var item = argument[k];
                    builder.Append(StringFunction.OfAtomic(in item).AsSpan());
                }
            }

            Return(ref invocation, builder.ToString());
            return XPathEvaluationStatus.Ok;
        }
        finally
        {
            builder.Dispose();
        }
    }
}
