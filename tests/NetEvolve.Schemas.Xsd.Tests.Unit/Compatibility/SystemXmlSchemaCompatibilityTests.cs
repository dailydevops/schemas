namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compatibility;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Schema;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Compilation;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;

public class SystemXmlSchemaCompatibilityTests
{
    private const string FinalExtension = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t" final="extension"><xs:restriction base="xs:string"/></xs:simpleType>
        </xs:schema>
        """;

    private const string LengthWithMinLength = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t">
            <xs:restriction base="xs:IDREFS"><xs:length value="5"/><xs:minLength value="1"/></xs:restriction>
          </xs:simpleType>
        </xs:schema>
        """;

    private const string ListDefaultInEnumeration = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="l"><xs:list itemType="xs:string"/></xs:simpleType>
          <xs:simpleType name="t">
            <xs:restriction base="l"><xs:enumeration value="a b"/><xs:enumeration value="c"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="e" type="t" default="a b"/>
        </xs:schema>
        """;

    private const string SingleItemListDefaultInEnumeration = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="l"><xs:list itemType="xs:string"/></xs:simpleType>
          <xs:simpleType name="t">
            <xs:restriction base="l"><xs:enumeration value="a b"/><xs:enumeration value="c"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="e" type="t" default="c"/>
        </xs:schema>
        """;

