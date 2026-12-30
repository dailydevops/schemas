namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Linq;
using System.Threading.Tasks;

/// <summary>The reading of a test set: environments by reference, case-level overrides, and the initial call.</summary>
public class Xslt30TestSetReaderTests
{
    private const string Set =
        "<environment name=\"A\"><stylesheet file=\"a.xsl\"/><source role=\".\" file=\"a.xml\" streaming=\"true\"/></environment>"
        + "<test-case name=\"ref\"><description/><environment ref=\"A\"/><test><initial-template name=\"main\"/></test><result><assert-xml><![CDATA[<out/>]]></assert-xml></result></test-case>"
        + "<test-case name=\"own\"><description/><environment ref=\"A\"/><test><stylesheet file=\"b.xsl\"/><initial-template name=\"main\"/><param name=\"p\" select=\"1 + 1\"/></test><result><error code=\"XTSE0010\"/></result></test-case>"
        + "<test-case name=\"mode\"><description/><test><stylesheet file=\"c.xsl\"/><initial-mode name=\"m\"/></test><result><assert-string-value>x</assert-string-value></result></test-case>";

    [Test]
    public async Task Read_ResolvesTheEnvironmentOfACase_AndLetsTheCaseOverrideTheStylesheet()
    {
        using var fixture = new Xslt30Fixture();
        var path = fixture.WriteSet("tests/strm/sf-x/_set.xml", "sf-x", Set);

        var set = Xslt30TestSetReader.Read(path);
        var byName = set.Cases.ToDictionary(c => c.Name);

        await Assert.That(set.Name).IsEqualTo("sf-x");
        await Assert.That(byName["ref"].StylesheetFile).EndsWith("a.xsl");
        await Assert.That(byName["ref"].InitialTemplate).IsEqualTo("main");
        await Assert.That(byName["ref"].ContextSource!.File).EndsWith("a.xml");
        await Assert.That(byName["own"].StylesheetFile).EndsWith("b.xsl");
        await Assert.That(byName["own"].Params.Single().Name).IsEqualTo("p");
        await Assert.That(byName["own"].Params.Single().Select).IsEqualTo("1 + 1");
        await Assert.That(byName["mode"].InitialMode).IsEqualTo("m");
        await Assert.That(byName["mode"].InitialTemplate).IsNull();
        await Assert.That(byName["ref"].Id).IsEqualTo("sf-x/ref");
    }
}
