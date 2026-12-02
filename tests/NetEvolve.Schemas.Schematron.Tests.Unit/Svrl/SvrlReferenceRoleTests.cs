namespace NetEvolve.Schemas.Schematron.Tests.Unit.Svrl;

using System.Buffers;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using NetEvolve.Schemas.Schematron.Svrl;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>role</c> of a referenced diagnostic or property is carried on the finding and written on <c>svrl:diagnostic-reference</c> and
/// <c>svrl:property-reference</c> when it is not empty (#808): static or a whole-value <c>$name</c> evaluated when the assertion fires.
/// </summary>
public class SvrlReferenceRoleTests
{
    private static readonly XNamespace Svrl = "http://purl.oclc.org/dsdl/svrl";

    private static XDocument Run(string let, string role, string instance = "<a/>")
    {
        var output = new ArrayBufferWriter<byte>();
        using (var sink = new SvrlReportSink(output))
        {
            _ = Validate(
                Build(
                        "<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\" schematronEdition=\"2025\"><pattern><rule context=\"a\">"
                            + let
                            + "<report test=\"true()\" properties=\"p1\" diagnostics=\"d1\"/></rule></pattern>"
                            + $"<properties><property id=\"p1\" role=\"{role}\">x</property></properties>"
                            + $"<diagnostics><diagnostic id=\"d1\" role=\"{role}\">y</diagnostic></diagnostics></schema>"
                    )
                    .WithReportSink(sink),
                instance
            );
        }

        return XDocument.Parse(SvrlRuns.Text(output.WrittenSpan.ToArray()));
    }

    [Test]
    public async Task StaticRole_IsWrittenOnBothReferences()
    {
        var svrl = Run(string.Empty, "info");

        await Assert
            .That((string?)svrl.Descendants(Svrl + "diagnostic-reference").Single().Attribute("role"))
            .IsEqualTo("info");
        await Assert
            .That((string?)svrl.Descendants(Svrl + "property-reference").Single().Attribute("role"))
            .IsEqualTo("info");
    }

    [Test]
    public async Task DynamicRole_IsEvaluatedPerFiredAssertion()
    {
        var svrl = Run("<let name=\"r\" value=\"name()\"/>", "$r", "<o><a/><a/></o>");
        // The two fired assertions each read the variable of their own context node, both named a.
        var roles = svrl.Descendants(Svrl + "diagnostic-reference").Select(e => (string)e.Attribute("role")!).ToArray();

        await Assert.That(roles).IsEquivalentTo(["a", "a"]);
    }

    [Test]
    public async Task DynamicRole_VariesWithTheNode()
    {
        var svrl = Run("<let name=\"r\" value=\"string(@k)\"/>", "$r", "<o><a k=\"x\"/><a k=\"y\"/></o>");
        var roles = svrl.Descendants(Svrl + "property-reference").Select(e => (string)e.Attribute("role")!).ToArray();

        await Assert.That(roles).IsEquivalentTo(["x", "y"]);
    }

    [Test]
    public async Task DynamicRole_ThatFails_IsOmitted_ReportsEvalFailed_AndKeepsTheFinding()
    {
        var svrl = Run("<let name=\"r\" value=\"(1, 2)\"/>", "$r");

        await Assert.That(svrl.Descendants(Svrl + "successful-report").Count()).IsEqualTo(1);
        await Assert.That(svrl.Descendants(Svrl + "diagnostic-reference").Single().Attribute("role")).IsNull();
        await Assert.That(svrl.Descendants(Svrl + "property-reference").Single().Attribute("role")).IsNull();
        await Assert
            .That(
                svrl.Descendants(Svrl + "error")
                    .Any(e => (string?)e.Attribute("code") == SchematronDiagnosticCodes.EvaluationFailed.ToString())
            )
            .IsTrue();
    }
}