    private const string UnionListDefaultInEnumeration = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="u"><xs:union memberTypes="xs:int xs:string"/></xs:simpleType>
          <xs:simpleType name="l"><xs:list itemType="u"/></xs:simpleType>
          <xs:simpleType name="t">
            <xs:restriction base="l"><xs:enumeration value="1"/><xs:enumeration value="2"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="e" type="t" default="1"/>
        </xs:schema>
        """;

    private static string NotationEnumeration(string value) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns="urn:t" xmlns:t="urn:t" targetNamespace="urn:t">
          <xs:notation name="n" public="p"/>
          <xs:simpleType name="s">
            <xs:restriction base="xs:NOTATION"><xs:enumeration value="{value}"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="e" type="s"/>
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
    public async Task FinalExtensionOnSimpleType_StrictMode_IsASchemaError() =>
        await Assert.That(Builds(FinalExtension, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsFalse();

    [Test]
    public async Task FinalExtensionOnSimpleType_WithSwitch_IsAccepted() =>
        await Assert
            .That(Builds(FinalExtension, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal))
            .IsTrue();

    [Test]
    public async Task FinalExtensionOnSimpleType_Baseline_Accepts() =>
        await Assert.That(BaselineAccepts(FinalExtension)).IsTrue();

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

    [Test]
    public async Task LengthWithMinLengthInOneStep_StrictMode_IsAccepted() =>
        await Assert.That(Builds(LengthWithMinLength, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();

    [Test]
    public async Task LengthWithMinLengthInOneStep_WithSwitch_IsASchemaError() =>
        await Assert
            .That(
                Builds(LengthWithMinLength, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectLengthWithMinOrMaxLength)
            )
            .IsFalse();

    [Test]
    public async Task LengthWithMinLengthInOneStep_Baseline_Rejects() =>
        await Assert.That(BaselineAccepts(LengthWithMinLength)).IsFalse();

    [Test]
    public async Task ListDefaultInEnumeration_StrictMode_IsAccepted() =>
        await Assert.That(Builds(ListDefaultInEnumeration, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();

    [Test]
    public async Task ListDefaultInEnumeration_WithSwitch_IsASchemaError() =>
        await Assert
            .That(
                Builds(
                    ListDefaultInEnumeration,
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.RejectListValueConstraintInEnumeration
                )
            )
            .IsFalse();

    [Test]
    public async Task ListDefaultInEnumeration_WithSwitchAndOneItem_IsAccepted() =>
        await Assert
            .That(
                Builds(
                    SingleItemListDefaultInEnumeration,
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.RejectListValueConstraintInEnumeration
                )
            )
            .IsTrue();

    [Test]
    public async Task ListDefaultInEnumeration_Baseline_Rejects() =>
        await Assert.That(BaselineAccepts(ListDefaultInEnumeration)).IsFalse();

    [Test]
    public async Task ListDefaultInEnumerationWithOneItem_Baseline_Accepts() =>
        await Assert.That(BaselineAccepts(SingleItemListDefaultInEnumeration)).IsTrue();

    [Test]
    public async Task UnionListDefaultInEnumeration_WithSwitchAndOneItem_IsASchemaError() =>
        await Assert
            .That(
                Builds(
                    UnionListDefaultInEnumeration,
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.RejectListValueConstraintInEnumeration
                )
            )
            .IsFalse();

    [Test]
    public async Task UnionListDefaultInEnumeration_StrictMode_IsAccepted() =>
        await Assert
            .That(Builds(UnionListDefaultInEnumeration, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None))
            .IsTrue();

    [Test]
    public async Task UnionListDefaultInEnumeration_Baseline_Rejects() =>
        await Assert.That(BaselineAccepts(UnionListDefaultInEnumeration)).IsFalse();

    private static string ListRestriction(string baseType, string facets) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t"><xs:restriction base="{baseType}">{facets}</xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    [Test]
    [Arguments("xs:NMTOKENS", "<xs:minLength value=\"0\"/>")]
    [Arguments("xs:NMTOKENS", "<xs:maxLength value=\"0\"/>")]
    [Arguments("xs:NMTOKENS", "<xs:minLength value=\"0\"/><xs:maxLength value=\"2\"/>")]
    [Arguments("xs:IDREFS", "<xs:minLength value=\"0\"/>")]
    [Arguments("xs:ENTITIES", "<xs:maxLength value=\"0\"/>")]
    public async Task ListLengthBelowBuiltInMinimum_StrictRejects_SwitchAndBaselineAccept(
        string baseType,
        string facets
    )
    {
        var schema = ListRestriction(baseType, facets);
        const XsdSystemXmlSchemaDeviations Switch = XsdSystemXmlSchemaDeviations.AcceptListLengthBelowBuiltInMinimum;

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AllowExtensionInSimpleTypeFinal))
            .IsFalse();
        await Assert.That(Builds(schema, XsdVersion.V10, Switch)).IsTrue();
        await Assert.That(BaselineAccepts(schema)).IsTrue();
    }

    [Test]
    [Arguments("xs:NMTOKENS", "<xs:minLength value=\"3\"/><xs:maxLength value=\"2\"/>")]
    [Arguments("xs:NMTOKENS", "<xs:minLength value=\"-1\"/>")]
    public async Task ListLengthBelowBuiltInMinimum_SwitchStillRejects_WhatBaselineRejects(
        string baseType,
        string facets
    )
    {
        var schema = ListRestriction(baseType, facets);

        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AcceptListLengthBelowBuiltInMinimum))
            .IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    public async Task ListLengthBelowStatedMinimum_SwitchStillRejects_AsBaselineDoes()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:simpleType name="a"><xs:restriction base="xs:NMTOKENS"><xs:minLength value="2"/></xs:restriction></xs:simpleType>
              <xs:simpleType name="t"><xs:restriction base="a"><xs:minLength value="1"/></xs:restriction></xs:simpleType>
            </xs:schema>
            """;

        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AcceptListLengthBelowBuiltInMinimum))
            .IsFalse();
        await Assert.That(BaselineAccepts(Schema)).IsFalse();
    }

    private static string XsiLocalAttribute(string attribute) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/2001/XMLSchema-instance">
          <xs:complexType name="t">{attribute}</xs:complexType>
        </xs:schema>
        """;

    [Test]
    public async Task LocalAttributeInXsiSchema_DefaultAccepts_SwitchAndBaselineReject()
    {
        var schema = XsiLocalAttribute("<xs:attribute name=\"a\" type=\"xs:string\"/>");
        const XsdSystemXmlSchemaDeviations Switch =
            XsdSystemXmlSchemaDeviations.RejectLocalAttributeInXsiNamespaceSchema;

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AcceptListLengthBelowBuiltInMinimum))
            .IsTrue();
        await Assert.That(Builds(schema, XsdVersion.V10, Switch)).IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    public async Task UnprefixedNotationEnumeration_DefaultAccepts_SwitchAndBaselineReject()
    {
        var schema = NotationEnumeration("n");
        const XsdSystemXmlSchemaDeviations Switch = XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration;

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectLocalAttributeInXsiNamespaceSchema))
            .IsTrue();
        await Assert.That(Builds(schema, XsdVersion.V10, Switch)).IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    public async Task ReferenceToNamespaceNotImported_DefaultRejects_SwitchAndBaselineAccept()
    {
        const string Main = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:a="urn:a" xmlns:b="urn:b" targetNamespace="urn:t">
              <xs:import namespace="urn:a" schemaLocation="a.xsd"/>
              <xs:element name="e" type="b:b"/>
            </xs:schema>
            """;
        const string A = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:a">
              <xs:import namespace="urn:b" schemaLocation="b.xsd"/>
            </xs:schema>
            """;
        const string B = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:b">
              <xs:simpleType name="b"><xs:restriction base="xs:string"/></xs:simpleType>
            </xs:schema>
            """;

        static bool BuildsMain(XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .WithResolver(new MapResolver().Add("file:///a.xsd", A).Add("file:///b.xsd", B))
                    .AddSchema(Main.AsMemory(), "file:///main.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet { XmlResolver = null };
        var errors = new List<string>();
        // The baseline reports the unimported namespace as a warning, which does not make the schema invalid.
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        foreach (var text in new[] { Main, A, B })
        {
            using var reader = XmlReader.Create(new StringReader(text));
            _ = baseline.Add(null, reader);
        }

        baseline.Compile();

        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration)).IsFalse();
        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.AcceptReferenceToNamespaceNotImported)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    public async Task PrefixedNotationEnumeration_Switch_StillAccepts()
    {
        var schema = NotationEnumeration("t:n");

        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration))
            .IsTrue();
        await Assert.That(BaselineAccepts(schema)).IsTrue();
    }

    [Test]
    public async Task LocalAttributeInOtherSchema_Switch_StillAccepts()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t">
              <xs:complexType name="t"><xs:attribute name="a" type="xs:string"/></xs:complexType>
            </xs:schema>
            """;

        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectLocalAttributeInXsiNamespaceSchema))
            .IsTrue();
        await Assert.That(BaselineAccepts(Schema)).IsTrue();
    }

    private static string AbsentTypeBelowSimpleContent(string derivation) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="inner"><xs:list itemType="absent"/></xs:simpleType>
          <xs:complexType name="b"><xs:simpleContent><xs:extension base="inner"/></xs:simpleContent></xs:complexType>
          <xs:complexType name="c"><xs:simpleContent>{derivation}</xs:simpleContent></xs:complexType>
        </xs:schema>
        """;

    [Test]
    [Arguments("<xs:extension base=\"inner\"/>")]
    [Arguments("<xs:extension base=\"b\"/>")]
    [Arguments("<xs:restriction base=\"b\"/>")]
    [Arguments("<xs:restriction base=\"b\"><xs:maxLength value=\"3\"/></xs:restriction>")]
    public async Task AbsentTypeBelowSimpleContent_Switch_RejectsAsTheBaselineDoes(string derivation)
    {
        var schema = AbsentTypeBelowSimpleContent(derivation);

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectAbsentTypeBelowSimpleContent))
            .IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    public async Task AbsentTypeBelowSimpleContent_OtherSwitches_DoNotReject()
    {
        var schema = AbsentTypeBelowSimpleContent("<xs:extension base=\"inner\"/>");

        await Assert
            .That(
                Builds(
                    schema,
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.AcceptReferenceToNamespaceNotImported
                        | XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task AbsentTypeBelowSimpleContent_Switch_KeepsADeclaredComplexBase()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:complexType name="b"><xs:simpleContent><xs:extension base="xs:int"/></xs:simpleContent></xs:complexType>
              <xs:complexType name="c"><xs:simpleContent><xs:restriction base="b"><xs:maxInclusive value="5"/></xs:restriction></xs:simpleContent></xs:complexType>
            </xs:schema>
            """;

        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectAbsentTypeBelowSimpleContent))
            .IsTrue();
    }

    [Test]
    public async Task AbsentTypeBelowSimpleContent_Switch_KeepsADeclaredType()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:simpleType name="inner"><xs:list itemType="xs:int"/></xs:simpleType>
              <xs:complexType name="c"><xs:simpleContent><xs:extension base="inner"/></xs:simpleContent></xs:complexType>
            </xs:schema>
            """;

        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectAbsentTypeBelowSimpleContent))
            .IsTrue();
        await Assert.That(BaselineAccepts(Schema)).IsTrue();
    }

    [Test]
    [Arguments("<xs:extension base=\"xs:string\"/>")]
    [Arguments("<xs:extension base=\"b\"/>")]
    [Arguments("<xs:restriction base=\"b\"/>")]
    [Arguments("<xs:restriction base=\"b\"><xs:maxLength value=\"3\"/></xs:restriction>")]
    [Arguments(
        "<xs:restriction base=\"b\"><xs:simpleType><xs:restriction base=\"xs:string\"/></xs:simpleType></xs:restriction>"
    )]
    public async Task AbsentTypeBelowSimpleContent_Switch_KeepsDerivationsOfDeclaredTypes(string derivation)
    {
        var schema = $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:complexType name="b"><xs:simpleContent><xs:extension base="xs:string"/></xs:simpleContent></xs:complexType>
              <xs:complexType name="c"><xs:simpleContent>{derivation}</xs:simpleContent></xs:complexType>
            </xs:schema>
            """;

        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectAbsentTypeBelowSimpleContent))
            .IsTrue();
    }

    private static string Restriction(string baseType, string facet, string value) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t"><xs:restriction base="{baseType}"><xs:{facet} value="{value}"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    [Test]
    [Arguments("xs:gMonth", "enumeration", "--10--")]
    [Arguments("xs:gMonth", "maxInclusive", "--03--")]
    [Arguments("xs:gMonth", "minExclusive", "--01--")]
    [Arguments("xs:anyURI", "enumeration", ":a")]
    [Arguments("xs:anyURI", "enumeration", "%")]
#if !NET11_0_OR_GREATER // the net11.0 baseline rejects non-zero padding bits, so the row is no baseline difference there
    [Arguments("xs:base64Binary", "enumeration", "M0SyLMT=")]
#endif
    [Arguments("xs:positiveInteger", "maxExclusive", "1")]
    public async Task FacetValueOutsideBaseValueSpace_StrictRejects_SwitchAndBaselineAccept(
        string baseType,
        string facet,
        string value
    )
    {
        var schema = Restriction(baseType, facet, value);
        const XsdSystemXmlSchemaDeviations Switch = XsdSystemXmlSchemaDeviations.AcceptFacetValueOutsideBaseValueSpace;

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Builds(schema, XsdVersion.V10, Switch)).IsTrue();
        await Assert.That(BaselineAccepts(schema)).IsTrue();
    }

    [Test]
    [Arguments("xs:int", "enumeration", "abc")]
    [Arguments("xs:int", "maxInclusive", "99999999999")]
    [Arguments("xs:gMonth", "enumeration", "abc")]
    [Arguments("xs:gMonth", "enumeration", "--13--")]
    [Arguments("xs:gMonth", "enumeration", "--00--")]
    [Arguments("xs:gMonth", "enumeration", "--1a--")]
    [Arguments("xs:gMonth", "enumeration", "--a1--")]
    [Arguments("xs:gMonth", "enumeration", "--10-x")]
    [Arguments("xs:gMonth", "enumeration", "x-10--")]
    [Arguments("xs:base64Binary", "enumeration", "abc")]
    [Arguments("xs:base64Binary", "enumeration", "ab=c")]
    [Arguments("xs:base64Binary", "enumeration", "abcde")]
    [Arguments("xs:base64Binary", "enumeration", "a===")]
    [Arguments("xs:base64Binary", "enumeration", "a$bc")]
    [Arguments("xs:base64Binary", "enumeration", "ab c")]
    [Arguments("xs:positiveInteger", "maxExclusive", "0")]
    [Arguments("xs:positiveInteger", "minInclusive", "0")]
    public async Task FacetValueOutsideBaseValueSpace_SwitchStillRejects_WhatBaselineRejects(
        string baseType,
        string facet,
        string value
    )
    {
        var schema = Restriction(baseType, facet, value);

        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.AcceptFacetValueOutsideBaseValueSpace))
            .IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    [Arguments("<xs:include schemaLocation=\"missing.xsd\"/>")]
    [Arguments("<xs:redefine schemaLocation=\"missing.xsd\"/>")]
    public async Task UnreadableIncludeOrRedefine_DefaultRejects_SwitchAndBaselineAccept(string directive)
    {
        var main = $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              {directive}
              <xs:element name="e" type="xs:string"/>
            </xs:schema>
            """;

        static bool BuildsMain(string main, XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .WithResolver(new MapResolver())
                    .AddSchema(main.AsMemory(), "file:///main.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet { XmlResolver = null };
        var errors = new List<string>();
        // The baseline reports the unreadable location as a warning, which does not make the schema invalid.
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var reader = XmlReader.Create(new StringReader(main));
        _ = baseline.Add(null, reader);
        baseline.Compile();

        await Assert.That(BuildsMain(main, XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert
            .That(BuildsMain(main, XsdSystemXmlSchemaDeviations.AcceptReferenceToNamespaceNotImported))
            .IsFalse();
        await Assert.That(BuildsMain(main, XsdSystemXmlSchemaDeviations.AcceptUnreadableSchemaLocation)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    private static string PatternSchema(string pattern) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="t"><xs:restriction base="xs:string"><xs:pattern value="{pattern}"/></xs:restriction></xs:simpleType>
        </xs:schema>
        """;

    [Test]
    [Arguments(@"\p{IsGothic}?")]
    [Arguments(@"[\P{IsTags}]")]
    [Arguments(@"a\p{IsMusicalSymbols}")]
    public async Task BlockEscapeOutsideBmp_DefaultAccepts_SwitchAndBaselineReject(string pattern)
    {
        var schema = PatternSchema(pattern);
        const XsdSystemXmlSchemaDeviations Switch =
            XsdSystemXmlSchemaDeviations.RejectBlockEscapeOutsideBasicMultilingualPlane;

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectUnprefixedNotationEnumeration))
            .IsTrue();
        await Assert.That(Builds(schema, XsdVersion.V10, Switch)).IsFalse();
        await Assert.That(BaselineAccepts(schema)).IsFalse();
    }

    [Test]
    [Arguments(@"\p{IsBasicLatin}")]
    [Arguments(@"\p{L}")]
    public async Task BlockEscapeInBmp_Switch_StillAccepts(string pattern)
    {
        var schema = PatternSchema(pattern);

        await Assert
            .That(
                Builds(
                    schema,
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.RejectBlockEscapeOutsideBasicMultilingualPlane
                )
            )
            .IsTrue();
        await Assert.That(BaselineAccepts(schema)).IsTrue();
    }

    private sealed class MalformedResolver : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            new MemoryStream(
                Encoding.UTF8.GetBytes("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element")
            );
    }

    [Test]
    [Arguments("<xs:import namespace=\"urn:a\" schemaLocation=\"bad.xsd\"/>")]
    public async Task MalformedImportedDocument_DefaultRejects_SwitchAndBaselineAccept(string directive)
    {
        var main = $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t">
              {directive}
              <xs:element name="e" type="xs:string"/>
            </xs:schema>
            """;
        const string Bad = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element";

        bool BuildsMain(XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .WithResolver(new MapResolver().Add("file:///bad.xsd", Bad))
                    .AddSchema(main.AsMemory(), "file:///main.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet { XmlResolver = new MalformedResolver() };
        var errors = new List<string>();
        // The baseline reports the malformed document as a warning, which does not make the schema invalid.
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var reader = XmlReader.Create(new StringReader(main), null, "file:///main.xsd");
        _ = baseline.Add(null, reader);
        baseline.Compile();

        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.AcceptUnreadableSchemaLocation)).IsFalse();
        await Assert.That(BuildsMain(XsdSystemXmlSchemaDeviations.AcceptMalformedImportedSchemaDocument)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    public async Task Xml11Declaration_DefaultAccepts_SwitchAndBaselineReject()
    {
        const string Schema = """
            <?xml version="1.1"?>
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="e" type="xs:string"/>
            </xs:schema>
            """;

        await Assert.That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectXml11SchemaDocument))
            .IsFalse();
        await Assert.That(BaselineRejectsXml11(Schema)).IsTrue();
    }

    private static bool BaselineRejectsXml11(string schema)
    {
        try
        {
            return !BaselineAccepts(schema);
        }
        catch (XmlException)
        {
            return true;
        }
        catch (XmlSchemaException)
        {
            return true;
        }
    }

    [Test]
    public async Task ProhibitedReferenceToAbsentElement_DefaultRejects_SwitchAndBaselineAccept()
    {
        const string Main = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns:x="urn:t" xmlns:imp="urn:i">
              <xs:import namespace="urn:i" schemaLocation="bad.xsd"/>
              <xs:complexType name="B">
                <xs:sequence><xs:any namespace="##other" minOccurs="0" maxOccurs="1"/></xs:sequence>
              </xs:complexType>
              <xs:complexType name="R">
                <xs:complexContent>
                  <xs:restriction base="x:B">
                    <xs:sequence><xs:element ref="imp:e" minOccurs="0" maxOccurs="0"/></xs:sequence>
                  </xs:restriction>
                </xs:complexContent>
              </xs:complexType>
            </xs:schema>
            """;
        const string Bad = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element";
        var both =
            XsdSystemXmlSchemaDeviations.AcceptMalformedImportedSchemaDocument
            | XsdSystemXmlSchemaDeviations.AcceptProhibitedReferenceToAbsentElement;

        bool Builds(XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .WithResolver(new MapResolver().Add("file:///bad.xsd", Bad))
                    .AddSchema(Main.AsMemory(), "file:///main.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet { XmlResolver = new MalformedResolver() };
        var errors = new List<string>();
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var reader = XmlReader.Create(new StringReader(Main), null, "file:///main.xsd");
        _ = baseline.Add(null, reader);
        baseline.Compile();

        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.AcceptMalformedImportedSchemaDocument)).IsFalse();
        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.AcceptProhibitedReferenceToAbsentElement)).IsFalse();
        await Assert.That(Builds(both)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    private sealed class MapXmlResolver(Dictionary<string, string> documents) : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            documents.TryGetValue(absoluteUri.AbsoluteUri, out var text)
                ? new MemoryStream(Encoding.UTF8.GetBytes(text))
                : null;
    }

    [Test]
    public async Task CircularRedefinition_DefaultRejects_SwitchAndBaselineAccept()
    {
        const string A = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns:x="urn:t">
              <xs:redefine schemaLocation="b.xsd">
                <xs:complexType name="c">
                  <xs:complexContent>
                    <xs:extension base="x:c"><xs:sequence><xs:element name="a1"/></xs:sequence></xs:extension>
                  </xs:complexContent>
                </xs:complexType>
              </xs:redefine>
              <xs:element name="root" type="x:c"/>
            </xs:schema>
            """;
        const string B = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:t" xmlns:x="urn:t">
              <xs:redefine schemaLocation="a.xsd">
                <xs:complexType name="c">
                  <xs:complexContent>
                    <xs:extension base="x:c"><xs:sequence><xs:element name="b1"/></xs:sequence></xs:extension>
                  </xs:complexContent>
                </xs:complexType>
              </xs:redefine>
              <xs:complexType name="c"><xs:sequence><xs:element name="e1"/></xs:sequence></xs:complexType>
            </xs:schema>
            """;

        bool Builds(XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .WithResolver(new MapResolver().Add("file:///b.xsd", B))
                    .AddSchema(A.AsMemory(), "file:///a.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet
        {
            XmlResolver = new MapXmlResolver(
                new Dictionary<string, string> { ["file:///a.xsd"] = A, ["file:///b.xsd"] = B }
            ),
        };
        var errors = new List<string>();
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var reader = XmlReader.Create(new StringReader(A), null, "file:///a.xsd");
        _ = baseline.Add(null, reader);
        baseline.Compile();

        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.AcceptCircularRedefinition)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    public async Task CircularUnionMembers_DefaultAccepts_SwitchAndBaselineReject()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:simpleType name="a"><xs:union memberTypes="b xs:int"/></xs:simpleType>
              <xs:simpleType name="b"><xs:union memberTypes="a xs:string"/></xs:simpleType>
              <xs:element name="e" type="a"/>
            </xs:schema>
            """;

        await Assert.That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.RejectCircularUnionMembers))
            .IsFalse();
        await Assert.That(BaselineRejectsXml11(Schema)).IsTrue();
    }

    [Test]
    public async Task SubstitutionGroupAmbiguity_DefaultRejects_SwitchAndBaselineAccept()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="b" type="xs:decimal"/>
              <xs:element name="a" type="xs:short" substitutionGroup="b"/>
              <xs:complexType name="t">
                <xs:choice>
                  <xs:element ref="a"/>
                  <xs:element ref="b"/>
                </xs:choice>
              </xs:complexType>
              <xs:element name="doc" type="t"/>
            </xs:schema>
            """;

        bool Builds(XsdSystemXmlSchemaDeviations deviations)
        {
            try
            {
                _ = SchemaValidator
                    .ForXsd()
                    .WithVersion(XsdVersion.V10)
                    .WithSystemXmlSchemaCompatibility(deviations)
                    .AddSchema(Schema.AsMemory(), "file:///main.xsd")
                    .Build();
                return true;
            }
            catch (SchemaCompilationException)
            {
                return false;
            }
        }

        var baseline = new XmlSchemaSet();
        var errors = new List<string>();
        baseline.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var reader = XmlReader.Create(new StringReader(Schema), null, "file:///main.xsd");
        _ = baseline.Add(null, reader);
        baseline.Compile();

        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Builds(XsdSystemXmlSchemaDeviations.AcceptSubstitutionGroupAmbiguity)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    public async Task QNameWithXmlnsPrefix_DefaultRejects_SwitchAndBaselineAccept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="e" type="xs:QName"/>
            </xs:schema>
            """;
        const string Instance = "<e>xmlns:xsi</e>";
        const string Unbound = "<e>p:abc</e>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations, string xml = Instance) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(Schema.AsMemory())
                .Build()
                .Validate(xml.AsSpan(), "urn:test:i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(Schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) => errors.Add(e.Message);
        using var xml = XmlReader.Create(new StringReader(Instance), settings);
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.RejectXml11SchemaDocument)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptQNameWithXmlnsPrefix)).IsTrue();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptQNameWithXmlnsPrefix, Unbound)).IsFalse();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    public async Task RootWithoutDeclaration_DefaultRejects_SwitchAndBaselineAccept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="e" type="xs:string"/>
            </xs:schema>
            """;
        const string Instance = "<other xmlns=\"urn:test:unknown\"/>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations, string document = Instance) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(Schema.AsMemory())
                .Build()
                .Validate(document.AsSpan(), "urn:test:i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(Schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var xml = XmlReader.Create(new StringReader(Instance), settings);
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptQNameWithXmlnsPrefix)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptRootWithoutDeclaration)).IsTrue();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptRootWithoutDeclaration, "<other/>")).IsFalse();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    private sealed class StringResolver(string content) : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            new MemoryStream(Encoding.UTF8.GetBytes(content));
    }

    [Test]
    [Arguments("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element")]
    public async Task MalformedSchemaLocationHint_DefaultRejects_SwitchAndBaselineAccept(
        string hinted,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="e" type="xs:string"/>
            </xs:schema>
            """;
        const string Instance =
            "<a:r xmlns:a=\"urn:a\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:schemaLocation=\"urn:a a.xsd\"/>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations, string document = Instance) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .WithSchemaLocationHints(true)
                .WithResolver(new MapResolver().Add("file:///a.xsd", hinted))
                .AddSchema(Schema.AsMemory())
                .Build()
                .Validate(document.AsSpan(), "file:///i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(Schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema,
            Schemas = set,
            XmlResolver = new StringResolver(hinted),
        };
        settings.ValidationFlags |= XmlSchemaValidationFlags.ProcessSchemaLocation;
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var xml = XmlReader.Create(new StringReader(Instance), settings, "file:///i.xml");
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptRootWithoutDeclaration)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptMalformedSchemaLocationHint)).IsTrue();
        await Assert
            .That(Valid(XsdSystemXmlSchemaDeviations.AcceptMalformedSchemaLocationHint, "<a:r xmlns:a=\"urn:a\"/>"))
            .IsFalse();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    [Arguments("^a$", "a", true, false)]
    [Arguments("^a", "a", true, false)]
    [Arguments("a$", "a", true, false)]
    [Arguments("a|^b$", "b", true, false)]
    [Arguments("a^", "a", false, false)]
    [Arguments("[^b]", "a", true, true)]
    [Arguments("[$^]", "^", true, true)]
    [Arguments("\\^a", "^a", true, true)]
    public async Task PatternAnchorOutsideClass_DefaultIsLiteral_SwitchAndBaselineAreAnchors(
        string pattern,
        string value,
        bool expected,
        bool defaultValid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema =
            "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"e\"><xs:simpleType>"
            + "<xs:restriction base=\"xs:string\"><xs:pattern value=\""
            + pattern
            + "\"/></xs:restriction></xs:simpleType></xs:element></xs:schema>";
        var instance = "<e>" + value + "</e>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(schema.AsMemory())
                .Build()
                .Validate(instance.AsSpan(), "file:///i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var xml = XmlReader.Create(new StringReader(instance), settings, "file:///i.xml");
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(errors.Count == 0).IsEqualTo(expected).Because(string.Join(" | ", errors));
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsEqualTo(defaultValid);
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.AcceptPatternAnchors)).IsEqualTo(expected);
    }

    [Test]
    public async Task UnprefixedQNameEnumeration_DefaultAccepts_SwitchAndBaselineReject(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns="urn:t" targetNamespace="urn:t" elementFormDefault="qualified">
              <xs:simpleType name="t">
                <xs:restriction base="xs:QName"><xs:enumeration value="a"/></xs:restriction>
              </xs:simpleType>
              <xs:element name="e" type="t"/>
            </xs:schema>
            """;
        const string Instance = "<e xmlns=\"urn:t\">a</e>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(Schema.AsMemory())
                .Build()
                .Validate(Instance.AsSpan(), "file:///i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(Schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var xml = XmlReader.Create(new StringReader(Instance), settings);
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.EnumerateUnprefixedQNameWithoutNamespace)).IsFalse();
        await Assert.That(errors).IsNotEmpty();
    }

    [Test]
    public async Task IdentityFieldAnyAttribute_DefaultCountsXsiAttributes_SwitchAndBaselineDoNot(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:element name="r">
                <xs:complexType>
                  <xs:sequence>
                    <xs:element name="t" nillable="true" minOccurs="0" maxOccurs="unbounded">
                      <xs:complexType>
                        <xs:simpleContent>
                          <xs:extension base="xs:string">
                            <xs:attribute name="row" type="xs:string"/>
                          </xs:extension>
                        </xs:simpleContent>
                      </xs:complexType>
                    </xs:element>
                  </xs:sequence>
                </xs:complexType>
                <xs:key name="k">
                  <xs:selector xpath="t"/>
                  <xs:field xpath="@*"/>
                </xs:key>
              </xs:element>
            </xs:schema>
            """;
        const string Instance =
            "<r xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><t row=\"1\" xsi:nil=\"true\"/></r>";

        bool Valid(XsdSystemXmlSchemaDeviations deviations) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(Schema.AsMemory())
                .Build()
                .Validate(Instance.AsSpan(), "file:///i.xml", cancellationToken)
                .IsValid;

        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(Schema)))
        {
            _ = set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                errors.Add(e.Message);
            }
        };
        using var xml = XmlReader.Create(new StringReader(Instance), settings, "file:///i.xml");
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.IgnoreXsiAttributesInIdentityFields)).IsTrue();
        await Assert.That(errors).IsEmpty().Because(string.Join(" | ", errors));
    }

    [Test]
    [Arguments("length", 3, "<e xmlns:p=\"urn:t\">p:abcd</e>")]
    [Arguments("minLength", 9, "<e xmlns:p=\"urn:t\">p:a</e>")]
    [Arguments("maxLength", 2, "<e xmlns:p=\"urn:t\">p:abcd</e>")]
    public async Task LengthFacetOnQName_DefaultAccepts_SwitchAndBaselineReject(
        string facet,
        int value,
        string instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:simpleType name="t"><xs:restriction base="xs:QName"><xs:{facet} value="{value}"/></xs:restriction></xs:simpleType>
              <xs:element name="e" type="t"/>
            </xs:schema>
            """;

        bool Valid(XsdSystemXmlSchemaDeviations deviations) =>
            SchemaValidator
                .ForXsd()
                .WithVersion(XsdVersion.V10)
                .WithSystemXmlSchemaCompatibility(deviations)
                .AddSchema(schema.AsMemory())
                .Build()
                .Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken)
                .IsValid;

        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert.That(Valid(XsdSystemXmlSchemaDeviations.EnforceLengthFacetsOnQName)).IsFalse();
        await Assert.That(BaselineInstanceErrors(schema, instance)).IsNotEmpty();
    }

    [Test]
    [Arguments("xs:string", "<e>a b</e>")]
    [Arguments("u", "<e>a</e>")]
    [Arguments("u", "<e>a b</e>")]
    public async Task ListValueInEnumeration_DefaultAccepts_SwitchAndBaselineReject(
        string itemType,
        string instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = ListValueEnumeration(itemType, "e");

        await Assert.That(IsValid(schema, instance, XsdSystemXmlSchemaDeviations.None, cancellationToken)).IsTrue();
        await Assert
            .That(
                IsValid(schema, instance, XsdSystemXmlSchemaDeviations.RejectListValueInEnumeration, cancellationToken)
            )
            .IsFalse();
        await Assert.That(BaselineInstanceErrors(schema, instance)).IsNotEmpty();
    }

    [Test]
    public async Task ListValueInEnumeration_Attribute_SwitchAndBaselineReject(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = ListValueEnumeration("xs:string", "attribute");
        const string Instance = "<e v=\"a b\"/>";

        await Assert.That(IsValid(schema, Instance, XsdSystemXmlSchemaDeviations.None, cancellationToken)).IsTrue();
        await Assert
            .That(
                IsValid(schema, Instance, XsdSystemXmlSchemaDeviations.RejectListValueInEnumeration, cancellationToken)
            )
            .IsFalse();
        await Assert.That(BaselineInstanceErrors(schema, Instance)).IsNotEmpty();
    }

    [Test]
    public async Task ListValueInEnumeration_OneItem_SwitchAndBaselineAccept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = ListValueEnumeration("xs:string", "e");
        const string Instance = "<e> c </e>";

        await Assert
            .That(
                IsValid(schema, Instance, XsdSystemXmlSchemaDeviations.RejectListValueInEnumeration, cancellationToken)
            )
            .IsTrue();
        await Assert.That(BaselineInstanceErrors(schema, Instance)).IsEmpty();
    }

    private static string ListValueEnumeration(string itemType, string kind)
    {
        var value = itemType == "u" ? "a" : "c";
        var declaration =
            kind == "attribute"
                ? "<xs:element name=\"e\"><xs:complexType><xs:attribute name=\"v\" type=\"t\"/></xs:complexType></xs:element>"
                : "<xs:element name=\"e\" type=\"t\"/>";
        return $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xs:simpleType name="u"><xs:union memberTypes="xs:int xs:string"/></xs:simpleType>
              <xs:simpleType name="l"><xs:list itemType="{itemType}"/></xs:simpleType>
              <xs:simpleType name="t">
                <xs:restriction base="l"><xs:enumeration value="a b"/><xs:enumeration value="{value}"/></xs:restriction>
              </xs:simpleType>
              {declaration}
            </xs:schema>
            """;
    }

    private static bool IsValid(
        string schema,
        string instance,
        XsdSystemXmlSchemaDeviations deviations,
        CancellationToken cancellationToken
    ) =>
        SchemaValidator
            .ForXsd()
            .WithVersion(XsdVersion.V10)
            .WithSystemXmlSchemaCompatibility(deviations)
            .AddSchema(schema.AsMemory())
            .Build()
            .Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken)
            .IsValid;

    [Test]
    [Arguments("<xs:pattern value='(a)\\2'/>", "aa")]
    [Arguments("<xs:pattern value='a\\Z'/>", "a")]
    [Arguments("<xs:pattern value='(?i)a'/>", "A")]
    [Arguments("<xs:pattern value='a+?(?=b)b'/>", "aab")]
    [Arguments("<xs:pattern value=')('/>", "")]
    public async Task DotNetPattern_DefaultIsASchemaError_SwitchAndBaselineAccept(
        string patterns,
        string value,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = PatternElement(patterns);
        var instance = $"<e>{value}</e>";

        await Assert.That(Builds(schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsFalse();
        await Assert
            .That(IsValid(schema, instance, XsdSystemXmlSchemaDeviations.UseDotNetPatternDialect, cancellationToken))
            .IsTrue();
        await Assert.That(BaselineInstanceErrors(schema, instance)).IsEmpty();
    }

    // System.Xml.Schema wraps the patterns of a step in groups, which shifts the numbers of back references and binds anchors.
    [Test]
    [Arguments("<xs:pattern value='a'/><xs:pattern value='b'/>", "b")]
    [Arguments("<xs:pattern value='a'/><xs:pattern value='b'/>", "ab")]
    [Arguments("<xs:pattern value='(x)\\1'/><xs:pattern value='y'/>", "xx")]
    [Arguments("<xs:pattern value='a|(b)\\1'/>", "bb")]
    [Arguments("<xs:pattern value='a|b'/>", "ax")]
    [Arguments("<xs:pattern value='(a)\\1'/>", "aa")]
    [Arguments("<xs:pattern value='\\i\\c*\\d\\w'/>", "n:1x")]
    [Arguments("<xs:pattern value='a\\\\d'/>", "a\\d")]
    public async Task DotNetPattern_Switch_GivesTheBaselineVerdict(
        string patterns,
        string value,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = PatternElement(patterns);
        var instance = $"<e>{value}</e>";

        await Assert
            .That(IsValid(schema, instance, XsdSystemXmlSchemaDeviations.UseDotNetPatternDialect, cancellationToken))
            .IsEqualTo(BaselineInstanceErrors(schema, instance).Count == 0);
    }

    [Test]
    public async Task DotNetPattern_Switch_RejectsWhatTheRegexEngineRejects() =>
        await Assert
            .That(
                Builds(
                    PatternElement("<xs:pattern value='a{2,1}'/>"),
                    XsdVersion.V10,
                    XsdSystemXmlSchemaDeviations.UseDotNetPatternDialect
                )
            )
            .IsFalse();

    [Test]
    [Timeout(60_000)]
    public async Task DotNetPattern_CatastrophicBacktracking_EndsAsInvalid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = PatternElement("<xs:pattern value='(a+)+b'/>");
        var instance = $"<e>{new string('a', 64)}</e>";

        await Assert
            .That(IsValid(schema, instance, XsdSystemXmlSchemaDeviations.UseDotNetPatternDialect, cancellationToken))
            .IsFalse();
    }

    private static string PatternElement(string patterns) => $"""
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="e">
            <xs:simpleType><xs:restriction base="xs:string">{patterns}</xs:restriction></xs:simpleType>
          </xs:element>
        </xs:schema>
        """;

    // System.Xml.Schema measures "namespace:local", so "urn:t:a" has the length 7 whatever the prefix is.
    [Test]
    [Arguments("<xs:length value='7'/>", "<e xmlns:p='urn:t'>p:a</e>")]
    [Arguments("<xs:length value='3'/>", "<e xmlns:p='urn:t'>p:a</e>")]
    [Arguments("<xs:length value='1'/>", "<e>a</e>")]
    [Arguments("<xs:maxLength value='5'/>", "<e xmlns:b='urn:long:namespace'>b:a</e>")]
    [Arguments("<xs:enumeration value='p:a'/><xs:length value='3'/>", "<e xmlns:p='urn:t'>p:a</e>")]
    public async Task LengthFacetOnQName_Switch_MeasuresTheExpandedName(
        string facets,
        string instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = $"""
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:p="urn:t">
              <xs:element name="e">
                <xs:simpleType><xs:restriction base="xs:QName">{facets}</xs:restriction></xs:simpleType>
              </xs:element>
            </xs:schema>
            """;

        await Assert
            .That(IsValid(schema, instance, XsdSystemXmlSchemaDeviations.EnforceLengthFacetsOnQName, cancellationToken))
            .IsEqualTo(BaselineInstanceErrors(schema, instance).Count == 0);
    }

    [Test]
    public async Task LengthFacetOnQName_EnumerationOfADerivedType_SwitchAndBaselineRejectTheSchema()
    {
        const string Schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:p="urn:t">
              <xs:simpleType name="t"><xs:restriction base="xs:QName"><xs:length value="7"/></xs:restriction></xs:simpleType>
              <xs:simpleType name="u"><xs:restriction base="t"><xs:enumeration value="p:abc"/></xs:restriction></xs:simpleType>
            </xs:schema>
            """;

        await Assert.That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.None)).IsTrue();
        await Assert
            .That(Builds(Schema, XsdVersion.V10, XsdSystemXmlSchemaDeviations.EnforceLengthFacetsOnQName))
            .IsFalse();
        await Assert.That(BaselineAccepts(Schema)).IsFalse();
    }

    private static List<string> BaselineInstanceErrors(string schema, string instance)
    {
        var errors = new List<string>();
        var set = new XmlSchemaSet();
        using (var xsd = XmlReader.Create(new StringReader(schema)))
        {
            set.Add(null, xsd);
        }

        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = set };
        settings.ValidationEventHandler += (_, e) => errors.Add(e.Message);
        using var xml = XmlReader.Create(new StringReader(instance), settings);
#pragma warning disable CA1849, VSTHRD103
        while (xml.Read()) { }
#pragma warning restore CA1849, VSTHRD103

        return errors;
    }
}
