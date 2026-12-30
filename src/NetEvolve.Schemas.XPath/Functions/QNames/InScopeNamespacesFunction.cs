namespace NetEvolve.Schemas.XPath.Functions.QNames;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:in-scope-namespaces($element as element()) as map((xs:NCName | enum('')), xs:anyURI)</c> (Functions and Operators 4.0): the
/// namespaces in scope on an element, keyed by prefix, the default namespace by the zero-length string and <c>xml</c> always.
/// </summary>
internal sealed class InScopeNamespacesFunction : QNameFunction
{
    /// <summary>Initializes a new instance of the <see cref="InScopeNamespacesFunction"/> class.</summary>
    public InScopeNamespacesFunction()
        : base("in-scope-namespaces", 1, 1, [OneElement]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is no element (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var element = Element(invocation.Arguments[0]);
        var prefixes = InScopeNamespaces.Prefixes(in element);
        var map = XdmMap.Empty;
        for (var i = 0; i < prefixes.Count; i++)
        {
            _ = prefixes[i].TryGetString(out var prefix);
            _ = InScopeNamespaces.TryResolve(in element, prefix.AsSpan(), out var namespaceName);
            var key = prefix!.Length == 0 ? prefixes[i] : PrefixFromQNameFunction.NCNameItem(prefix);
            map = map.Put(key, XdmSequence.Create(XdmItem.FromAnyUri(namespaceName)));
        }

        invocation.Result = map.ToSequence();
        return XPathEvaluationStatus.Ok;
    }
}
