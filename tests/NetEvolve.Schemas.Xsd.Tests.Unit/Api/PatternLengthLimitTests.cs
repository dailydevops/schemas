namespace NetEvolve.Schemas.Xsd.Tests.Unit.Api;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

public class PatternLengthLimitTests
{
    // One alternative per code, so the pattern is longer than the default of 4,096 characters.
    private static readonly string LongPattern = string.Join("|", Enumerable.Range(0, 1000).Select(i => "c" + i));

    private static readonly string Schema = $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="code"><xs:restriction base="xs:string"><xs:pattern value="{LongPattern}"/></xs:restriction></xs:simpleType>
          <xs:element name="e" type="code"/>
        </xs:schema>
        """;

    private static readonly string TwoPatterns = $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="code"><xs:restriction base="xs:string"><xs:pattern value="{LongPattern}"/><xs:pattern value="x"/></xs:restriction></xs:simpleType>
          <xs:element name="e" type="code"/>
        </xs:schema>
        """;

    private static readonly string SimpleContent = $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:complexType name="b"><xs:simpleContent><xs:extension base="xs:string"/></xs:simpleContent></xs:complexType>
          <xs:complexType name="t"><xs:simpleContent><xs:restriction base="b"><xs:pattern value="{LongPattern}"/></xs:restriction></xs:simpleContent></xs:complexType>
          <xs:element name="e" type="t"/>
        </xs:schema>
        """;

    private static readonly ValidationLimits Raised = ValidationLimits.Default.WithMaxPatternLength(
        ValidationLimits.MaxPatternLengthCeiling
    );

    private static XsdValidatorBuilder Builder(string schema, ValidationLimits limits) =>
        SchemaValidator.ForXsd().WithVersion(XsdVersion.V11).WithLimits(limits).AddSchema(schema.AsMemory());

    [Test]
    public async Task LongPattern_DefaultLimits_IsASchemaError()
    {
        await Assert.That(LongPattern.Length).IsGreaterThan(4_096);
        await Assert.That(() => Builder(Schema, ValidationLimits.Default).Build()).Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task LongPattern_RaisedLimit_CompilesAndValidates(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await Builder(Schema, Raised).BuildAsync(cancellationToken);

        await Assert
            .That(validator.Validate("<e>c999</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsTrue();
        await Assert
            .That(validator.Validate("<e>c1000</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsFalse();
    }

    [Test]
    public async Task LongPattern_TwoPatternsInOneStep_RaisedLimit_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await Builder(TwoPatterns, Raised).BuildAsync(cancellationToken);

        await Assert
            .That(validator.Validate("<e>x</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsTrue();
        await Assert
            .That(validator.Validate("<e>c0</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsTrue();
    }

    [Test]
    public async Task LongPattern_SimpleContentRestriction_RaisedLimit_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await Builder(SimpleContent, Raised).BuildAsync(cancellationToken);

        await Assert
            .That(validator.Validate("<e>c5</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsTrue();
    }
}
