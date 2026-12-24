namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The attribute <c>trusted</c> of <c>xsl:evaluate</c> (XSLT 4.0 draft, #2897): under <c>xslt4</c> the default is <c>no</c>, so the
/// evaluated expression reaches no external resource even when the resolver of the validator would serve it; <c>yes</c> hands
/// the access back to that resolver. Under <c>xslt3</c> nothing changes.
/// </summary>
public class EvaluateTrustedTests
{
    private const string Data = "file:///schemas/data.txt";
    private static readonly SchematronCompileOptions Enabled = new(allowDynamicEvaluation: true);

    private static string Schema(string binding, string attributes, string expression) =>
        Wrap(
            "<ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + $"<xsl:variable name=\"t\"><xsl:evaluate xpath=\"&quot;{expression}&quot;\"{attributes}/></xsl:variable>"
                + "<pattern id=\"p\"><rule context=\"r\"><assert test=\"string($t) = 'synthetic'\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
        );

    private static ISchematronValidator Build(string binding, string attributes, string expression) =>
        SchemaValidator
            .ForSchematron(Schema(binding, attributes, expression).AsSpan(), EvaluateTests.SystemId, Enabled)
            .WithResolver(new InMemoryResourceResolver().Add(Data, Encoding.UTF8.GetBytes("synthetic")))
            .Build();

    private static string Text => $"unparsed-text('{Data}')";

    [Test]
    public async Task Xslt4_Default_DeniesTheExternalResourceEvenWhenTheResolverServesIt()
    {
        var result = Validate(Build("xslt4", "", Text), "<r/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(Describe(result)).Contains("NES3301");
    }

    [Test]
    public async Task Xslt4_TrustedNo_DeniesTheExternalResource()
    {
        var result = Validate(Build("xslt4", " trusted=\"no\"", Text), "<r/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(Describe(result)).Contains("NES3301");
    }

    [Test]
    public async Task Xslt4_TrustedYes_LetsTheResolverServeTheExternalResource()
    {
        var result = Validate(Build("xslt4", " trusted=\"yes\"", Text), "<r/>");

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    [Test]
    public async Task Xslt4_TrustedYes_DocumentsAreServedToo()
    {
        var result = Validate(Build("xslt4", " trusted=\"yes\"", $"string(doc-available('{Data}'))"), "<r/>");

        await Assert.That(Describe(result)).DoesNotContain("NES3301");
    }

    [Test]
    public async Task Xslt4_Untrusted_StillEvaluatesAnExpressionWithoutExternalAccess()
    {
        var result = Validate(Build("xslt4", "", "concat('syn', 'thetic')"), "<r/>");

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    [Test]
    public async Task Xslt4_TrustedWithOtherValue_FailsTheBuildWithAnErrorThatNamesTheAttribute()
    {
        var failure = Capture(() => _ = Build("xslt4", " trusted=\"maybe\"", Text));

        await Assert.That(failure.Issues[0].Message).Contains("trusted");
    }

    [Test]
    public async Task Xslt3_WithoutTheAttribute_KeepsTheAccessOfTheResolver()
    {
        var result = Validate(Build("xslt3", "", Text), "<r/>");

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }
}
