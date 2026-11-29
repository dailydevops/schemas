namespace NetEvolve.Schemas.Schematron.Tests.Unit.Phases;

using System;
using System.Threading;
using System.Threading.Tasks;

public class PhaseWhenTests
{
    private static string Schema(string when, string phaseContent = "") => $"""
        <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" schematronEdition="2025">
          <sch:let name="limit" value="5"/>
          <sch:phase id="gated" when="{when}">{phaseContent}<sch:active pattern="a"/></sch:phase>
          <sch:phase id="plain"><sch:active pattern="a"/></sch:phase>
          <sch:pattern id="a"><sch:rule context="order"><sch:assert test="@total &lt; 0">negative</sch:assert></sch:rule></sch:pattern>
        </sch:schema>
        """;

    private static async Task<bool> IsValid(
        string schema,
        string phase,
        string instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(schema).WithPhase(phase).BuildAsync(cancellationToken);
        var result = await validator.ValidateAsync(instance.AsMemory(), cancellationToken: cancellationToken);
        return result.IsValid;
    }

    [Test]
    public async Task WhenFalse_ActivatesNoPattern(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = await IsValid(Schema("/order/@total > 100"), "gated", "<order total=\"1\"/>", cancellationToken);

        await Assert.That(valid).IsTrue();
    }

    [Test]
    public async Task WhenTrue_KeepsThePatternsActive(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = await IsValid(Schema("/order/@total &lt; 100"), "gated", "<order total=\"1\"/>", cancellationToken);

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task When_IsEvaluatedPerDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForSchematron(Schema("/order/@total > 100"))
            .WithPhase("gated")
            .BuildAsync(cancellationToken);

        var skipped = await validator.ValidateAsync(
            "<order total=\"1\"/>".AsMemory(),
            cancellationToken: cancellationToken
        );
        var active = await validator.ValidateAsync(
            "<order total=\"500\"/>".AsMemory(),
            cancellationToken: cancellationToken
        );

        await Assert.That(skipped.IsValid).IsTrue();
        await Assert.That(active.IsValid).IsFalse();
    }

    [Test]
    public async Task When_SeesSchemaAndPhaseLets(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Schema("/order/@total > $limit * $factor", "<sch:let name=\"factor\" value=\"2\"/>");

        await Assert.That(await IsValid(schema, "gated", "<order total=\"9\"/>", cancellationToken)).IsTrue();
        await Assert.That(await IsValid(schema, "gated", "<order total=\"11\"/>", cancellationToken)).IsFalse();
    }

    [Test]
    public async Task WhenOfAnotherPhase_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = await IsValid(Schema("false()"), "plain", "<order total=\"1\"/>", cancellationToken);

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task WhenWithSyntaxError_FailsTheBuild(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = SchemaValidator.ForSchematron(Schema("1 +")).WithPhase("gated");

        _ = await Assert
            .That(async () => await builder.BuildAsync(cancellationToken))
            .Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task WhenWithDynamicError_FailsTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = await IsValid(Schema("error()"), "gated", "<order total=\"1\"/>", cancellationToken);

        await Assert.That(valid).IsFalse();
    }

    [Test]
    public async Task WhenReadingAFailedVariable_FailsTheRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Schema("$bad", "<sch:let name=\"bad\" value=\"error()\"/>");

        await Assert.That(await IsValid(schema, "gated", "<order total=\"1\"/>", cancellationToken)).IsFalse();
    }
}
