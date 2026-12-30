namespace NetEvolve.Schemas.XPath.Collations;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:compare</c> (Functions and Operators 1.0, 7.3.2): -1, 0, or 1 for the order of two strings in a collation, and the empty sequence
/// when an argument is the empty sequence. Without a collation argument the codepoint collation applies. The collation argument is
/// looked up in the registry (FOCH0002 when it is not registered) before the arguments are read, so an unknown collation is an error
/// also for an empty argument. Under XPath 4.0 the function takes any two comparable atomic values (<see cref="Xpath4Comparison"/>) and
/// an empty collation argument.
/// </summary>
/// <remarks>
/// The function registry binds the function to the collations of the static context (<see cref="CollationScope"/>): a relative collation
/// URI is resolved against the static base URI and a host collation is found. The function of the default catalog holds the built-in registry
/// and no base URI, so a relative URI is FOCH0002 there. Without a collation argument the default collation of the static context applies.
/// </remarks>
internal sealed class CompareFunction : TextFunction, ICollationAware
{
    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="CompareFunction"/> class over the built-in collations and no static base URI.</summary>
    public CompareFunction()
        : this(CollationRegistry.Default, null) { }

    /// <summary>Initializes a new instance of the <see cref="CompareFunction"/> class.</summary>
    /// <param name="registry">The collations a collation argument can name.</param>
    /// <param name="staticBaseUri">The static base URI against which a relative collation URI is resolved, <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    public CompareFunction(CollationRegistry registry, StaticBase staticBaseUri)
        : this(registry, staticBaseUri, false, [OptionalString, OptionalString, OneString]) { }

    private CompareFunction(
        CollationRegistry registry,
        StaticBase staticBaseUri,
        bool xpath4,
        XPathParameterType[] parameters
    )
        : base("compare", 2, 3, parameters)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _xpath4 = xpath4;

        Collations = new CollationScope(registry, staticBaseUri);
    }

    /// <summary>Creates the function of XPath 4.0, over the built-in collations and no static base URI.</summary>
    /// <returns>The function.</returns>
    public static CompareFunction CreateForXPath40() =>
        new(CollationRegistry.Default, null, true, [OptionalAtomic, OptionalAtomic, OptionalString]);

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002), or the values cannot be compared (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var collation = invocation.Collations.Resolve(arguments, 2);

        if (!arguments[0].IsEmpty && !arguments[1].IsEmpty)
        {
            int order;
            if (!_xpath4)
            {
                // A host collation may answer with any number; the function answers with the sign.
                order = Math.Sign(collation.Compare(Text(arguments[0]), Text(arguments[1])));
            }
            else if (
                !Xpath4Comparison.TryCompare(arguments[0][0], arguments[1][0], invocation.Context, collation, out order)
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            invocation.Result = XdmSequence.Create(XdmItem.FromInteger(order));
        }

        return XPathEvaluationStatus.Ok;
    }
}
