namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compatibility;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Schema;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Compilation;

public class SystemXmlSchemaCompatibilityTests
{
    private const string FinalExtension = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t" final="extension"><xs:restriction base="xs:string"/></xs:simpleType>
        </xs:schema>
        """;

    private const string LengthWithMinLengthSameStep = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="b"><xs:restriction base="xs:string"><xs:minLength value="3"/></xs:restriction></xs:simpleType>
          <xs:simpleType name="t"><xs:restriction base="b"><xs:length value="3"/><xs:minLength value="3"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    private const string LengthWithMaxLengthSameStep = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t"><xs:restriction base="xs:string"><xs:length value="3"/><xs:maxLength value="3"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    private const string LengthAcrossSteps = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="b"><xs:restriction base="xs:string"><xs:minLength value="3"/></xs:restriction></xs:simpleType>
          <xs:simpleType name="t"><xs:restriction base="b"><xs:length value="3"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    private static bool Builds(string schema, XsdVersion version, XsdSystemXmlSchemaDeviations deviations)
    {
        try
        {
            _ = SchemaValidator
                .ForXsd()
                .WithVersion(version)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(schema.AsMemory())
                .Build();
            return true;
        }
        catch (SchemaCompilationException)
        {
            return false;
        }
    }

    private static bool BaselineAccepts(string schema)
    {
        var set = new XmlSchemaSet();
        var errors = new List<string>();
        set.ValidationEventHandler += (_, e) => errors.Add(e.Message);
        using var reader = new StringReader(schema);
        using var xml = XmlReader.Create(reader);
        set.Add(null, xml);
        set.Compile();
        return errors.Count == 0;
    }

    [Test]
    public async Task Builder_Default_HasNoDeviations()
    {
        var builder = SchemaValidator.ForXsd();

        await Assert.That(builder.SystemXmlSchemaDeviations).IsEqualTo(XsdSystemXmlSchemaDeviations.None);
    }

    [Test]
    public async Task Builder_WithSystemXmlSchemaCompatibility_StoresTheSwitchesAndReturnsTheBuilder()
    {
        var builder = SchemaValidator.ForXsd();

        var chained = builder.WithSystemXmlSchemaCompatibility(
            XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal
        );

        await Assert.That(chained).IsSameReferenceAs(builder);
        await Assert
            .That(builder.SystemXmlSchemaDeviations)
            .IsEqualTo(XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal);
    }

    [Test]
    public async Task Builder_WithSystemXmlSchemaCompatibility_UndefinedBit_Throws()
    {
        var builder = SchemaValidator.ForXsd();

        await Assert
            .That(() => builder.WithSystemXmlSchemaCompatibility((XsdSystemXmlSchemaDeviations)(1 << 30)))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task All_CoversEveryNamedSwitch()
    {
        var union = Enum.GetValues<XsdSystemXmlSchemaDeviations>()
            .Aggregate(XsdSystemXmlSchemaDeviations.None, (a, b) => a | b);

        await Assert.That(union).IsEqualTo(XsdSystemXmlSchemaDeviations.All);
    }

    [Test]
    public async Task FinalExtensionOnSimpleType_StrictMode_IsASchemaError() =>
        await Assert.That(Builds(FinalExtension, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsFalse();

    [Test]
    public async Task FinalExtensionOnSimpleType_WithSwitch_IsAccepted() =>
        await Assert
            .That(Builds(FinalExtension, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal))
            .IsTrue();

    [Test]
    public async Task FinalExtensionOnSimpleType_OtherSwitch_StaysAnError() =>
        await Assert
            .That(Builds(FinalExtension, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectLengthWithMinOrMaxLength))
            .IsFalse();

    [Test]
    public async Task FinalExtensionOnSimpleType_Baseline_Accepts() =>
        await Assert.That(BaselineAccepts(FinalExtension)).IsTrue();

    [Test]
    [Arguments(LengthWithMinLengthSameStep)]
    [Arguments(LengthWithMaxLengthSameStep)]
    public async Task LengthWithMinOrMaxLength_WithSwitch_IsASchemaErrorLikeTheBaseline(string schema)
    {
        await Assert.That(BaselineAccepts(schema)).IsFalse();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectLengthWithMinOrMaxLength))
            .IsFalse();
        await Assert
            .That(Builds(schema, XsdVersion.V11, XsdSystemXmlSchemaDeviations.RejectLengthWithMinOrMaxLength))
            .IsFalse();
    }

    [Test]
    public async Task LengthWithMinLength_SameValueAsBase_WithoutSwitch_FollowsTheSpecification()
    {
        await Assert
            .That(Builds(LengthWithMinLengthSameStep, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None))
            .IsTrue();
        await Assert
            .That(Builds(LengthWithMaxLengthSameStep, XsdVersion.V11, XsdSystemXmlSchemaDeviations.None))
            .IsTrue();
    }

    [Test]
    public async Task LengthAcrossSteps_WithSwitch_StaysAccepted()
    {
        await Assert.That(BaselineAccepts(LengthAcrossSteps)).IsTrue();
        await Assert.That(Builds(LengthAcrossSteps, XsdVersion.V10, XsdSystemXmlSchemaDeviations.All)).IsTrue();
    }

    private const string ComplexContentLength = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:complexType name="b"><xs:simpleContent><xs:extension base="xs:string"/></xs:simpleContent></xs:complexType>
          <xs:complexType name="t"><xs:simpleContent><xs:restriction base="b"><xs:length value="3"/><xs:maxLength value="3"/></xs:restriction></xs:simpleContent></xs:complexType>
        </xs:schema>
        """;

    [Test]
    public async Task ComplexTypeSimpleContent_LengthWithMaxLength_WithSwitch_IsASchemaError()
    {
        await Assert.That(Builds(ComplexContentLength, XsdVersion.V11, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(
                Builds(
                    ComplexContentLength,
                    XsdVersion.V11,
                    XsdSystemXmlSchemaDeviations.RejectLengthWithMinOrMaxLength
                )
            )
            .IsFalse();
    }

    [Test]
    public async Task BuildAsync_WithSwitch_AppliesIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = SchemaValidator
            .ForXsd()
            .WithVersion(XsdVersion.V10)
            .WithSystemXmlSchemaCompatibility(XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal)
            .AddSchema(FinalExtension.AsMemory());

        var validator = await builder.BuildAsync(cancellationToken);

        await Assert.That(validator.Version).IsEqualTo(XsdVersion.V10);
    }

    [Test]
    public async Task SchemaCompiler_CharacterBytesAndInputEntryPoints_CarryTheSwitches(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var compiler = new SchemaCompiler(
            XsdVersion.V10,
            DenyAllResourceResolver.Instance,
            ValidationLimits.Default,
            XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal
        );
        var strict = new SchemaCompiler(XsdVersion.V10, DenyAllResourceResolver.Instance, ValidationLimits.Default);

        await Assert.That(compiler.Compile(FinalExtension.AsSpan(), null, cancellationToken).IsValid).IsTrue();
        await Assert
            .That(compiler.Compile(Encoding.UTF8.GetBytes(FinalExtension).AsSpan(), null, cancellationToken).IsValid)
            .IsTrue();
        await Assert
            .That(compiler.Compile([SchemaInput.FromChars(FinalExtension.AsMemory(), null)], cancellationToken).IsValid)
            .IsTrue();
        await Assert.That(strict.Compile(FinalExtension.AsSpan(), null, cancellationToken).IsValid).IsFalse();
        await Assert.That(compiler.Steps).IsNotEmpty();
    }
}
