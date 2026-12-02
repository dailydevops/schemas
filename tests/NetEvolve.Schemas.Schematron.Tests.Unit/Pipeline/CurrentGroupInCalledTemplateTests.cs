namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The current group in a called or applied template (XSLT 3.0 section 14.2.1, #1956): XSLT 2.0 keeps the group of the caller, XSLT 3.0
/// starts the invoked template without one, so <c>current-group()</c> there is XTDE1061 and <c>current-grouping-key()</c> is XTDE1071.
/// </summary>
public class CurrentGroupInCalledTemplateTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Document = "<doc><e k=\"a\"/><e k=\"b\"/><e k=\"a\"/><e k=\"a\"/></doc>";

    private const string Named =
        "<xsl:template name=\"t\"><xsl:sequence select=\"count(current-group())\"/></xsl:template>"
        + "<xsl:function name=\"f:run\"><xsl:param name=\"d\"/>"
        + "<xsl:for-each-group select=\"$d/e\" group-by=\"@k\"><xsl:call-template name=\"t\"/></xsl:for-each-group></xsl:function>";

    private const string Applied =
        "<xsl:template match=\"e\"><xsl:sequence select=\"count(current-group())\"/></xsl:template>"
        + "<xsl:function name=\"f:run\"><xsl:param name=\"d\"/>"
        + "<xsl:for-each-group select=\"$d/e\" group-by=\"@k\"><xsl:apply-templates select=\"current-group()[1]\"/></xsl:for-each-group></xsl:function>";

    // The key is read in the template, to cover current-grouping-key() beside current-group().
    private const string Keyed =
        "<xsl:template name=\"t\"><xsl:sequence select=\"string(current-grouping-key())\"/></xsl:template>"
        + "<xsl:function name=\"f:run\"><xsl:param name=\"d\"/>"
        + "<xsl:for-each-group select=\"$d/e\" group-by=\"@k\"><xsl:call-template name=\"t\"/></xsl:for-each-group></xsl:function>";

    // The group is read again after the call: the instruction of the caller keeps it.
    private const string After =
        "<xsl:template name=\"t\"><xsl:sequence select=\"1\"/></xsl:template>"
        + "<xsl:function name=\"f:run\"><xsl:param name=\"d\"/>"
        + "<xsl:for-each-group select=\"$d/e\" group-by=\"@k\"><xsl:call-template name=\"t\"/><xsl:sequence select=\"count(current-group())\"/></xsl:for-each-group></xsl:function>";

    private static ISchematronValidator Inline(string binding, string declarations, string test) =>
        Build(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/>"
                    + declarations
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

    [Test]
    [Arguments(Named, "string-join(for $n in f:run(.) return string($n), ',') = '3,1'")]
    [Arguments(Applied, "string-join(for $n in f:run(.) return string($n), ',') = '3,1'")]
    [Arguments(Keyed, "string-join(f:run(.), ',') = 'a,b'")]
    public async Task Xslt2_TheInvokedTemplate_SeesTheGroupOfTheCaller(string declarations, string test)
    {
        var result = Validate(Inline("xslt2", declarations, test), Document);

        await Assert.That(result.IsValid).IsTrue().Because(test);
    }

    [Test]
    [Arguments(Named, "XTDE1061")]
    [Arguments(Applied, "XTDE1061")]
    [Arguments(Keyed, "XTDE1071")]
    public async Task Xslt3_TheInvokedTemplate_HasNoCurrentGroup(string declarations, string constraint)
    {
        var result = Validate(Inline("xslt3", declarations, "exists(f:run(.))"), Document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Constraint).IsEqualTo(constraint);
    }

    [Test]
    public async Task Xslt3_AfterTheCall_TheCallerHasItsGroupAgain()
    {
        var result = Validate(
            Inline("xslt3", After, "string-join(for $n in f:run(.) return string($n), ',') = '1,3,1,1'"),
            Document
        );

        await Assert.That(result.IsValid).IsTrue();
    }
}
