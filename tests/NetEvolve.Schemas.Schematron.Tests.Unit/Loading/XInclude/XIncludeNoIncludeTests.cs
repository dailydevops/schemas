namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using System.Threading;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.XInclude;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

/// <summary>A document without an <c>xi:include</c> element and without a system identifier resolves to the content it already has.</summary>
public class XIncludeNoIncludeTests
{
    private const string Plain =
        "<root xmlns=\"urn:t\" xmlns:p=\"urn:p\" xml:lang=\"en\" xml:base=\"http://example.test/a/\">"
        + "<!--c--><?pi data?><a p:x=\"1\" xml:lang=\"de\">text<b/>tail</a><c xml:base=\"sub/\"><![CDATA[<raw>]]></c></root>";

    [Test]
    public async Task Run_WithoutSystemId_KeepsTheContentAndTheBaseUris()
    {
        var outcome = Run(Plain, new FakeResources(), systemId: null);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert
            .That(outcome.Text)
            .IsEqualTo(
                "<root lang=\"en\" base=\"http://example.test/a/\"><!--c--><?pi data?>"
                    + "<a x=\"1\" lang=\"de\">text<b></b>tail</a><c base=\"sub/\"><raw></c></root>"
            );
        await Assert.That(outcome.Document.FirstChild.BaseUri?.OriginalString).IsEqualTo("http://example.test/a/");
        await Assert.That(outcome.Problems).IsEmpty();
    }

    [Test]
    public async Task Run_WithoutSystemId_AndNoIncludeElement_AllocatesLittle()
    {
        var resolver = new XIncludeResolver(new FakeResources(), ValidationLimits.Default, IncludeProblems.Codes);
        var document = Load(Plain);
        var problems = new FakeProblemSink();

        // The pump into a second tree costs several kilobytes; a document without an include has nothing to merge.
        AllocationAssert.AtMost(
            1024,
            () => resolver.TryResolve(document, null, problems, CancellationToken.None, out _),
            warmups: 50
        );
        await Task.CompletedTask;
    }
}
