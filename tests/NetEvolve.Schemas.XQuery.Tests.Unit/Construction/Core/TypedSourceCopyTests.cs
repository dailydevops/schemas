namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

/// <summary>
/// XQTY0086 (XQuery 1.0, section 3.7.1.3): a node of a typed source whose typed value is namespace-sensitive cannot be copied
/// when <c>construction preserve</c> is in force and the namespace bindings do not travel with the copy.
/// </summary>
public class TypedSourceCopyTests
{
    private const string Source =
        "<r xmlns:p=\"urn:p\"><q>p:v</q><n>1</n><c><q>p:v</q></c><l>1 p:v</l><w><n>1</n></w><e a=\"1\" qa=\"p:v\"/></r>";

    private const string Modes = "declare construction preserve; declare copy-namespaces no-preserve, inherit; ";

    [Test]
    [Arguments(Modes + "<x>{ /r/q }</x>")]
    [Arguments(Modes + "<x>{ /r/c }</x>")]
    [Arguments(Modes + "<x>{ /r/l }</x>")]
    [Arguments(Modes + "<x>{ /r/e }</x>")]
    [Arguments(Modes + "<x>{ /r/e/@qa }</x>")]
    [Arguments(Modes + "element x { /r/q }")]
    [Arguments(Modes + "<x>{ /r }</x>")]
    [Arguments(Modes + "<x>{ / }</x>")]
    [Arguments("declare construction preserve; <x>{ /r/e/@qa }</x>")]
    [Arguments("declare construction preserve; declare copy-namespaces preserve, inherit; <x>{ /r/e/@qa }</x>")]
    public async Task Copy_OfANamespaceSensitiveTypedValue_RaisesXQTY0086(string query) =>
        await Assert.That(Run(query, typed: true)).IsEqualTo("XQTY0086");

    [Test]
    [Arguments("declare construction preserve; declare copy-namespaces preserve, inherit; <x>{ /r/q }</x>")]
    [Arguments("declare construction preserve; declare copy-namespaces preserve, no-inherit; <x>{ /r/c }</x>")]
    [Arguments("declare construction preserve; declare copy-namespaces preserve, inherit; <x>{ /r/e }</x>")]
    [Arguments("declare construction strip; declare copy-namespaces no-preserve, inherit; <x>{ /r/q }</x>")]
    [Arguments("declare copy-namespaces no-preserve, inherit; <x>{ /r/e/@qa }</x>")]
    [Arguments("<x>{ /r/e/@qa }</x>")]
    [Arguments(Modes + "<x>{ /r/n }</x>")]
    [Arguments(Modes + "<x>{ /r/w }</x>")]
    [Arguments(Modes + "<x>{ /r/e/@a }</x>")]
    [Arguments(Modes + "<x>{ string(/r/q) }</x>")]
    public async Task Copy_WhereTheBindingsTravelOrNothingIsSensitive_RaisesNoError(string query) =>
        await Assert.That(Run(query, typed: true)).IsEmpty();

    [Test]
    [Arguments(Modes + "<x>{ /r/q }</x>")]
    [Arguments(Modes + "<x>{ /r/e/@qa }</x>")]
    [Arguments("declare construction preserve; <x>{ /r/e/@qa }</x>")]
    public async Task Copy_OfAnUntypedSource_RaisesNoError(string query) =>
        await Assert.That(Run(query, typed: false)).IsEmpty();

    [Test]
    public async Task Copy_InAnImportedModule_UsesTheModesOfThatModule()
    {
        var strictLibrary = "module namespace m = \"urn:m\"; declare function m:copy($n) { <x>{ $n }</x> };";
        var preservingLibrary =
            "module namespace m = \"urn:m\"; declare construction preserve; declare copy-namespaces no-preserve, inherit; "
            + "declare function m:copy($n) { <x>{ $n }</x> };";

        var mainStrips = Run(Modes + "import module namespace m = \"urn:m\"; m:copy(/r/q)", true, strictLibrary);
        var libraryPreserves = Run("import module namespace m = \"urn:m\"; m:copy(/r/q)", true, preservingLibrary);

        await Assert.That(mainStrips).IsEmpty();
        await Assert.That(libraryPreserves).IsEqualTo("XQTY0086");
    }

    private const string Preserving = "declare construction preserve; declare copy-namespaces preserve, inherit; ";

    [Test]
    [Arguments(Preserving + "<x>{ /r/n }</x>/n instance of element(*, xs:string)")]
    [Arguments(Preserving + "<x>{ /r/w }</x>/w/n instance of element(*, xs:string)")]
    [Arguments(Preserving + "<x>{ /r/e/@a }</x>/@a instance of attribute(*, xs:string)")]
    [Arguments(Preserving + "<x>{ /r/e }</x>/e/@a instance of attribute(*, xs:string)")]
    [Arguments(Preserving + "<x>{ / }</x>/r/n instance of element(*, xs:string)")]
    [Arguments(Preserving + "element x { /r/n }/n instance of element(*, xs:string)")]
    [Arguments(Preserving + "<y>{ <x>{ /r/n }</x>/n }</y>/n instance of element(*, xs:string)")]
    [Arguments(Preserving + "data(<x>{ /r/n }</x>/n) instance of xs:integer")]
    [Arguments(Preserving + "<x>{ /r/w }</x>/w instance of element(*, xs:string)")]
    public async Task Copy_UnderConstructionPreserve_KeepsTheTypeAnnotation(string query) =>
        await Assert.That(Evaluate(query, typed: true)).IsEqualTo("true");

