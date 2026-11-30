namespace NetEvolve.Schemas.XPath.Tests.Unit.Compatibility;

using System.Globalization;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The namespace axis (DEF-42, #54) is supported in every mode, as XPath 1.0 and the compatibility mode of XPath 2.0 require. Limitation:
/// the document model derives namespace nodes from declarations, so the implicit <c>xml</c> namespace node is not delivered.
/// </summary>
public class NamespaceAxisTests
{
    private const string Document = "<r xmlns:p=\"urn:p\" xmlns=\"urn:d\"><c xmlns:q=\"urn:q\"/></r>";

    [Test]
    [Arguments("namespace::*", true)]
    [Arguments("namespace::*", false)]
    [Arguments("/*:r/namespace::p", true)]
    [Arguments("/*:r/*:c/namespace::node()", true)]
    [Arguments("count(/*:r/namespace::*)", true)]
    [Arguments("count(/*:r/namespace::*)", false)]
    public async Task NamespaceAxis_Compiles_InEveryMode(string expression, bool compatibility)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithXPath10Compatibility(compatibility).Build();

        await Assert.That(XPathExpression.TryCompile(expression.AsSpan(), statics).Expression).IsNotNull();
    }

    [Test]
    [Arguments("count(/*:r/namespace::*)", "2")]
    [Arguments("count(/*:r/*:c/namespace::*)", "3")]
    [Arguments("count(/*:r/*:c/namespace::q)", "1")]
    [Arguments("count(/*:r/*:c/namespace::p)", "1")]
    [Arguments("count(/*:r/namespace::q)", "0")]
    [Arguments("string(/*:r/namespace::p)", "urn:p")]
    [Arguments("name(/*:r/namespace::p)", "p")]
    [Arguments("local-name(/*:r/namespace::p)", "p")]
    [Arguments("string(namespace-uri(/*:r/namespace::p))", "")]
    [Arguments("name(/*:r/namespace::p/..)", "r")]
    [Arguments("count(/*:r/namespace::* | /*:r/namespace::p)", "2")]
    [Arguments("count(/*:r/namespace::p/following::node())", "1")]
    [Arguments("count(/*:r/namespace::p/@*)", "0")]
    [Arguments("/*:r/namespace::p is /*:r/namespace::p", "true")]
    [Arguments("count(/*:r/*:c/namespace::*[1])", "1")]
    [Arguments("count(/*:r/namespace::*[local-name() = ''])", "1")]
    [Arguments("empty(node-name(/*:r/namespace::*[local-name() = '']))", "true")]
    [Arguments("local-name-from-QName(node-name(/*:r/namespace::p))", "p")]
    public async Task NamespaceAxis_Evaluates_OverTheInScopeNamespaces(string expression, string expected)
    {
        var tree = XmlDocumentLoader.Load(Document.AsSpan());
        var compiled = XPathExpression.Compile(expression, XPathStaticContext.Default);
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        var result = compiled.Evaluate(context);

        await Assert.That(result.Count == 0 ? string.Empty : Describe(result[0])).IsEqualTo(expected);
    }

    private static string Describe(XdmItem item) =>
        item.TryGetNode(out var node) ? node.Node.StringValue
        : item.TryGetBoolean(out var flag) ? (flag ? "true" : "false")
        : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
        : item.TryGetString(out var text) ? text ?? string.Empty
        : item.Kind.ToString();
}
