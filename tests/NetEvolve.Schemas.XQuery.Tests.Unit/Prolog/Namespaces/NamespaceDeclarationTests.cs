namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using System.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class NamespaceDeclarationTests
{
    private const string Document = "<a xmlns=\"urn:x\"><b/><b/></a>";

    [Test]
    [Arguments("declare namespace p = \"http://www.w3.org/2001/XMLSchema\"; p:integer(\"12\") + 1", "13")]
    [Arguments("declare namespace p = \"urn:a\"; string(namespace-uri-from-QName(xs:QName(\"p:x\")))", "urn:a")]
    [Arguments("declare namespace p = \"  urn:a  \"; string(namespace-uri-from-QName(xs:QName(\"p:x\")))", "urn:a")]
    [Arguments("declare namespace p = \"urn:a\"; declare namespace q = \"urn:a\"; 1", "1")]
    [Arguments(
        "declare namespace pr\u00e9 = \"urn:a\"; string(namespace-uri-from-QName(xs:QName(\"pr\u00e9:x\")))",
        "urn:a"
    )]
    public async Task DeclareNamespace_BindsThePrefixInTheBody(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task DeclareNamespace_PredeclaredPrefixesOtherThanXml_MayBeRedeclared()
    {
        // XQuery 1.0, 4.13: only xml and xmlns are reserved; xs, xsi, fn and local can be bound again (QT3 namespaceDecl-9 to namespaceDecl-13).
        await Assert
            .That(
                Run(
                    "declare namespace xs = \"urn:1\"; declare namespace xsi = \"urn:2\"; declare namespace fn = \"urn:3\"; declare namespace local = \"urn:4\"; 1"
                )
            )
            .IsEqualTo(("1", string.Empty));
        await Assert
            .That(Run("declare namespace local = \"urn:4\"; string(namespace-uri-from-QName(xs:QName(\"local:f\")))"))
            .IsEqualTo(("urn:4", string.Empty));
    }

    [Test]
    [Arguments("declare namespace xml = \"urn:a\"; 1")]
    [Arguments("declare namespace xml = \"\"; 1")]
    [Arguments("declare namespace xmlns = \"urn:a\"; 1")]
    [Arguments("declare namespace p = \"http://www.w3.org/XML/1998/namespace\"; 1")]
    [Arguments("declare namespace p = \"http://www.w3.org/2000/xmlns/\"; 1")]
    [Arguments("declare default element namespace \"http://www.w3.org/XML/1998/namespace\"; 1")]
    [Arguments("declare default function namespace \"http://www.w3.org/2000/xmlns/\"; 1")]
    public async Task DeclareNamespace_ReservedPrefixOrNamespace_RaisesXQST0070(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0070");

    [Test]
    public async Task DeclareNamespace_EmptyUri_RemovesThePredeclaredBinding()
    {
        await Assert.That(Run("declare namespace local = \"\"; local:f()").Code).IsEqualTo("XPST0081");
        await Assert.That(Run("declare namespace fn = \"\"; fn:count(1)").Code).IsEqualTo("XPST0081");
        await Assert.That(Run("declare namespace fn = \"\"; count(1)")).IsEqualTo(("1", string.Empty));
    }

    [Test]
    [Arguments("declare namespace p = \"urn:a\"; declare namespace p = \"urn:b\"; 1")]
    [Arguments("declare namespace p = \"\"; declare namespace p = \"\"; 1")]
    [Arguments("declare namespace p = \"urn:a\"; declare namespace p = \"urn:a\"; declare namespace q = \"urn:q\"; 1")]
    public async Task DeclareNamespace_SamePrefixTwice_RaisesXQST0033(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0033");

    [Test]
    public async Task DeclareNamespace_PrefixOfThePredeclaredSet_IsNoDuplicateOfThePredeclaration() =>
        await Assert.That(Run("declare namespace xs = \"urn:a\"; 1")).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare namespace p = \"%zz\"; 1")]
    [Arguments("declare default element namespace \"%zz\"; 1")]
    [Arguments("declare default function namespace \"http://x/%2\"; 1")]
    public async Task UriLiteral_NotInTheLexicalSpaceOfAnyUri_RaisesXQST0046(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0046");

    [Test]
    [Arguments("declare namespace = \"urn:a\"; 1")]
    [Arguments("declare namespace p:q = \"urn:a\"; 1")]
    [Arguments("declare namespace p \"urn:a\"; 1")]
    [Arguments("declare namespace p = urn:a; 1")]
    [Arguments("declare namespace p = \"urn:a\" 1")]
    [Arguments("declare namespace 1p = \"urn:a\"; 1")]
    [Arguments("declare default element namespace; 1")]
    [Arguments("declare default element \"urn:a\"; 1")]
    [Arguments("declare default namespace \"urn:a\"; 1")]
    public async Task Declaration_NotInTheGrammar_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task DefaultElementNamespace_AppliesToUnprefixedQNames()
    {
        await Assert
            .That(
                Run(
                    "declare default element namespace \"http://example.com/\"; string(namespace-uri-from-QName(xs:QName(\"localName\")))"
                )
            )
            .IsEqualTo(("http://example.com/", string.Empty));
        await Assert
            .That(
                Run("declare default element namespace \"\"; string(namespace-uri-from-QName(xs:QName(\"localName\")))")
            )
            .IsEqualTo((string.Empty, string.Empty));
    }

    [Test]
    public async Task DefaultElementNamespace_AppliesToNameTestsOfPathSteps()
    {
        await Assert.That(Count("declare default element namespace \"urn:x\"; count(/a/b)")).IsEqualTo(2);
        await Assert.That(Count("count(/a/b)")).IsEqualTo(0);
        await Assert.That(Count("declare default element namespace \"urn:y\"; count(/a/b)")).IsEqualTo(0);
        await Assert.That(Count("declare default element namespace \"urn:y\"; count(/*:a/*:b)")).IsEqualTo(2);
        await Assert.That(Count("declare default element namespace \"\"; count(/a/b)")).IsEqualTo(0);
    }

    [Test]
    public async Task DefaultElementNamespace_DoesNotApplyToAttributeNames() =>
        await Assert
            .That(Count("declare default element namespace \"urn:x\"; count(/a/@id)", "<a xmlns=\"urn:x\" id=\"1\"/>"))
            .IsEqualTo(1);

    [Test]
    public async Task DefaultFunctionNamespace_AppliesToUnprefixedFunctionCalls()
    {
        await Assert
            .That(Run("declare default function namespace \"http://www.w3.org/2001/XMLSchema\"; integer(\"12\") + 1"))
            .IsEqualTo(("13", string.Empty));
        await Assert
            .That(Run("declare default function namespace \"urn:none\"; count((1, 2))").Code)
            .IsEqualTo("XPST0017");
        await Assert
            .That(Run("declare default function namespace \"urn:none\"; fn:count((1, 2))"))
            .IsEqualTo(("2", string.Empty));
    }

    [Test]
    public async Task DeclarationsOfOnePrologAreAllInForceWhateverTheirOrder() =>
        await Assert
            .That(
                Run(
                    "declare default function namespace \"http://www.w3.org/2001/XMLSchema\"; declare default element namespace \"urn:e\"; declare namespace p = \"urn:p\"; integer(\"1\") + 1, fn:string(fn:namespace-uri-from-QName(xs:QName(\"p:x\"))), fn:string(fn:namespace-uri-from-QName(xs:QName(\"x\")))"
                )
            )
            .IsEqualTo(("2 urn:p urn:e", string.Empty));

    [Test]
    public async Task Prolog_DoesNotChangeTheStaticContextOfTheCaller()
    {
        var caller = XPathStaticContext.Default;

        var result = XQueryCompiler.TryCompile(
            "declare default element namespace \"urn:x\"; declare namespace p = \"urn:p\"; 1",
            caller
        );

        await Assert.That(result.Success).IsTrue();
        await Assert.That(caller.DefaultElementNamespace).IsNull();
        await Assert.That(caller.DefaultFunctionNamespace).IsEqualTo("http://www.w3.org/2005/xpath-functions");
    }

    [Test]
    public async Task Prolog_OnTopOfTheCallersContext_KeepsItsBindingsAndLetsTheQueryOverrideThem()
    {
        var caller = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("host", "urn:host")
            .WithNamespace("shared", "urn:from-host")
            .Build();

        var result = XQueryCompiler.TryCompile(
            "declare namespace shared = \"urn:from-query\"; string(namespace-uri-from-QName(xs:QName(\"host:a\"))), string(namespace-uri-from-QName(xs:QName(\"shared:a\")))",
            caller
        );

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(result.Program!.Evaluate(context))).IsEqualTo("urn:host urn:from-query");
    }

    private static int Count(string query, string document = Document)
    {
        var compiled = XQueryCompiler.TryCompile(query);
        if (!compiled.Success)
        {
            throw new XPathException(compiled.Diagnostic);
        }

        var xml = new XmlDocument { PreserveWhitespace = true, XmlResolver = null! };
        xml.LoadXml(document);
        var tree = XmlInterop.FromXmlDocument(xml, new XmlInteropOptions(true, true));
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));
        _ = compiled.Program!.Evaluate(context)[0].TryGetInteger(out var count);
        return (int)count;
    }
}
