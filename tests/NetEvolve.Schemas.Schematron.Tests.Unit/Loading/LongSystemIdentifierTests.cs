namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// A system identifier beyond the length limit of <see cref="Uri"/> (net9 and .NET Framework) survives the internal tree builds (#1985).
/// </summary>
public class LongSystemIdentifierTests
{
    private static readonly string LongId = "data:application/xml," + new string('a', 70_000);

    private static string Evaluate(string expression, in XdmItem item)
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(in item);
        var result = XPathExpression.Compile(expression).Evaluate(context);
        return result.Count == 1 && result[0].TryGetString(out var text) ? text! : string.Empty;
    }

    private static XmlNode Include(string xml)
    {
        var resolver = new XIncludeResolver(new FakeResources(), ValidationLimits.Default, IncludeProblems.Codes);
        var document = XmlDocumentLoader.Load(xml.AsSpan()).Document;
        var ok = resolver.TryResolve(
            document,
            LongId,
            IncludeProblems.Sink(new FakeProblemSink()),
            CancellationToken.None,
            out var result
        );
        return ok ? result : throw new InvalidOperationException("The resolution must succeed.");
    }

    [Test]
    public async Task QueryBinding_StaticContext_KeepsTheSchemaBaseUri()
    {
        var scope = new QueryStaticScope([], [], LongId, SchematronEdition.Iso2016);
        var statics = XPathQueryBinding.CreateStaticContext(scope, xpath10Compatibility: false);
        using var context = new XPathEvaluationContext();

        var result = XPathExpression.Compile("string(static-base-uri())", statics).Evaluate(context);

        _ = result[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo(LongId);
    }

    [Test]
    public async Task XInclude_Result_KeepsTheDocumentUri()
    {
        var result = XdmItem.FromNode(new XPathNode(Include("<a xmlns:xi=\"http://www.w3.org/2001/XInclude\"/>")));

        await Assert.That(Evaluate("string(document-uri(.))", in result)).IsEqualTo(LongId);
    }

    [Test]
    public async Task StripSpace_Copy_KeepsTheDocumentUri()
    {
        var table = new XsltWhitespaceTable.Builder();
        table.Add(new XsltWhitespaceDeclaration(true, [XsltWhitespaceTest.Any()]), 1);
        var tree = (Xml.Model.XmlDocumentTree)Include("<a> <b/> </a>").Tree!;

        var stripped = XdmItem.FromNode(new XPathNode(XsltWhitespaceStripper.Strip(tree, table.Build()).Document));

        await Assert.That(Evaluate("string(document-uri(.))", in stripped)).IsEqualTo(LongId);
    }

    [Test]
    public async Task LetContent_Tree_KeepsTheBaseUri()
    {
        var names = XmlDocumentLoader.Load("<a/>".AsSpan()).Names;

        var built = LetContentTree.TryBuild(names, [], out var document, out _, LongId);

        await Assert.That(built).IsTrue();
        await Assert.That(Evaluate("string(base-uri(.))", in document)).IsEqualTo(LongId);
    }
}
