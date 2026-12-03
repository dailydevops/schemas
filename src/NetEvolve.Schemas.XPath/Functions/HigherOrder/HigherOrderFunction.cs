namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// A higher-order function of the <c>fn</c> namespace (Functions and Operators 3.1, 16): a name, a signature, and a body from
/// <see cref="HigherOrderBodies"/>. <c>fn:for-each</c>, <c>fn:filter</c>, the folds and <c>fn:for-each-pair</c> exist from XPath 3.0 on;
/// <c>fn:sort</c> and <c>fn:apply</c> from XPath 3.1 on.
/// </summary>
/// <remarks>
/// Limitation: a parameter of type <c>function(...)</c> or <c>array(*)</c> is declared as <c>item()</c> and checked by the body, so a wrong
/// argument, or a function item of the wrong arity, is XPTY0004 as the specification states; the callback is called with the types of its
/// own parameters, which is the function coercion of the specification for every callback that the specification admits.
/// </remarks>
internal sealed class HigherOrderFunction : XPathFunction, ICollationAware
{
    private static readonly string FunctionNamespace = XPathStaticContext.Default.DefaultFunctionNamespace;

    private readonly HigherOrderBody _body;
    private readonly XPathVersionMask _versions;

    /// <summary>Initializes a new instance of the <see cref="HigherOrderFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="parameters">The declared parameter types; their number is the maximum number of arguments.</param>
    /// <param name="versions">The versions of XPath that have the function.</param>
    /// <param name="body">The body.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="localName"/>, <paramref name="parameters"/>, or <paramref name="body"/> is <see langword="null"/>.</exception>
    public HigherOrderFunction(
        string localName,
        int minArity,
        XPathParameterType[] parameters,
        XPathVersionMask versions,
        HigherOrderBody body
    )
        : base(new XPathQName(FunctionNamespace, localName), minArity, parameters.Length, parameters)
    {
        ArgumentNullException.ThrowIfNull(body);

        _versions = versions;
        _body = body;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => _versions;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => _body(ref invocation);
}
