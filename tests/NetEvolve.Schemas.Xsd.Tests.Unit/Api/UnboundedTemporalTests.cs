namespace NetEvolve.Schemas.Xsd.Tests.Unit.Api;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>The opt-in of the schema compilation for temporal values beyond the 17-digit cap (#2434).</summary>
public class UnboundedTemporalTests
{
    private const string Year = "1234567890123456789";

    private static XsdValidatorBuilder Builder(string body, XsdVersion version = XsdVersion.V11) =>
        SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema($"""<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">{body}</xs:schema>""".AsMemory());

    private static string Typed(string type) => $"""<xs:element name="e" type="{type}"/>""";

    private static string Restricted(string type, string facets) =>
        $"""<xs:element name="e"><xs:simpleType><xs:restriction base="{type}">{facets}</xs:restriction></xs:simpleType></xs:element>""";

    private static async Task Check(
        XsdValidatorBuilder builder,
        string instance,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await builder.WithUnboundedTemporal(true).BuildAsync(cancellationToken);

        await Assert
            .That(validator.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsEqualTo(valid);
    }

    [Test]
    [Arguments("xs:dateTime", Year + "-01-01T00:00:00Z")]
    [Arguments("xs:dateTimeStamp", Year + "-01-01T00:00:00Z")]
    [Arguments("xs:date", Year + "-01-01")]
    [Arguments("xs:gYear", Year)]
    [Arguments("xs:duration", "P" + Year + "Y")]
    [Arguments("xs:yearMonthDuration", "P" + Year + "M")]
    public async Task BuiltInType_AcceptsBeyondTheCapOnlyWithTheFlag(
        string type,
        string value,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var instance = $"<e>{value}</e>";
        var capped = await Builder(Typed(type)).BuildAsync(cancellationToken);

        await Assert.That(capped.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken).IsValid).IsFalse();
        await Check(Builder(Typed(type)), instance, true, cancellationToken);
    }

    [Test]
    public async Task Flag_Off_IsTheDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await Builder(Typed("xs:gYear"))
            .WithUnboundedTemporal(true)
            .WithUnboundedTemporal(false)
            .BuildAsync(cancellationToken);

        await Assert
            .That(validator.Validate($"<e>{Year}</e>".AsSpan(), "urn:test:i.xml", cancellationToken).IsValid)
            .IsFalse();
        await Assert
            .That(async () =>
                await Builder(Restricted("xs:gYear", $"""<xs:minInclusive value="{Year}"/>"""))
                    .BuildAsync(cancellationToken)
            )
            .Throws<SchemaCompilationException>();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Bounds_BeyondTheCap(XsdVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = Restricted("xs:gYear", $"""<xs:minInclusive value="{Year}"/>""");

        await Check(Builder(body, version), $"<e>{Year}</e>", true, cancellationToken);
        await Check(Builder(body, version), "<e>2000</e>", false, cancellationToken);
    }

    [Test]
    public async Task Bounds_OutsideTheBaseRange_AreASchemaError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = $"""
            <xs:simpleType name="t"><xs:restriction base="xs:duration"><xs:maxInclusive value="P{Year}Y"/></xs:restriction></xs:simpleType>
            <xs:simpleType name="u"><xs:restriction base="t"><xs:maxInclusive value="P{Year}1Y"/></xs:restriction></xs:simpleType>
            """;

        await Assert
            .That(async () => await Builder(body).WithUnboundedTemporal(true).BuildAsync(cancellationToken))
            .Throws<SchemaCompilationException>();
    }

    [Test]
    public async Task Enumeration_ComparesValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = Restricted("xs:duration", $"""<xs:enumeration value="P{Year}Y"/>""");

        await Check(Builder(body), $"<e>P{Year}Y0M</e>", true, cancellationToken);
        await Check(Builder(body), "<e>P1Y</e>", false, cancellationToken);
    }

    [Test]
    public async Task ListAndUnion_UseTheBigTypes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = """
            <xs:simpleType name="l"><xs:list itemType="xs:gYear"/></xs:simpleType>
            <xs:simpleType name="u"><xs:union memberTypes="xs:boolean l"/></xs:simpleType>
            <xs:element name="e" type="u"/>
            """;

        await Check(Builder(body), $"<e>2000 {Year}</e>", true, cancellationToken);
    }

    [Test]
    [Arguments("required", "Z", true)]
    [Arguments("required", "", false)]
    [Arguments("prohibited", "Z", false)]
    public async Task ExplicitTimezone_IsChecked(
        string mode,
        string zone,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = Restricted("xs:date", $"""<xs:explicitTimezone value="{mode}"/>""");

        await Check(Builder(body), $"<e>{Year}-01-01{zone}</e>", valid, cancellationToken);
    }

    [Test]
    public async Task ExplicitTimezone_OfDateTimeStamp_CannotBeRelaxed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = Restricted("xs:dateTimeStamp", """<xs:explicitTimezone value="optional"/>""");

        await Assert
            .That(async () => await Builder(body).WithUnboundedTemporal(true).BuildAsync(cancellationToken))
            .Throws<SchemaCompilationException>();
    }

    [Test]
    [Arguments("xs:duration", "P" + Year + "Y", "P" + Year + "Y0M")]
    [Arguments("xs:dateTime", Year + "-01-01T00:00:00Z", Year + "-01-01T01:00:00+01:00")]
    [Arguments("xs:dateTime", "2000-01-01T00:00:00Z", "2000-01-01T01:00:00+01:00")]
    public async Task IdentityConstraint_ComparesValues(
        string type,
        string first,
        string second,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = $"""
            <xs:element name="r">
              <xs:complexType><xs:sequence><xs:element name="i" type="{type}" maxOccurs="unbounded"/></xs:sequence></xs:complexType>
              <xs:unique name="k"><xs:selector xpath="i"/><xs:field xpath="."/></xs:unique>
            </xs:element>
            """;

        await Check(Builder(body), $"<r><i>{first}</i><i>{second}</i></r>", false, cancellationToken);
    }

    [Test]
    public async Task XsiType_DerivedDurationIsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Check(
            Builder(Typed("xs:duration")),
            $"""<e xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xs="http://www.w3.org/2001/XMLSchema" xsi:type="xs:yearMonthDuration">P{Year}M</e>""",
            true,
            cancellationToken
        );
    }

    [Test]
    public async Task ElementOfADerivedType_Substitutes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = """
            <xs:element name="h" type="xs:duration"/>
            <xs:element name="m" type="xs:yearMonthDuration" substitutionGroup="h"/>
            <xs:element name="e"><xs:complexType><xs:sequence><xs:element ref="h"/></xs:sequence></xs:complexType></xs:element>
            """;

        await Check(Builder(body), $"<e><m>P{Year}M</m></e>", true, cancellationToken);
    }

    [Test]
    [Arguments(
        """<xs:element name="e"><xs:complexType><xs:attribute name="d" type="xs:date"/><xs:assert test="@d gt xs:date('YEAR-01-01')"/></xs:complexType></xs:element>""",
        """<e d="YEAR-01-02"/>""",
        true
    )]
    [Arguments(
        """<xs:element name="e"><xs:complexType><xs:attribute name="d" type="xs:date"/><xs:assert test="@d gt xs:date('YEAR-01-01')"/></xs:complexType></xs:element>""",
        """<e d="2000-01-02"/>""",
        false
    )]
    [Arguments(
        """<xs:element name="e"><xs:simpleType><xs:restriction base="xs:duration"><xs:assertion test="$value eq xs:duration('PYEARY')"/></xs:restriction></xs:simpleType></xs:element>""",
        """<e>PYEARY</e>""",
        true
    )]
    [Arguments(
        """<xs:element name="e" type="xs:anyType"><xs:alternative test="xs:date(@d) gt xs:date('YEAR-01-01')" type="xs:error"/></xs:element>""",
        """<e d="YEAR-01-02"/>""",
        false
    )]
    public async Task Flag_ReachesTheXPathExpressions(
        string body,
        string instance,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instance);
        body = body.Replace("YEAR", Year, StringComparison.Ordinal);
        instance = instance.Replace("YEAR", Year, StringComparison.Ordinal);

        await Check(Builder(body), instance, valid, cancellationToken);
    }
}
