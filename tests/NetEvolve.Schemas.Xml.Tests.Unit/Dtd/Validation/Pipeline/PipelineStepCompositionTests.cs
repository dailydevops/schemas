namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline;

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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

    // The steps see the facts of every attribute of a start tag: more attributes and longer values than a first buffer
    // holds, namespace declarations, defaults, and values that the declared type collapsed.
    [Test]
    public async Task Validate_WithSteps_SeesTheAttributeFactsOfEveryStartTag()
    {
        var value = new string('v', 600);
        var xml =
            "<!DOCTYPE r [<!ELEMENT r (a*)><!ELEMENT a EMPTY><!ATTLIST r xmlns CDATA #IMPLIED>"
            + "<!ATTLIST a t NMTOKENS #IMPLIED d CDATA 'def' l CDATA #IMPLIED a1 CDATA #IMPLIED a2 CDATA #IMPLIED>]>\n"
            + $"<r xmlns='u'><a t='  x   y ' l='{value}' a1='1' a2='2' b1='3' b2='4' b3='5' b4='6' b5='7'/><a d='e'/></r>";
        var step = new CapturingStep();

        _ = Run(xml, step);

        await Assert
            .That(string.Join("\n", step.Elements))
            .IsEqualTo(
                "r@2:1 xmlns=u:Cdata\n"
                    + $"a@2:14 t=x y:NmTokens~ l={value}:Cdata a1=1:Cdata a2=2:Cdata b1=3:- b2=4:- b3=5:- b4=6:- b5=7:- d=def:Cdata!\n"
                    + "/a@2:14\n"
                    + $"a@2:{value.Length + 85} d=e:Cdata\n"
                    + $"/a@2:{value.Length + 85}\n"
                    + $"/r@2:{value.Length + 95}"
            );
    }

    // The values of a stream arrive in chunks; the messages still name the attribute and its value.
    [Test]
    public async Task ValidateAsync_WithValuesBeyondOneChunk_ReportsTheNamesAndValues(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = new string('v', 100_000);
        var xml =
            "<!DOCTYPE r [<!ELEMENT r EMPTY><!ATTLIST r a (x) #IMPLIED b CDATA #IMPLIED>]>"
            + $"<r a='{value}' b='{value}' c='1'/>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        var actual = await DtdValidatingPipeline.ValidateAsync(
            stream,
            documentUri: DocumentUri,
            cancellationToken: cancellationToken
        );

        await Assert.That(Describe(actual)).IsEqualTo(Describe(Separate(xml)));
        await Assert.That(actual.Issues.Issues.Count).IsEqualTo(2);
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
