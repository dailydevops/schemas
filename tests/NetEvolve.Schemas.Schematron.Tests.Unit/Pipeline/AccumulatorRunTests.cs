namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:accumulator</c> with <c>accumulator-before</c> and <c>accumulator-after</c> in the rules of a schema (DEF-12, #24).
/// </summary>
public class AccumulatorRunTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";
    private const string Attributes = $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}";

    private const string Count =
        "<xsl:accumulator name=\"c\" initial-value=\"0\">"
        + "<xsl:accumulator-rule match=\"item\" select=\"$value + 1\"/></xsl:accumulator>";

    private const string Document =
        "<doc><item id=\"x\"/><item id=\"y\"/><item id=\"x\"/><sub><item id=\"z\"/></sub></doc>";

    private static string Schema(string declarations, string context, string test) =>
        Wrap(
            declarations
                + $"<pattern id=\"p\"><rule context=\"{context}\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private static ISchematronValidator Inline(string context, string test, string declarations = Count) =>
        Build(Schema(declarations, context, test));

    [Test]
    public async Task Root_BeforeIsTheInitialValue_AfterIsTheTotal()
    {
        var validator = Inline("doc", "accumulator-before('c') = 0 and accumulator-after('c') = 4");

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task MatchedElement_PreAndPostDescentValuesIncludeItsOwnRule()
    {
        var validator = Inline("sub/item", "accumulator-before('c') = 4 and accumulator-after('c') = 4");

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task ElementWithDescendants_AfterCountsTheDescendants()
    {
        var validator = Inline("sub", "accumulator-before('c') = 3 and accumulator-after('c') = 4");

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task EndPhase_RuleFiresAfterTheDescendants()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"sub\" phase=\"end\" select=\"$value + 10\"/>"
            + "<xsl:accumulator-rule match=\"item\" select=\"$value + 1\"/></xsl:accumulator>";
        var validator = Inline("sub", "accumulator-before('c') = 3 and accumulator-after('c') = 14", declarations);

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task Attribute_IsVisitedAfterItsElementAndBeforeTheChildren()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"@id\" select=\"$value + 1\"/></xsl:accumulator>";
        var element = Inline(
            "item[@id='y']",
            "accumulator-before('c') = 1 and accumulator-after('c') = 2",
            declarations
        );
        var attribute = Inline(
            "item[@id='y']/@id",
            "accumulator-before('c') = 2 and accumulator-after('c') = 2",
            declarations
        );

        await Assert.That(Validate(element, Document).IsValid).IsTrue();
        await Assert.That(Validate(attribute, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task LastMatchingRule_OfThePhaseWins()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"item\" select=\"$value + 1\"/>"
            + "<xsl:accumulator-rule match=\"item\" select=\"$value + 100\"/></xsl:accumulator>";
        var validator = Inline("doc", "accumulator-after('c') = 400", declarations);

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task RuleWithContent_AndAGlobalVariable_ComputeTheValue()
    {
        const string declarations =
            "<xsl:variable name=\"step\" select=\"2\"/>"
            + "<xsl:accumulator name=\"c\" initial-value=\"$step\">"
            + "<xsl:accumulator-rule match=\"item\"><xsl:sequence select=\"$value + $step\"/></xsl:accumulator-rule>"
            + "</xsl:accumulator>";
        var validator = Inline("doc", "accumulator-before('c') = 2 and accumulator-after('c') = 10", declarations);

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task CallFromAFunctionBody_DoesNotDisturbTheParameters()
    {
        const string declarations =
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
            + "<xsl:function name=\"f:n\"><xsl:param name=\"p\"/><xsl:param name=\"e\"/>"
            + "<xsl:sequence select=\"$e/accumulator-after('c') + $p * 100\"/></xsl:function>"
            + Count;
        var validator = Inline("doc", "f:n(3, .) = 304", declarations);

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task TwoRuns_OfOneValidator_UseTheirOwnDocument()
    {
        var validator = Inline("doc", "accumulator-after('c') = 1");

        var first = Validate(validator, "<doc><item/></doc>");
        var second = Validate(validator, "<doc><item/><item/></doc>");

        await Assert.That(first.IsValid).IsTrue();
        await Assert.That(second.IsValid).IsFalse();
    }

    [Test]
    public async Task UnknownName_IsXTDE3340()
    {
        var issue = Validate(Inline("doc", "accumulator-before('nope') = 0"), Document).Issues.Single();

        await Assert.That(issue.Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task CircularRule_IsAnError()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"item\" select=\"accumulator-before('c') + 1\"/></xsl:accumulator>";
        var issue = Validate(Inline("doc", "accumulator-after('c') = 0", declarations), Document).Issues.Single();

        await Assert.That(issue.Constraint).IsEqualTo("XTDE3400");
    }

    [Test]
    public async Task DuplicateName_AtOnePrecedence_IsXTSE3350()
    {
        var failure = BuildFailure(Schema(Count + Count, "doc", "true()"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3350")).IsTrue();
    }

    [Test]
    public async Task MissingInitialValue_IsACompileError()
    {
        var failure = BuildFailure(
            Schema(
                "<xsl:accumulator name=\"c\"><xsl:accumulator-rule match=\"item\" select=\"1\"/></xsl:accumulator>",
                "doc",
                "true()"
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsFalse();
    }

    [Test]
    public async Task AccumulatorFunctions_WithoutADeclaration_AreNotAvailable()
    {
        var failure = BuildFailure(Schema(string.Empty, "doc", "accumulator-before('c') = 0"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
