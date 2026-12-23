namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Registry;

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.SuitePins;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;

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
        await Assert.That(QueryBindingNames.IsXslt3OrLater(name)).IsEqualTo(expected);

    [Test]
    [Arguments("xslt3", true)]
    [Arguments("XSLT3", true)]
    [Arguments("xslt2", false)]
    [Arguments(null, false)]
    public async Task IsXslt3OrLater_IgnoringCase_MatchesTheSpellingOfASchema(string? name, bool expected) =>
        await Assert.That(QueryBindingNames.IsXslt3OrLater(name, ignoreCase: true)).IsEqualTo(expected);

    [Test]
    public async Task ModeToken_WithoutABinding_ReadsLikeABindingBelowXslt3()
    {
        var scope = new QueryStaticScope([], [], null, SchematronEdition.Iso2016);
        var context = new XsltCompileContext(default, scope, static _ => null, new FakeProblemSink());

        var unnamed = XsltModes.TryReadToken(context, "#unnamed", XsltModes.All, out _, out var constraint, out _);

        await Assert.That(unnamed).IsFalse();
        await Assert.That(constraint).IsEqualTo("XTSE0020");
    }

    [Test]
    public async Task ApplyMode_WithoutABinding_IsTheUnnamedModeDespiteDefaultMode()
    {
        var node = FunctionTree.Declaration(
            FunctionTree.X("apply-templates", 10, FunctionTree.A("default-mode", "other"))
        );
        var scope = new QueryStaticScope([], [], null, SchematronEdition.Iso2016);
        var context = new XsltCompileContext(node, scope, static _ => null, new FakeProblemSink());

        var read = XsltModes.TryReadApplyMode(context, out var mode);

        await Assert.That(read).IsTrue();
        await Assert.That(mode).IsEqualTo(XsltModes.Default);
    }

    [Test]
    public async Task CompositeKey_WithoutABinding_IsReportedBeforeTheMatchNeedsABinding()
    {
        var node = FunctionTree.Declaration(Kx.Key("k", "*", "'1'", 10, FunctionTree.A("composite", "yes")));
        var scope = new QueryStaticScope([], [], null, SchematronEdition.Iso2016);
        var problems = new FakeProblemSink();
        var context = new XsltCompileContext(node, scope, static _ => null, problems);

        await Assert
            .That(() => new XsltKeyInstruction().TryCompile(context, out _, out _))
            .Throws<InvalidOperationException>();
        await Assert.That(problems.Problems[0].Message).Contains("composite");
    }

    [Test]
    public async Task Source_HasNoXslt3LiteralOutsideThePredicateAndTheRegistrations(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var root = Path.Combine(SuitePinFiles.RepositoryRoot, "src", "NetEvolve.Schemas.Schematron");
        string[] allowed = ["QueryBindingNames.cs", "QueryBindingRegistry.cs", "PipelineBindings.cs"];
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
