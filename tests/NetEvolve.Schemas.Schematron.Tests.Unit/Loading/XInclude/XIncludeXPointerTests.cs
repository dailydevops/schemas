namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

public class XIncludeXPointerTests
{
    private const string Part = "<r><a xml:id=\"x\"><b/></a><c><d k=\"v\"/></c></r>";

    private static FakeResources Files(string part = Part) => new FakeResources().Add("file:///a/part.xml", part);

    private static string Pointer(string expression, string body = "") =>
        Inc("part.xml", " xpointer=\"" + expression + "\"", body);

    [Test]
    public async Task Shorthand_SelectsTheElementWithTheXmlId()
    {
        var outcome = Run(Doc(Pointer("x")), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>");
    }

    [Test]
    public async Task Shorthand_UsesAnAttributeTypedIdByTheDocumentTypeDeclaration()
    {
        var part = "<!DOCTYPE r [<!ATTLIST d k ID #IMPLIED>]><r><c><d k=\"v\"/></c></r>";

        var outcome = Run(Doc(Pointer("v")), Files(part));

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root><d k=\"v\" base=\"part.xml\"></d></root>");
    }

    [Test]
    public async Task Shorthand_AnAttributeNotTypedAsIdIsNotAnId_IsAnUnresolvedPointer()
    {
        var outcome = Run(Doc(Pointer("v")), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("element(/1)", "<root><r base=\"part.xml\"><a id=\"x\"><b></b></a><c><d k=\"v\"></d></c></r></root>")]
    [Arguments("element(/1/2)", "<root><c base=\"part.xml\"><d k=\"v\"></d></c></root>")]
    [Arguments("element(/1/2/1)", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
    [Arguments("element(x)", "<root><a id=\"x\" base=\"part.xml\"><b></b></a></root>")]
    [Arguments("element(x/1)", "<root><b base=\"part.xml\"></b></root>")]
    [Arguments(" element( /1/2/1 ) ", "<root><d k=\"v\" base=\"part.xml\"></d></root>")]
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
    public async Task Unresolved_ReportsTheResourceErrorAtTheInclude(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc("\n  " + Pointer(expression)), Files());

        await AssertSingle(outcome, SchematronDiagnosticCodes.ModuleInvalid, 2, 3);
    }

    [Test]
    [Arguments("nope")]
    [Arguments("element(/1/9)")]
    [Arguments("element(/1")]
    public async Task Unresolved_WithAFallback_UsesTheFallback(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var outcome = Run(Doc("a" + Pointer(expression, Fallback("<f/>")) + "b"), Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<root>a<f></f>b</root>");
    }

    [Test]
    [Arguments("xpointer(/r)")]
    [Arguments("xmlns(p=urn:p) foo(bar)")]
    public async Task UnsupportedScheme_ReportsTheExplicitError_EvenWithAFallback(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var files = Files();

        var outcome = Run(Doc("\n  " + Pointer(expression, Fallback("<f/>"))), files);

        await AssertSingle(outcome, SchematronDiagnosticCodes.Unsupported, 2, 3);
        await Assert.That(files.Requests.Count).IsEqualTo(0);
    }

    [Test]
    public async Task WithoutHref_ReportsUnsupportedWithoutLoading()
    {
        var files = Files();

        var outcome = Run(Doc("\n  <xi:include xpointer=\"element(/1)\"/>"), files);

        await AssertSingle(outcome, SchematronDiagnosticCodes.Unsupported, 2, 3);
        await Assert.That(files.Requests.Count).IsEqualTo(0);
    }

    [Test]
    public async Task WithParseText_ReportsAttributeInvalid()
    {
        var outcome = Run(Doc("\n  " + Inc("part.xml", " parse=\"text\" xpointer=\"x\"")), Files());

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
}
