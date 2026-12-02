namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Loading.XInclude;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

public class XIncludeXPointerTests
{
    private const string Part = "<r><a xml:id=\"x\"><b/></a><c><d k=\"v\"/></c></r>";

    private static FakeResources Files(string part = Part) => new FakeResources().Add("file:///a/part.xml", part);

    private static string Pointer(string expression, string body = "") =>
        Inc("part.xml", $" xpointer=\"{expression}\"", body);

    [Test]
    public async Task Shorthand_SelectsTheElementWithTheXmlId()
    {
        var outcome = Run(Doc(Pointer("x")), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>");
    }

    [Test]
    public async Task Shorthand_AnAttributeNotTypedAsIdIsNotAnId_IsAnUnresolvedPointer()
    {
        var outcome = Run(Doc(Pointer("v")), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Shorthand_SelectsTheElementWhoseAttributeTheInternalSubsetTypesAsId()
    {
        const string part = "<!DOCTYPE r [<!ATTLIST a k ID #IMPLIED>]><r><a k=\"x\"><b/></a></r>";

        var outcome = Run(Doc(Pointer("x")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).Contains("<a k=\"x\"");
    }

    [Test]
    public async Task Shorthand_AnExternalSubsetIsNotRead_SoItsIdDeclarationsDoNotApply()
    {
        const string part = "<!DOCTYPE r SYSTEM \"part.dtd\"><r><a k=\"x\"><b/></a></r>";
        var files = Files(part).Add("file:///a/part.dtd", "<!ATTLIST a k ID #IMPLIED>");

        var outcome = Run(Doc(Pointer("x")), files);

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(files.Requests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("element(/1)", "<root><r base=\"part.xml\"><a id=\"x\"><b></b></a><c><d k=\"v\"></d></c></r></root>")]
    [Arguments("element(/1/2)", "<root><c base=\"part.xml\"><d k=\"v\"></d></c></root>")]
    [Arguments("element(/1/2/1)", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("element(x)", "<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>")]
    [Arguments("element(x/1)", "<root><b base=\"part.xml\"></b></root>")]
    [Arguments("  element(/1/2/1)  ", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    public async Task ElementScheme_SelectsTheAddressedElement(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc(Pointer(expression)), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo(expected);
    }

    [Test]
    public async Task Parts_UnknownSchemeIsSkippedAndTheFirstSuccessfulPartWins()
    {
        var outcome = Run(Doc(Pointer("foo(bar) element(/1/9) element(/1/2/1) element(/1/2)")), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><d k=\"v\" base=\"part.xml\"></d></root>");
    }

    [Test]
    public async Task Selection_CarriesTheNamespacesInScopeOfTheResource()
    {
        var part = "<r xmlns:n=\"urn:n\"><n:a xml:id=\"x\"/></r>";

        var outcome = Run(Doc(Pointer("x")), Files(part));
        var element = FirstChildElement(outcome.Document);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(element.Tree!.Names.GetString(element.Name.NamespaceUri)).IsEqualTo("urn:n");
    }

    [Test]
    [Arguments("nope")]
    [Arguments("element(/1/9)")]
    [Arguments("element(nope/1)")]
    [Arguments("element(x/9)")]
    [Arguments("element(/0)")]
    [Arguments("element()")]
    [Arguments("element(/1/a)")]
    [Arguments("element(x")]
    [Arguments("element(1x)")]
    [Arguments("element(/99999999999)")]
    public async Task Unresolved_ReportsTheResourceErrorAtTheInclude(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc($"\n  {Pointer(expression)}"), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid, 2, 3);
    }

    [Test]
    [Arguments("nope")]
    [Arguments("element(/1/9)")]
    [Arguments("element(/1")]
    public async Task Unresolved_WithAFallback_UsesTheFallback(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc($"a{Pointer(expression, Fallback("<f/>"))}b"), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>a<f></f>b</root>");
    }

    [Test]
    [Arguments("")]
    [Arguments(" href=\"\"")]
    public async Task WithoutHref_AddressesTheIncludingDocument_WithoutLoading(string href)
    {
        ArgumentNullException.ThrowIfNull(href);
        var files = Files();

        var outcome = Run(Doc($"<a xml:id=\"x\"><b/></a><xi:include{href} xpointer=\"x\"/>"), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a id=\"x\"><b></b></a><a id=\"x\"><b></b></a></root>");
        await Assert.That(files.Requests.Count).IsEqualTo(0);
    }

    [Test]
    public async Task WithoutHref_InAnIncludedDocument_AddressesThatDocument()
    {
        var part = $"<r xmlns:xi=\"{Xi}\"><a xml:id=\"x\"/><xi:include xpointer=\"element(/1/1)\"/></r>";

        var outcome = Run(Doc(Inc("part.xml")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).Contains("<a id=\"x\"></a><a id=\"x\"></a></r>");
    }

    [Test]
    public async Task Pointer_IsEvaluatedAgainstTheAcquiredInfoset_NotTheSourceInfoset()
    {
        var part = $"<r xmlns:xi=\"{Xi}\"><xi:include href=\"empty.txt\" parse=\"text\"/></r>";
        var files = Files(part).Add("file:///a/empty.txt", "");

        var outcome = Run(Doc(Pointer("element(/1/1)")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("element(/1)")]
    [Arguments("element(/1/1)")]
    public async Task WithoutHref_ThatIncludesItself_ReportsACycle(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc($"<xi:include xpointer=\"{expression}\"/>"), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.IncludeCycle);
    }

    [Test]
    public async Task WithoutHref_ChainOfMoreThanTheNestingCap_ReportsTheDepthLimit()
    {
        var body = new System.Text.StringBuilder("<xi:include xpointer=\"n0\"/>");
        for (var i = 0; i < 300; i++)
        {
            body.Append("<e xml:id=\"n")
                .Append(i)
                .Append("\"><xi:include xpointer=\"n")
                .Append(i + 1)
                .Append("\"/></e>");
        }

        var outcome = Run(Doc(body.ToString()), Files(), ValidationLimits.Default.WithMaxDepth(5_000));

        await AssertSingle(outcome, CoreDiagnosticCodes.DepthLimitExceeded);
    }

    [Test]
    public async Task WithoutHref_AddressingNothing_UsesTheFallback()
    {
        var outcome = Run(Doc($"<xi:include xpointer=\"nope\">{Fallback("<f/>")}</xi:include>"), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><f></f></root>");
    }

    [Test]
    public async Task Parts_OnlyUnknownSchemes_IsAResourceError_ThatUsesTheFallback()
    {
        var files = Files();

        var outcome = Run(Doc(Pointer("foo(bar) baz(1)", Fallback("<f/>"))), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><f></f></root>");
    }

    [Test]
    public async Task Parts_OnlyUnknownSchemes_WithoutFallback_ReportsAnUnresolvedPointer()
    {
        var outcome = Run(Doc(Pointer("foo(bar)")), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Selection_InheritsTheXmlBaseOfItsAncestors()
    {
        var part = "<r xml:base=\"http://example.com/d/\"><a/></r>";

        var outcome = Run(Doc(Pointer("element(/1/1)")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a base=\"http://example.com/d/\"></a></root>");
    }

    [Test]
    [Arguments("xpointer(/r/c/d)", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("xpointer(//d[@k='v'])", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("xpointer(/r/a/b)", "<root><b base=\"part.xml\"></b></root>")]
    [Arguments("xpointer(//*[@xml:id='x'])", "<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>")]
    [Arguments("xpointer(//nope|//a)", "<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>")]
    [Arguments("xpointer(//nope) element(/1/2/1)", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("xpointer(/r/a/@xml:id) xpointer(/r/c)", "<root><c base=\"part.xml\"><d k=\"v\"></d></c></root>")]
    [Arguments("  xpointer( /r/c/d )  ", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("xpointer(//d[@k='v^)'])  xpointer(//d[@k='v'])", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    public async Task XpointerScheme_SelectsTheNodesOfTheFirstSuccessfulPart(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc(Pointer(expression)), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo(expected);
    }

    [Test]
    public async Task XpointerScheme_SeveralNodes_AreSplicedInDocumentOrder()
    {
        var outcome = Run(Doc(Pointer("xpointer(//c|//a)")), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert
            .That(outcome.Text)
            .IsEqualTo(
                "<root><a id=\"x\" base=\"part.xml\"><b></b></a><c base=\"part.xml\"><d k=\"v\"></d></c></root>"
            );
    }

    [Test]
    [Arguments("xpointer(/r/comment())", "<root><!--c--></root>")]
    [Arguments("xpointer(/r/processing-instruction())", "<root><?t data?></root>")]
    [Arguments("xpointer(//a/text())", "<root>hi</root>")]
    [Arguments("xpointer(/r/comment()|//a)", "<root><!--c--><a base=\"part.xml\">hi</a></root>")]
    [Arguments("xpointer(/)", "<root><!--top--><r base=\"part.xml\"><!--c--><?t data?><a>hi</a></r></root>")]
    public async Task XpointerScheme_NodesThatAreNoElement_AreIncluded(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var part = "<!--top--><r><!--c--><?t data?><a>hi</a></r>";

        var outcome = Run(Doc(Pointer(expression)), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo(expected);
    }

    [Test]
    public async Task XpointerScheme_FatalErrorInASelectedNode_StopsTheSplice()
    {
        var part = $"<r xmlns:xi=\"{Xi}\"><a><xi:include/></a><b/></r>";

        var outcome = Run(Doc(Pointer("xpointer(//a|//b)")), Files(part));

        await AssertSingle(outcome, SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task XmlnsScheme_BindsThePrefixForTheFollowingParts()
    {
        var part = "<r xmlns:n=\"urn:n\"><n:a/><a/></r>";

        var outcome = Run(Doc(Pointer("xmlns(p=urn:n) xpointer(//p:a)")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a base=\"part.xml\"></a></root>");
    }

    [Test]
    [Arguments("xpointer(//p:a) xmlns(p=urn:n)")]
    [Arguments("xmlns(p=urn:n)")]
    [Arguments("xmlns(p=urn:other) xpointer(//p:a)")]
    [Arguments("xpointer(/r/a/@xml:id|/r/c)")]
    [Arguments("xpointer(count(//*))")]
    [Arguments("xpointer(error())")]
    [Arguments("xpointer(/r/@nope)")]
    [Arguments("xpointer(//nope)")]
    public async Task XpointerScheme_AddressingNoElement_IsAnUnresolvedPointer(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var part = "<r xmlns:n=\"urn:n\"><n:a/></r>";

        var outcome = Run(Doc($"\n  {Pointer(expression)}"), Files(part));

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid, 2, 3);
    }

    [Test]
    [Arguments("xpointer(/r/)")]
    [Arguments("xpointer()")]
    [Arguments("xpointer(//p:a)")]
    [Arguments("xmlns(p)")]
    [Arguments("xmlns(=urn:n)")]
    [Arguments("xmlns(1p=urn:n)")]
    [Arguments("xpointer(/r")]
    public async Task XpointerScheme_Malformed_IsAResourceError_ThatUsesTheFallback(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc($"a{Pointer(expression, Fallback("<f/>"))}b"), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>a<f></f>b</root>");
    }

    [Test]
    public async Task XpointerScheme_WithoutHref_AddressesTheIncludingDocument()
    {
        var outcome = Run(
            Doc("<a xml:id=\"x\"><b/></a><xi:include xpointer=\"xmlns(t=urn:t) xpointer(/t:root/t:a/t:b)\"/>"),
            Files()
        );

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a id=\"x\"><b></b></a><b></b></root>");
    }

    [Test]
    public async Task XpointerScheme_SelectingTheIncludeItself_ReportsACycle()
    {
        var outcome = Run(Doc("<xi:include xpointer=\"xpointer(/*/*[1])\"/>"), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.IncludeCycle);
    }

    [Test]
    public async Task WithoutHref_ChainOfSameDocumentIncludes_ResolvesTheBaseOfTheAncestorsOnce()
    {
        var part =
            $"<r xmlns:xi=\"{Xi}\" xml:base=\"sub/\"><a xml:id=\"x\"><xi:include xpointer=\"y\"/></a><b xml:id=\"y\"/></r>";

        var outcome = Run(Doc(Inc("part.xml", " xpointer=\"x\"")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).Contains("<a id=\"x\" base=\"sub/\"><b id=\"y\"></b></a>");
        await Assert.That(outcome.Text).DoesNotContain("sub/sub/");
    }

    [Test]
    public async Task WithoutHref_SelectionBelowAnXmlBaseAncestor_KeepsItsBaseOnTheCopy()
    {
        var part = $"<r xmlns:xi=\"{Xi}\"><s xml:base=\"sub/\"><a xml:id=\"x\"/></s><xi:include xpointer=\"x\"/></r>";

        var outcome = Run(Doc(Inc("part.xml")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).Contains("<a id=\"x\" base=\"sub/\"></a></r>");
    }

    [Test]
    public async Task WithParseText_ReportsAttributeInvalid()
    {
        var outcome = Run(Doc($"\n  {Inc("part.xml", " parse=\"text\" xpointer=\"x\"")}"), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.AttributeInvalid, 2, 3);
    }

    private static async Task AssertSingle(Outcome outcome, DiagnosticCode code, int line = 0, int column = 0)
    {
        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(code);
        if (line > 0)
        {
            await Assert.That(outcome.Problems[0].Location.Line).IsEqualTo(line);
            await Assert.That(outcome.Problems[0].Location.Column).IsEqualTo(column);
        }
    }

    [Test]
    [Arguments("\u1C90\u1C91", true)]
    [Arguments("a\u1C91", true)]
    [Arguments("\u00AAx", false)]
    [Arguments("x\u00AA", false)]
    [Arguments("1x", false)]
    public async Task Shorthand_IsAnNCNameOfXml_NotOfTheUnicodeDataOfTheRuntime(string expression, bool valid)
    {
        var parsed = XPointerExpression.TryParse(expression, out _, out _);

        await Assert.That(parsed).IsEqualTo(valid);
    }
}
