#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>Runs a main module under XQuery 3.0 and renders the result: a namespace node as <c>ns:prefix=uri</c>, any other item as its string value.</summary>
internal static class NamespaceTestSupport
{
    internal static (string Value, string Code) Eval(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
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
                var xml = node.Node;
                parts[i] =
                    xml.Kind == XmlNodeKind.Namespace
                        ? "ns:" + xml.Tree!.Names.GetString(xml.Name.Local) + "=" + xml.StringValue
                        : xml.StringValue.ToString();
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
}
