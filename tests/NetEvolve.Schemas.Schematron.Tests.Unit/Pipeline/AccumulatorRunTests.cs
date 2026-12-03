namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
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
            $"{declarations}<pattern id=\"p\"><rule context=\"{context}\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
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
    public async Task Attribute_IsNotMatched_AndTakesThePreDescentValueOfItsElement()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"@id\" select=\"$value + 1\"/>"
            + "<xsl:accumulator-rule match=\"item\" select=\"$value + 10\"/>"
            + "<xsl:accumulator-rule match=\"item\" phase=\"end\" select=\"$value + 100\"/></xsl:accumulator>";
        var element = Inline(
            "item[@id='y']",
            "accumulator-before('c') = 120 and accumulator-after('c') = 220",
            declarations
        );
        var attribute = Inline(
            "item[@id='y']/@id",
            "accumulator-before('c') = 120 and accumulator-after('c') = 120",
            declarations
        );

        var ns = Inline(
            "doc",
            "count(namespace::*[accumulator-before('c') = 0]) > 0 and count(namespace::*[accumulator-after('c') = 0]) > 0",
            declarations
        );
        var nsDoc = Document.Replace("<doc>", "<doc xmlns:q=\"urn:q\">", StringComparison.Ordinal);

        await Assert.That(Validate(element, Document).IsValid).IsTrue();
        await Assert.That(Validate(attribute, Document).IsValid).IsTrue();
        await Assert.That(Validate(ns, nsDoc).IsValid).IsTrue();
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

    private const string Rule = "<xsl:accumulator-rule match=\"item\" select=\"$value + 1\"/>";

    [Test]
    [Arguments("<xsl:accumulator name=\"g:c\" initial-value=\"0\">" + Rule + "</xsl:accumulator>", "XTSE0280")]
    [Arguments("<xsl:accumulator name=\"c\" initial-value=\"0\" as=\"xs:nope(\">" + Rule + "</xsl:accumulator>", null)]
    [Arguments("<xsl:accumulator name=\"c\" initial-value=\"0\"/>", "XTSE0010")]
    [Arguments("<xsl:accumulator name=\"c\" initial-value=\"0\">x</xsl:accumulator>", "XTSE0010")]
    [Arguments("<xsl:accumulator name=\"c\" initial-value=\"0\"><other/>" + Rule + "</xsl:accumulator>", "XTSE0010")]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule select=\"1\"/></xsl:accumulator>",
        "XTSE0020"
    )]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"item\" phase=\"middle\" select=\"1\"/></xsl:accumulator>",
        "XTSE0020"
    )]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"item\" select=\"1\"><xsl:sequence select=\"2\"/></xsl:accumulator-rule></xsl:accumulator>",
        "XTSE3190"
    )]
    public async Task InvalidDeclaration_IsReported(string declarations, string? constraint)
    {
        var failure = BuildFailure(Schema(declarations, "doc", "true()"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        if (constraint is not null)
        {
            await Assert.That(failure.Issues.Any(i => i.Constraint == constraint)).IsTrue();
        }
    }

    [Test]
    [Arguments("<xsl:accumulator initial-value=\"0\">" + Rule + "</xsl:accumulator>")]
    [Arguments("<xsl:accumulator name=\"c\" initial-value=\"(\">" + Rule + "</xsl:accumulator>")]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"[\" select=\"1\"/></xsl:accumulator>"
    )]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"item\" select=\"(\"/></xsl:accumulator>"
    )]
    public async Task BrokenDeclaration_FailsTheBuild(string declarations)
    {
        var failure = BuildFailure(Schema(declarations, "doc", "true()"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task TypedAccumulator_WithTheRuleInEndPhase_ComputesTheValue()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" as=\"xs:integer\" initial-value=\"0\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
            + "<xsl:accumulator-rule match=\"item\" phase=\"end\" select=\"$value + 1\"/></xsl:accumulator>";
        var validator = Inline("doc", "accumulator-after('c') = 4", declarations);

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task PrefixedName_IsFoundThroughThePrefixAndThroughTheExpandedName()
    {
        const string declarations =
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
            + "<xsl:accumulator name=\"f:c\" initial-value=\"0\">"
            + Rule
            + "</xsl:accumulator>";
        var byPrefix = Inline("doc", "accumulator-after('f:c') = 4", declarations);
        var expanded = Inline("doc", "accumulator-after('Q{urn:f}c') = 4", declarations);

        await Assert.That(Validate(byPrefix, Document).IsValid).IsTrue();
        await Assert.That(Validate(expanded, Document).IsValid).IsTrue();
    }

    [Test]
    [Arguments("'1bad'")]
    [Arguments("'Q{urn:f'")]
    [Arguments("'Q{urn:f}'")]
    [Arguments("'g:c'")]
    [Arguments("('c', 'c')")]
    [Arguments("'Q{urn:other}c'")]
    public async Task InvalidOrUnknownName_IsXTDE3340(string name)
    {
        var issue = Validate(Inline("doc", $"accumulator-before({name}) = 0"), Document).Issues.Single();

        await Assert.That(issue.Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task NonNodeContextItem_IsAnError()
    {
        var validator = Inline("doc", "exists((1)[accumulator-before('c') = 0])");

        await Assert.That(Validate(validator, Document).Issues.Single().Constraint).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task FailingRule_IsReportedAtTheCall()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"item\" select=\"error()\"/></xsl:accumulator>";
        var result = Validate(Inline("doc", "accumulator-after('c') = 0", declarations), Document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task FailingInitialValue_IsReportedAtTheCall()
    {
        const string declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"error()\">" + Rule + "</xsl:accumulator>";
        var result = Validate(Inline("doc", "accumulator-before('c') = 0", declarations), Document);

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task ValueThatGrowsPerNode_IsStoppedByTheRetainedItemLimit()
    {
        const string declarations =
            "<xsl:accumulator name=\"g\" initial-value=\"()\">"
            + "<xsl:accumulator-rule match=\"e\" select=\"($value, .)\"/></xsl:accumulator>";
        var document = "<doc>" + string.Concat(Enumerable.Repeat("<e/>", 1_500)) + "</doc>";

        // 1,500 values of 1 to 1,500 items are 1.1 million retained items.
        var result = Validate(Inline("doc", "count(accumulator-after('g')) gt 0", declarations), document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Message).Contains("the limit of 1000000 items");
    }

    [Test]
    public async Task ValueOfOneRuleAboveTheSequenceLimit_IsStoppedByTheLimit()
    {
        const string declarations =
            "<xsl:accumulator name=\"g\" initial-value=\"()\">"
            + "<xsl:accumulator-rule match=\"e\" select=\"1 to 1000001\"/></xsl:accumulator>";

        var result = Validate(Inline("doc", "count(accumulator-after('g')) gt 0", declarations), "<doc><e/></doc>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Message).Contains("the limit of 1000000 items");
    }

    [Test]
    public async Task ValueOfOneInitialValueAboveTheSequenceLimit_IsStoppedByTheLimit()
    {
        const string declarations =
            "<xsl:accumulator name=\"g\" initial-value=\"1 to 1000001\">"
            + "<xsl:accumulator-rule match=\"e\" select=\"$value\"/></xsl:accumulator>";

        var result = Validate(Inline("doc", "count(accumulator-after('g')) gt 0", declarations), "<doc><e/></doc>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Message).Contains("the limit of 1000000 items");
    }

    [Test]
    public async Task SingleItemValuesOverManyNodes_AreNotCountedAsRetainedSequences()
    {
        var document = "<doc>" + string.Concat(Enumerable.Repeat("<item/>", 3_000)) + "</doc>";

        var result = Validate(Inline("doc", "accumulator-after('c') = 3000"), document);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task NestedAccumulatorBuild_KeepsTheContextItemOfTheOuterRuleBody()
    {
        const string declarations =
            "<xsl:accumulator name=\"b\" initial-value=\"0\">"
            + "<xsl:accumulator-rule match=\"*\"><xsl:sequence select=\"$value + 1\"/></xsl:accumulator-rule></xsl:accumulator>"
            + "<xsl:accumulator name=\"a\" initial-value=\"''\">"
            + "<xsl:accumulator-rule match=\"first\">"
            + "<xsl:if test=\"accumulator-before('b') = -1\">x</xsl:if>"
            + "<xsl:sequence select=\"local-name()\"/></xsl:accumulator-rule></xsl:accumulator>";
        var validator = Inline("doc", "accumulator-after('a') = 'first'", declarations);

        await Assert.That(Validate(validator, "<doc><first/><last/></doc>").IsValid).IsTrue();
    }

    [Test]
    public async Task NestedKeyBuild_KeepsTheContextItemOfTheOuterKeyBody()
    {
        const string declarations =
            "<xsl:key name=\"k2\" match=\"*\"><xsl:sequence select=\"'1'\"/></xsl:key>"
            + "<xsl:key name=\"k1\" match=\"first\">"
            + "<xsl:if test=\"count(key('k2', '1')) = -1\">x</xsl:if>"
            + "<xsl:sequence select=\"local-name()\"/></xsl:key>";
        var validator = Inline("doc", "count(key('k1', 'first')) = 1", declarations);

        await Assert.That(Validate(validator, "<doc><first/><last/></doc>").IsValid).IsTrue();
    }

    [Test]
    public async Task InitialValue_IsEvaluatedWithTheRootNodeAsTheContextItem()
    {
        const string declarations =
            "<xsl:accumulator name=\"n\" initial-value=\"count(/*/item)\">"
            + "<xsl:accumulator-rule match=\"item\" select=\"$value - 1\"/></xsl:accumulator>";
        var validator = Inline("doc", "accumulator-before('n') = 2 and accumulator-after('n') = 0", declarations);

        await Assert.That(Validate(validator, "<doc><item/><item/></doc>").IsValid).IsTrue();
    }
}
