namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System;
using System.Collections.Generic;
using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>accumulator-before($name)</c> and <c>accumulator-after($name)</c> (XSLT 3.0 section 18.2.2): the pre-descent and the
/// post-descent value of an accumulator for the context node. The function holds immutable data only; the provider of the run is in
/// the host state slot (<see cref="XsltFunctionHost.Accumulators"/>), where a compiled expression that concurrent runs share finds it.
/// </summary>
/// <remarks>
/// A prefix of the name is resolved against the namespaces that the schema declares with <c>ns</c>, as the prefix of a stylesheet
/// function is; <c>Q{uri}local</c> needs no declaration. Without a context node the function is XPDY0002, with another item XPTY0004.
/// </remarks>
internal sealed class XsltAccumulatorFunction : XPathHostFunction
{
    private readonly bool _after;
    private readonly IReadOnlyList<SchematronNamespace> _namespaces;

    internal XsltAccumulatorFunction(bool after, IReadOnlyList<SchematronNamespace> namespaces)
        : base(XsltFunctionScope.Name(after ? "accumulator-after" : "accumulator-before"), 1, 1)
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        _after = after;
        _namespaces = namespaces;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The name is invalid, the accumulator is unknown (XTDE3340) or circular (XTDE3400), or a rule fails.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var provider = (invocation.Context.Host.HostState as XsltFunctionHost)?.Accumulators;
        if (provider is null)
        {
            return Fail(ref invocation, "XPDY0002", "No accumulator is available in this run.");
        }

        var item = invocation.Context.ContextItem;
        if (item is not { } context)
        {
            return Fail(ref invocation, "XPDY0002", "The context item is absent; accumulator values belong to a node.");
        }

        if (!context.TryGetNode(out var node))
        {
            return Fail(
                ref invocation,
                "XPTY0004",
                "The context item is not a node; accumulator values belong to a node."
            );
        }

        var arguments = invocation.Arguments;
        if (arguments[0].Count != 1 || !arguments[0][0].TryGetString(out var text) || !TryExpand(text!, out var name))
        {
            return Fail(ref invocation, "XTDE3340", "The accumulator name is not a valid QName or Q{uri}local name.");
        }

        name = XsltKeyTable.OwnerName(provider.Owner, name);
        if (provider.TryGet(in name, in node, _after, out var value) == QueryStatus.Ok)
        {
            invocation.Result = value;
            return XPathEvaluationStatus.Ok;
        }

        var problem = provider.GetProblem();
        return Fail(ref invocation, problem.Constraint ?? "FOER0000", problem.Message);
    }

    private static XPathEvaluationStatus Fail(ref XPathFunctionCall invocation, string code, string message)
    {
        invocation.Diagnostic = new XPathDiagnostic(new XPathErrorCode(code), XPathErrorKind.Dynamic, message, -1, 0);
        return XPathEvaluationStatus.Error;
    }

    private bool TryExpand(string text, out XPathQName name)
    {
        name = default;
        if (text.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = text.AsSpan().IndexOf('}');
            if (close < 0 || close == text.Length - 1)
            {
                return false;
            }

            name = new XPathQName(text.Substring(2, close - 2), text.Substring(close + 1));
            return true;
        }

        if (!XsltElementReader.TryParseQName(text, out var prefix, out var local))
        {
            return false;
        }

        if (prefix is null)
        {
            name = new XPathQName(string.Empty, local);
            return true;
        }

        for (var i = _namespaces.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_namespaces[i].Prefix, prefix, StringComparison.Ordinal))
            {
                name = new XPathQName(_namespaces[i].NamespaceName, local);
                return true;
            }
        }

        return false;
    }
}
