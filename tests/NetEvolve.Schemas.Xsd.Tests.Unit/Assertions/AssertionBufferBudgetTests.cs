namespace NetEvolve.Schemas.Xsd.Tests.Unit.Assertions;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>The characters that nested asserted elements buffer count against MaxInputSize once per run, not once per subtree (#1904).</summary>
public sealed class AssertionBufferBudgetTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="section" type="s"/>
          <xs:complexType name="s" mixed="true">
            <xs:sequence><xs:element ref="section" minOccurs="0"/></xs:sequence>
            <xs:assert test="true()"/>
          </xs:complexType>
        </xs:schema>
        """;

    private static string Nested(int depth, string text) =>
        string.Concat(Enumerable.Repeat("<section>", depth))
        + text
        + string.Concat(Enumerable.Repeat("</section>", depth));

    private static async Task<ValidationResult> RunAsync(
        string instance,
        long maxInputSize,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .WithLimits(ValidationLimits.Default.WithMaxInputSize(maxInputSize))
            .AddSchema(Schema.AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);
        return validator.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken);
    }

    [Test]
    public async Task Validate_NestedAssertedElements_ChargeTheLimitOncePerRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Each of the 8 open subtrees alone holds about 40 characters of text and 8 start tags, below 200; together they are 8 times that.
        var result = await RunAsync(Nested(8, new string('x', 40)), 200, cancellationToken);

        await Assert.That(result.Issues.Any(i => i.Code == CoreDiagnosticCodes.InputSizeLimitExceeded)).IsTrue();
    }

    [Test]
    public async Task Validate_NestedAssertedElementsWithinTheLimit_AreEvaluated(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(Nested(8, new string('x', 40)), 100_000, cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_SiblingAssertedElements_ReleaseTheirCharacters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The siblings come one after the other, so the buffer of one is released before the next one starts.
        var schema = Schema.Replace("minOccurs=\"0\"", "minOccurs=\"0\" maxOccurs=\"50\"", StringComparison.Ordinal);
        var validator = await SchemaValidator
            .ForXsd()
            .WithLimits(ValidationLimits.Default.WithMaxInputSize(410))
            .AddSchema(schema.AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);
        var instance =
            "<section>"
            + string.Concat(Enumerable.Repeat("<section>" + new string('y', 20) + "</section>", 10))
            + "</section>";

        var result = validator.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(result.Issues.Count(i => i.Code == CoreDiagnosticCodes.InputSizeLimitExceeded)).IsEqualTo(0);
    }
}
