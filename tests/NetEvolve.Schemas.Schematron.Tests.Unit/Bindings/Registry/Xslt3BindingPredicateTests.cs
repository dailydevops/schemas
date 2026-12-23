namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Registry;

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Tests.Unit.SuitePins;

public class Xslt3BindingPredicateTests
{
    [Test]
    [Arguments("xslt3", true)]
    [Arguments("xslt2", false)]
    [Arguments("xpath31", false)]
    [Arguments("xpath4", false)]
    [Arguments("stx", false)]
    [Arguments("XSLT3", false)]
    [Arguments(null, false)]
    public async Task IsXslt3OrLater_ByName_IsTrueOnlyForXslt3(string? name, bool expected) =>
        await Assert.That(XPathQueryBinding.IsXslt3OrLater(name)).IsEqualTo(expected);

    [Test]
    [Arguments("xslt3", true)]
    [Arguments("XSLT3", true)]
    [Arguments("xslt2", false)]
    [Arguments(null, false)]
    public async Task IsXslt3OrLater_IgnoringCase_MatchesTheSpellingOfASchema(string? name, bool expected) =>
        await Assert.That(XPathQueryBinding.IsXslt3OrLater(name, ignoreCase: true)).IsEqualTo(expected);

    [Test]
    public async Task Source_HasNoXslt3LiteralOutsideThePredicateAndTheRegistrations(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = Path.Combine(SuitePinFiles.RepositoryRoot, "src", "NetEvolve.Schemas.Schematron");
        string[] allowed = ["XPathQueryBinding.cs", "QueryBindingRegistry.cs", "PipelineBindings.cs"];
        var offenders = new System.Collections.Generic.List<string>();
        foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (
                file.Contains(
                    $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
                || file.Contains(
                    $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
                || allowed.Contains(Path.GetFileName(file))
            )
            {
                continue;
            }

            var lines = await File.ReadAllLinesAsync(file, cancellationToken);
            if (
                lines.Any(line =>
                    !line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                    && line.Contains("\"xslt3\"", StringComparison.Ordinal)
                )
            )
            {
                offenders.Add(Path.GetRelativePath(root, file));
            }
        }

        await Assert.That(offenders).IsEmpty();
    }
}