    [Test]
    [Arguments("declare construction strip; <x>{ /r/n }</x>/n instance of element(*, xs:string)")]
    [Arguments("<x>{ /r/n }</x>/n instance of element(*, xs:string)")]
    [Arguments("declare construction strip; data(<x>{ /r/n }</x>/n) instance of xs:integer")]
    [Arguments(Preserving + "<x>{ /r/e }</x>/e instance of element(*, xs:string)")]
    [Arguments(Preserving + "<x>{ string(/r/n) }</x> instance of element(*, xs:string)")]
    public async Task Copy_WithoutAnAnnotationToKeep_IsNotTyped(string query) =>
        await Assert
            .That(Evaluate(query, typed: true))
            .IsEqualTo(query.Contains("text()", StringComparison.Ordinal) ? "true" : "false");

    [Test]
    public async Task Copy_OfAnUntypedSource_UnderConstructionPreserve_IsNotTyped() =>
        await Assert
            .That(Evaluate(Preserving + "<x>{ /r/n }</x>/n instance of element(*, xs:string)", typed: false))
            .IsEqualTo("false");

    [Test]
    [Arguments(Preserving + "count(data(<x>{ /r/l }</x>/l))", "2")]
    [Arguments(Preserving + "data(<x>{ /r/n }</x>/n) + 1", "2")]
    [Arguments(Preserving + "count(data(<x>{ /r/q }</x>/q))", "1")]
    [Arguments(
        Preserving + "let $c := <x>{ /r/n }</x> return (data($c/n), data(/r/n)) instance of xs:integer+",
        "true"
    )]
    [Arguments(
        Preserving
            + "let $c := <x>{ /r/n }</x> return (/r/w/n instance of element(*, xs:string), /r/w instance of element(*, xs:string))",
        "true true"
    )]
    [Arguments(Preserving + "let $c := <x>{ /r/n }</x> return data(/r/e/@a) instance of xs:integer", "true")]
    [Arguments(Preserving + "let $c := <x>{ /r/n }</x> return nilled($c/n)", "false")]
    public async Task Copy_KeepsTheTypedValueAndLeavesOtherNodesToTheSource(string query, string expected) =>
        await Assert.That(Evaluate(query, typed: true)).IsEqualTo(expected);

    [Test]
    public async Task Copy_OfAnElementWithElementOnlyContent_HasNoTypedValue() =>
        await Assert.That(Run(Preserving + "data(<x>{ /r/w }</x>/w)", typed: true)).IsEqualTo("FOTY0012");

    private static string Run(string query, bool typed, string? library = null)
    {
        var resolver = new InMemoryModuleResolver();
        if (library is not null)
        {
            _ = resolver.Add("urn:m", "m.xq", library);
        }

        var compiled = XQueryCompiler.TryCompile(query, null, library is null ? null : resolver);
        if (!compiled.Success)
        {
            return compiled.Diagnostic.Code;
        }

        try
        {
            using var context = Context(typed, out _);
            _ = compiled.Program!.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    private static string Evaluate(string query, bool typed)
    {
        ArgumentNullException.ThrowIfNull(query);

        using var context = Context(typed, out _);
        return QueryFixture.Render(XQueryCompiler.TryCompile(query).Program!.Evaluate(context));
    }

    private static XPathEvaluationContext Context(bool typed, out XmlDocumentTree tree)
    {
        tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes(Source));
        var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));
        if (typed)
        {
            context.TypedDocument = new Types(tree);
        }

        return context;
    }

    // Annotates by element and attribute name: q and the attribute qa hold an xs:QName, l a list of an integer and a QName, n an
    // integer, w has element-only content, everything else is left to the untyped default. Only the nodes of its own tree are annotated.
    private sealed class Types(XmlDocumentTree? tree = null) : IXPathTypedDocument
    {
        private static readonly XdmItem Name = QName();

        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = XdmTypeId.XsString;
            return Owns(node) && LocalName(node) is "q" or "qa" or "l" or "n" or "w" or "a";
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Empty;
            if (!Owns(node))
            {
                return false;
            }

            switch (LocalName(node))
            {
                case "q" or "qa":
                    typedValue = XdmSequence.Create(Name);
                    return true;
                case "l":
                    typedValue = XdmSequence.Create(new[] { XdmItem.FromInteger(1), Name });
                    return true;
                case "n" or "a":
                    typedValue = XdmSequence.Create(XdmItem.FromInteger(1));
                    return true;
                default:
                    return false;
            }
        }

        public bool HasTypedValue(in XPathNode node) => !(Owns(node) && LocalName(node) is "w");

        public bool IsNilled(in XPathNode node) => false;

        private bool Owns(in XPathNode node) => tree is null || ReferenceEquals(node.Tree, tree);

        private static string LocalName(in XPathNode node) => node.Tree!.Names.GetString(node.Node.Name.Local);

        private static XdmItem QName()
        {
            using var context = new XPathEvaluationContext();
            return XQueryCompiler.TryCompile("QName(\"urn:p\", \"p:v\")").Program!.Evaluate(context)[0];
        }
    }
}
