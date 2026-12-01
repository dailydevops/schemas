namespace NetEvolve.Schemas.Schematron.Tests.Unit.Phases;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

public class PhaseFromTests
{
    private static string Schema(string from, string? when = null) =>
        $"""
        <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" schematronEdition="2025">
          <sch:phase id="scoped" from="{from}"{(
            when is null ? "" : $" when=\"{when}\""
        )}><sch:active pattern="a"/></sch:phase>
          <sch:pattern id="a"><sch:rule context="//item"><sch:assert test="false()">bad item</sch:assert></sch:rule></sch:pattern>
        </sch:schema>
        """;

    private const string Instance = "<doc><a><item/></a><b><item/></b></doc>";

    private static async Task<string[]> Locations(string schema, string instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(schema).WithPhase("scoped").BuildAsync(cancellationToken);
        var result = await validator.ValidateAsync(instance.AsMemory(), cancellationToken: cancellationToken);
        return [.. result.Issues.Select(issue => issue.Location.ToString())];
    }

    [Test]
    public async Task From_RestrictsFiringToTheSelectedSubtree(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var locations = await Locations(Schema("/doc/a"), Instance, cancellationToken);

        await Assert.That(locations.Length).IsEqualTo(1);
        await Assert.That(locations[0]).IsEqualTo("(1,9)");
    }

    [Test]
    public async Task From_SelectingSeveralNodes_ScopesToAllOfThem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var locations = await Locations(Schema("/doc/*"), Instance, cancellationToken);

        await Assert.That(locations.Length).IsEqualTo(2);
    }

    [Test]
    public async Task From_IsRelativeToTheDocumentRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var locations = await Locations(Schema("doc/b"), Instance, cancellationToken);

        await Assert.That(locations.Length).IsEqualTo(1);
        await Assert.That(locations[0]).IsEqualTo("(1,23)");
    }

    [Test]
    public async Task From_WithEmptySelection_IsSilent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var locations = await Locations(Schema("/doc/none"), Instance, cancellationToken);

        await Assert.That(locations.Length).IsEqualTo(0);
    }

    [Test]
    public async Task From_AppliesTogetherWithWhen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Assert
            .That((await Locations(Schema("/doc/a", "true()"), Instance, cancellationToken)).Length)
            .IsEqualTo(1);
        await Assert
            .That((await Locations(Schema("/doc/a", "false()"), Instance, cancellationToken)).Length)
            .IsEqualTo(0);
    }

    [Test]
    public async Task FromWithSyntaxError_FailsTheBuild(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = SchemaValidator.ForSchematron(Schema("1 +")).WithPhase("scoped");

        _ = await Assert
            .That(async () => await builder.BuildAsync(cancellationToken))
            .Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task FromOfAnotherPhase_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForSchematron(Schema("/doc/a"))
            .WithPhase("#ALL")
            .BuildAsync(cancellationToken);
        var result = await validator.ValidateAsync(Instance.AsMemory(), cancellationToken: cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(2);
    }

    private static async Task<bool> IsValid(string schema, string instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(schema).WithPhase("scoped").BuildAsync(cancellationToken);
        return (await validator.ValidateAsync(instance.AsMemory(), cancellationToken: cancellationToken)).IsValid;
    }

    [Test]
    public async Task FromWithDynamicError_FailsTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(await IsValid(Schema("error()"), Instance, cancellationToken)).IsFalse();
    }

    [Test]
    public async Task FromReadingAFailedVariable_FailsTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Schema("$bad")
            .Replace("<sch:active", "<sch:let name=\"bad\" value=\"error()\"/><sch:active", StringComparison.Ordinal);

        await Assert.That(await IsValid(schema, Instance, cancellationToken)).IsFalse();
    }

    [Test]
    public async Task FromFailing_FailsTheRunEvenWhenWhenIsFalse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // from is evaluated before when: a false when must not hide the failed selection.
        await Assert.That(await IsValid(Schema("error()", "false()"), Instance, cancellationToken)).IsFalse();
    }

    [Test]
    public async Task FromWithEmptySelection_StillEvaluatesWhen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // An empty selection is not an error; when still runs and its failure fails the run.
        await Assert.That(await IsValid(Schema("/doc/none", "error()"), Instance, cancellationToken)).IsFalse();
    }
}
