namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>Helpers for the direct constructor tests: a static context with prefixes and the evaluation of a query to its single node.</summary>
internal static class DirectTestSupport
{
    internal static XPathStaticContext Preserving()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("p", "urn:p").Build();
        DirectConstructorSettings.SetBoundarySpace(context, BoundarySpaceMode.Preserve);
        return context;
    }

    // The node a query returns, or the error code.
    internal static (XmlNode? Node, string Code) EvalNode(string query, XPathStaticContext? context = null)
    {
        var compiled = XQueryCompiler.TryCompile(query, context);
        if (!compiled.Success)
        {
            return (null, compiled.Diagnostic.Code);
        }

        try
        {
            using var evaluation = new XPathEvaluationContext();
            var result = compiled.Program!.Evaluate(evaluation);
            return result.Count == 1 && result[0].TryGetNode(out var node)
                ? (node.Node, string.Empty)
                : (null, "NONODE");
        }
        catch (XPathException failure)
        {
            return (null, failure.Diagnostic.Code);
        }
    }
}
