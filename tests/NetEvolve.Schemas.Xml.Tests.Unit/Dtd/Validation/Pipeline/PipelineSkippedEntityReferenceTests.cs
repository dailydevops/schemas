namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline;

using NetEvolve.Schemas.Xml.Dtd.Contracts;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline.PipelineHarness;

/// <summary>The validity constraint Entity Declared for the references that the reader skips (#647).</summary>
public class PipelineSkippedEntityReferenceTests
{
    // A parameter-entity reference in the internal subset makes a reference to an undeclared entity a validity matter (section 4.1).
    private const string Subset = "<!ENTITY % p \"<!ELEMENT r ANY>\"> %p; <!ATTLIST r k CDATA #IMPLIED>";

    [Test]
    public async Task SkippedReference_InContent_ReportsEntityDeclared()
    {
        var result = Validate(Doc(Subset, "<r>a&x;b</r>"));

        var issue = result.Issues.Issues.Single(i => i.Code == DtdValidityCodes.XML5024.Code);
        await Assert.That(result.IsWellFormed).IsTrue();
        await Assert.That(issue.Message).Contains("'x'");
        await Assert.That(issue.Location.Line).IsEqualTo(2);
        await Assert.That(issue.Location.Column).IsEqualTo(5);
    }

    [Test]
    public async Task SkippedReference_InAttributeValue_ReportsEntityDeclared()
    {
        var result = Validate(Doc(Subset, "<r k=\"a&y;b\"/>"));

        var issue = result.Issues.Issues.Single(i => i.Code == DtdValidityCodes.XML5024.Code);
        await Assert.That(result.IsWellFormed).IsTrue();
        await Assert.That(issue.Message).Contains("'y'");
    }

    [Test]
    public async Task SkippedReference_InNestedAttributeEntity_ReportsEntityDeclared()
    {
        var result = Validate(Doc("<!ENTITY e \"1&z;2\">" + Subset, "<r k=\"&e;\"/>"));

        var issue = result.Issues.Issues.Single(i => i.Code == DtdValidityCodes.XML5024.Code);
        await Assert.That(issue.Message).Contains("'z'");
    }

    [Test]
    public async Task DeclaredReference_ReportsNoEntityDeclared()
    {
        var result = Validate(Doc("<!ENTITY d \"v\">" + Subset, "<r k=\"&d;\">&d;</r>"));

        await Assert.That(result.Issues.Issues.Any(i => i.Code == DtdValidityCodes.XML5024.Code)).IsFalse();
    }

    [Test]
    public async Task SkippedReference_WithTheSinkOfAStruct_DoesNotThrow()
    {
        var sink = new CountingSink();
        var result = NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline.DtdValidatingPipeline.Validate(
            Doc(Subset, "<r>&x;</r>").AsSpan(),
            ref sink
        );

        await Assert.That(result.Issues.Issues.Count(i => i.Code == DtdValidityCodes.XML5024.Code)).IsEqualTo(1);
    }
}
