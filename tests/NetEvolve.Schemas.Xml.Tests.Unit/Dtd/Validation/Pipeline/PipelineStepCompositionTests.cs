namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline;

using System;
using System.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline.PipelineHarness;

/// <summary>
/// The default run of the validating reader mode reports the same issues, in the same order, as a run of the separate
/// steps of <see cref="DtdValidatingPipeline.CreateSteps"/>.
/// </summary>
public class PipelineStepCompositionTests
{
    [Test]
    // Attribute, identity, and content model issues of one start tag, and identity issues at the end of the document.
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r (a*)><!ELEMENT a EMPTY><!ATTLIST a i ID #IMPLIED r IDREF #IMPLIED k (x|y) #IMPLIED m CDATA #REQUIRED>]>"
            + "<r><a i='1' r='no' k='z'/><a i='b' m=''/><a i='b' m=''/><b c='d'/></r>",
        "NES1520,NES1519,NES1509,NES1509,NES1504,NES1504,NES1505,NES1512"
    )]
    // Every kind of content of an EMPTY element, and content that ends too early.
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r (a,a,a,a)><!ELEMENT a EMPTY>]><r><a> </a><a><!--c--></a><a><?p?></a></r>",
        "NES1504,NES1504,NES1504,NES1504"
    )]
    // Root element type, declaration-time issues of several steps, entity and notation values.
    [Arguments(
        "<!DOCTYPE x [<!ELEMENT r (#PCDATA|z)*><!ATTLIST r i ID 'd' e ENTITY #IMPLIED n NOTATION (q) #IMPLIED>]>"
            + "<r e='no' n='w'>t</r>",
        "NES1511,NES1525,NES1601,NES1513,NES1515,NES1501"
    )]
    [Arguments("<r a='1'>t<!--c--><?p?></r>", "NES1610,NES1504")]
    // Element types that return after the first start tag, and written names that differ only in the prefix.
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r ANY><!ELEMENT a (p:a)><!ELEMENT p:a EMPTY><!ATTLIST p:a k CDATA #REQUIRED>]>"
            + "<r xmlns:p='u' xmlns:q='v'><a><p:a k='1'/></a><a><q:a/></a><a xmlns='u'><p:a/></a><q:a k='2'/><p:a k='3'>t</p:a></r>",
        "NES1505,NES1505,NES1504,NES1504,NES1505,NES1520,NES1504,NES1505,NES1504"
    )]
    // More distinct element names than a first lookup buffer holds, declared and undeclared, each used twice.
    [Arguments(
        "<!DOCTYPE r [<!ELEMENT r ANY><!ELEMENT e19 EMPTY>]><r><e0/><e1/><e2/><e3/><e4/><e5/><e6/><e7/><e8/><e9/>"
            + "<e10/><e11/><e12/><e13/><e14/><e15/><e16/><e17/><e18/><e19/><e19>t</e19><e0 x='1'/></r>",
        "NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1504,NES1505"
    )]
    public async Task Validate_Default_ReportsTheIssuesOfTheSeparateSteps(string xml, string codes)
    {
        var expected = Separate(xml);
        var actual = Validate(xml);

        await Assert.That(string.Join(",", actual.Issues.Issues.Select(i => i.Code))).IsEqualTo(codes);
        await Assert.That(Describe(actual)).IsEqualTo(Describe(expected));
    }

    [Test]
    public async Task Validate_Default_WithStandaloneAndSkippedReference_ReportsTheIssuesOfTheSeparateSteps()
    {
        const string Xml =
            "<?xml version='1.0'?><!DOCTYPE r [<!ELEMENT r (a)><!ELEMENT a EMPTY>"
            + "<!ENTITY % p SYSTEM 'p.ent'>%p;]><r>\n<a>&u;</a></r>";

        var expected = Separate(Xml);
        var actual = Validate(Xml);

        await Assert.That(actual.Issues.Issues.Count).IsGreaterThan(0);
        await Assert.That(Describe(actual)).IsEqualTo(Describe(expected));
    }

    private static string Describe(DtdPipelineResult result) =>
        string.Join(
            "\n",
            result.Issues.Issues.Select(i => $"{i.Code} {i.Severity} {i.Location} {i.Constraint}: {i.Message}")
        );

    private static DtdPipelineResult Separate(string xml)
    {
        var sink = new RecordingSink();

        return DtdValidatingPipeline.Validate(
            xml.AsSpan(),
            ref sink,
            documentUri: DocumentUri,
            steps: DtdValidatingPipeline.CreateSteps(XmlReaderLimits.Default)
        );
    }
}
