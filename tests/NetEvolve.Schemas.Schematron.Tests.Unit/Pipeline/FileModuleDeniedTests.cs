namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>A Schematron host does not carry a file access policy over by itself: the functions of the EXPath File Module stay denied in a query.</summary>
public class FileModuleDeniedTests
{
    private const string Attributes = " queryBinding=\"xpath4\" schematronEdition=\"2025\"";

    [Test]
    [Arguments("file:exists('a.txt')")]
    [Arguments("file:read-text('a.txt') = 'x'")]
    [Arguments("file:dir-separator() = '/'")]
    [Arguments("exists(file:list('.'))")]
    public async Task EveryFunction_InAnXPath4Query_IsDenied(string test)
    {
        var validator = Build(
            Wrap(
                $"<ns prefix=\"file\" uri=\"http://expath.org/ns/file\"/><pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                Attributes
            )
        );

        var result = Validate(validator, "<a/>");

        await Assert
            .That(
                result.Issues.Any(issue =>
                    issue.Constraint?.Contains("access-denied", System.StringComparison.Ordinal) == true
                )
            )
            .IsTrue();
    }
}
