namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

/// <summary>Runs a main module and renders the result so that a test sees the constructed nodes: element and text nodes in markup, an attribute as <c>@name=value</c>, a document as <c>#doc(...)</c>.</summary>
internal static class ComputedTestSupport
{
    internal static XPathStaticContext WithPrefixes() =>
        XPathStaticContext.Default.ToBuilder().WithNamespace("p", "urn:p").WithNamespace("q", "urn:q").Build();

    internal static (string Value, string Code) Eval(
        string query,
        XPathStaticContext? context = null,
        XQueryVersion version = XQueryVersion.V10
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, context, version: version);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var evaluation = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(evaluation)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            if (item.TryGetNode(out var node))
            {
                parts[i] = RenderNode(node.Node);
            }
            else
            {
                parts[i] =
                    item.TryGetString(out var text) ? text!
                    : item.TryGetInteger(out var integer)
                        ? integer.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                    : item.ToString()!;
            }
        }

        return string.Join(" ", parts);
    }

    private static string RenderNode(XmlNode node)
    {
        switch (node.Kind)
        {
            case XmlNodeKind.Document:
                return "#doc(" + node.Dump() + ")";
            case XmlNodeKind.Attribute:
                var names = node.Tree!.Names;
                var name = node.Name;
                var local = names.GetString(name.Local);
                var qualified = name.Prefix.IsEmpty ? local : names.GetString(name.Prefix) + ":" + local;
                return new StringBuilder("@").Append(qualified).Append('=').Append(node.StringValue).ToString();
            default:
                return node.Dump();
        }
    }
}
