namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>The engine runs a case through the internal stylesheet runner, with a resolver that reaches the suite folder and nothing else.</summary>
public class Xslt30EngineTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static Xslt30Case Single(Xslt30Fixture fixture, string stylesheet, string set = "sf-e", string name = "c")
    {
        _ = fixture.WriteCatalog((set, $"tests/strm/{set}/_set.xml"));
        _ = fixture.Write($"tests/strm/{set}/{name}.xsl", stylesheet);
        _ = fixture.WriteSet(
            $"tests/strm/{set}/_set.xml",
            set,
            $"<test-case name=\"{name}\"><description/><test><stylesheet file=\"{name}.xsl\"/><initial-template name=\"main\"/></test><result><assert>true()</assert></result></test-case>"
        );
        return Xslt30Selector.Select(fixture.Root).Cases.Single();
    }

    [Test]
    public async Task Run_ExecutesAStreamedSourceDocument_AndDeliversTheResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var fixture = new Xslt30Fixture();
        _ = fixture.Write("tests/strm/sf-e/data.xml", "<list><i>1</i><i>2</i><i>3</i></list>");
        var testCase = Single(
            fixture,
            $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:template name=\"main\"><out><xsl:source-document href=\"data.xml\" streamable=\"yes\"><xsl:value-of select=\"count(//i)\"/></xsl:source-document></out></xsl:template></xsl:stylesheet>"
        );

        var observation = Xslt30Engine.Run(testCase, fixture.Root, cancellationToken);

        await Assert.That(observation.Succeeded).IsTrue();
        await Assert
            .That(
                Xslt30Judge
                    .Judge(
                        System.Xml.Linq.XElement.Parse(
                            $"<result xmlns=\"{Xslt30Fixture.CatalogNamespace}\"><assert-xml><![CDATA[<out>3</out>]]></assert-xml></result>"
                        ),
                        observation
                    )
                    .Passed
            )
            .IsTrue();
    }

    [Test]
    public async Task Run_DoesNotReadOutsideTheSuiteFolder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var fixture = new Xslt30Fixture();
        var outside = fixture.Write("outside.xml", "<secret/>");
        var testCase = Single(
            fixture,
            $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:template name=\"main\"><out><xsl:copy-of select=\"doc('../../../outside.xml')\"/></out></xsl:template></xsl:stylesheet>"
        );
        // The suite root is the folder "tests/strm" of the fixture, so "outside.xml" lies above it.
        var observation = Xslt30Engine.Run(
            testCase,
            System.IO.Path.Combine(fixture.Root, "tests", "strm"),
            cancellationToken
        );

        await Assert.That(observation.Succeeded).IsFalse();
        await Assert.That(outside).IsNotNull();
    }

    [Test]
    public async Task Run_ReportsAStaticError_WithItsXsltCode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var fixture = new Xslt30Fixture();
        var testCase = Single(
            fixture,
            $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:template name=\"main\"><xsl:bogus/></xsl:template></xsl:stylesheet>"
        );

        var observation = Xslt30Engine.Run(testCase, fixture.Root, cancellationToken);

        await Assert.That(observation.Succeeded).IsFalse();
        await Assert.That(observation.Codes.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Run_ThrowsForATokenThatIsCancelledBeforeTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var fixture = new Xslt30Fixture();
        var testCase = Single(
            fixture,
            $"<xsl:stylesheet version=\"3.0\" {Xsl}><xsl:template name=\"main\"><out/></xsl:template></xsl:stylesheet>"
        );
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await cancelled.CancelAsync();

        _ = await Assert
            .That(() => Xslt30Engine.Run(testCase, fixture.Root, cancelled.Token))
            .Throws<OperationCanceledException>();
    }
}
