namespace NetEvolve.Schemas.Schematron.Tests.Unit.Readme;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Readme;

// The stx row of the binding table states what main does: the decision on #69 (STX 1.0 in the streamable subset, position-free predicates).
public class StxReadmeRowTests
{
    private const string Readme = "src/NetEvolve.Schemas.Schematron/README.md";

    private static string StxRow()
    {
        foreach (var line in ReadmeSamples.ReadText(Readme).Split('\n'))
        {
            if (line.StartsWith("| `stx` |", StringComparison.Ordinal))
            {
                return line;
            }
        }

        throw new InvalidOperationException("The stx row is missing.");
    }

    [Test]
    public async Task StxRow_NamesTheNormativeReferenceAndNoOpenQuestion()
    {
        var row = StxRow();

        await Assert.That(row).Contains("STX 1.0");
        await Assert.That(row).DoesNotContain("open design question");
        await Assert.That(row).Contains("no conformance suite");
    }

    [Test]
    public async Task StxRow_DescribesPredicatesAndTheLocationPath()
    {
        var row = StxRow();

        await Assert.That(row).Contains("position-free");
        await Assert.That(row).DoesNotContain("A finding has no location path");
    }
}
