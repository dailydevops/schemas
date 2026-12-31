namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;

public class XsdXPathSchemaProviderTests
{
    private const string Ns = "urn:example:types";

    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:types"
                   targetNamespace="urn:example:types" elementFormDefault="qualified">
          <xs:simpleType name="Percent">
            <xs:restriction base="xs:integer">
              <xs:minInclusive value="0"/>
              <xs:maxInclusive value="100"/>
            </xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="SmallPercent">
            <xs:restriction base="t:Percent"><xs:maxInclusive value="10"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="Code">
            <xs:restriction base="xs:string">
              <xs:whiteSpace value="collapse"/>
              <xs:pattern value="[A-Z]{3}"/>
            </xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="Codes"><xs:list itemType="t:Code"/></xs:simpleType>
          <xs:simpleType name="Either"><xs:union memberTypes="t:Percent t:Code"/></xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence><xs:element name="share" type="t:Percent" maxOccurs="unbounded"/></xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string AnonymousSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:example:types">
          <xs:simpleType name="AnonList">
            <xs:list><xs:simpleType><xs:restriction base="xs:integer"/></xs:simpleType></xs:list>
          </xs:simpleType>
          <xs:simpleType name="AnonUnion">
            <xs:union><xs:simpleType><xs:restriction base="xs:integer"/></xs:simpleType></xs:union>
          </xs:simpleType>
        </xs:schema>
        """;

    private static IXsdValidator AnonymousValidator() =>
        SchemaValidator.ForXsd().AddSchema(AnonymousSchema.AsMemory(), "file:///a.xsd").Build();

    private static IXsdValidator Validator() =>
        SchemaValidator.ForXsd().AddSchema(Schema.AsMemory(), "file:///s.xsd").Build();

    private static XPathStaticContext Context(IXPathSchemaProvider provider) =>
        XPathStaticContext.Default.ToBuilder().WithNamespace("t", Ns).WithSchemaProvider(provider).Build();

    private static string Evaluate(string expression, IXPathSchemaProvider provider)
    {
        using var evaluation = new XPathEvaluationContext();
        var result = XPathExpression.Compile("string(" + expression + ")", Context(provider)).Evaluate(evaluation);
        var item = result[0];
        if (item.TryGetBoolean(out var flag))
        {
            return flag ? "true" : "false";
        }

        return item.TryGetString(out var text) ? text! : "?";
    }

    // The provider decides the lexical space of a schema type; under XPath 4.0 an XSD 1.1 schema thereby accepts +INF (#3439).
    [Test]
    [Arguments(XsdVersion.V11, true)]
    [Arguments(XsdVersion.V10, false)]
    public async Task ToXPathSchemaProvider_DoubleType_AcceptsPlusInfByTheSchemaVersion(
        XsdVersion version,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string schema = """
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:example:types">
              <xs:simpleType name="Ratio"><xs:restriction base="xs:double"/></xs:simpleType>
            </xs:schema>
            """;
        var validator = await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema(schema.AsMemory(), "file:///r.xsd")
            .BuildAsync(cancellationToken);
        var provider = validator.ToXPathSchemaProvider();

        _ = provider.TryGetSimpleType(new XPathQName(Ns, "Ratio"), out var type);

        await Assert.That(type!.TryValidate("+INF", out _)).IsEqualTo(expected);
    }

    [Test]
    public async Task ToXPathSchemaProvider_SimpleType_ReportsVarietyAndBaseType()
    {
        var provider = Validator().ToXPathSchemaProvider();

        var found = provider.TryGetSimpleType(new XPathQName(Ns, "SmallPercent"), out var type);

        await Assert.That(found).IsTrue();
        await Assert.That(type!.Name).IsEqualTo(new XPathQName(Ns, "SmallPercent"));
        await Assert.That(type.Variety).IsEqualTo(XPathSchemaTypeVariety.Atomic);
        await Assert.That(type.BaseTypeName).IsEqualTo(new XPathQName(Ns, "Percent"));
    }

    [Test]
    [Arguments("Codes", XPathSchemaTypeVariety.List)]
    [Arguments("Either", XPathSchemaTypeVariety.Union)]
    public async Task ToXPathSchemaProvider_ListAndUnion_ReportTheirVariety(
        string local,
        XPathSchemaTypeVariety variety
    )
    {
        var provider = Validator().ToXPathSchemaProvider();

        _ = provider.TryGetSimpleType(new XPathQName(Ns, local), out var type);

        await Assert.That(type!.Variety).IsEqualTo(variety);
    }

    [Test]
    public async Task ToXPathSchemaProvider_List_ReportsTheItemTypeName()
    {
        var provider = Validator().ToXPathSchemaProvider();

        _ = provider.TryGetSimpleType(new XPathQName(Ns, "Codes"), out var list);
        _ = provider.TryGetSimpleType(new XPathQName(Ns, "Percent"), out var atomic);

        await Assert.That(list!.ItemTypeName).IsEqualTo(new XPathQName(Ns, "Code"));
        await Assert.That(list.MemberTypeNames).IsEmpty();
        await Assert.That(atomic!.ItemTypeName).IsNull();
        await Assert.That(atomic.MemberTypeNames).IsEmpty();
    }

    [Test]
    public async Task ToXPathSchemaProvider_Union_ReportsTheMemberTypeNamesInOrder()
    {
        var provider = Validator().ToXPathSchemaProvider();

        _ = provider.TryGetSimpleType(new XPathQName(Ns, "Either"), out var union);

        await Assert.That(union!.ItemTypeName).IsNull();
        await Assert
            .That(union.MemberTypeNames)
            .IsEquivalentTo([new XPathQName(Ns, "Percent"), new XPathQName(Ns, "Code")]);
    }

    [Test]
    public async Task ToXPathSchemaProvider_AnonymousItemAndMemberTypes_AreNotInScopeInXPath()
    {
        var provider = AnonymousValidator().ToXPathSchemaProvider();

        _ = provider.TryGetSimpleType(new XPathQName(Ns, "AnonList"), out var list);

        await Assert.That(list!.ItemTypeName).IsNull();
        await Assert.That(() => Evaluate("'1' castable as t:AnonList", provider)).Throws<XPathException>();
        await Assert.That(() => Evaluate("'1' castable as t:AnonUnion", provider)).Throws<XPathException>();
    }

    [Test]
    [Arguments(Ns, "Missing")]
    [Arguments(Ns, "root")]
    [Arguments("http://www.w3.org/2001/XMLSchema", "integer")]
    public async Task ToXPathSchemaProvider_UnknownOrNonSimpleName_IsNotFound(string ns, string local)
    {
        var provider = Validator().ToXPathSchemaProvider();

        var found = provider.TryGetSimpleType(new XPathQName(ns, local), out var type);

        await Assert.That(found).IsFalse();
        await Assert.That(type).IsNull();
    }

    [Test]
    [Arguments("Percent", "50", true)]
    [Arguments("Percent", "101", false)]
    [Arguments("Percent", "x", false)]
    [Arguments("SmallPercent", "11", false)]
    [Arguments("SmallPercent", "7", true)]
    [Arguments("Code", "ABC", true)]
    [Arguments("Code", "AB", false)]
    public async Task TryValidate_AppliesTheFacets(string local, string lexical, bool expected)
    {
        var provider = Validator().ToXPathSchemaProvider();
        _ = provider.TryGetSimpleType(new XPathQName(Ns, local), out var type);

        await Assert.That(type!.TryValidate(lexical, out _)).IsEqualTo(expected);
    }

    [Test]
    public async Task TryValidate_CollapseType_NormalizesTheLexicalForm()
    {
        var provider = Validator().ToXPathSchemaProvider();
        _ = provider.TryGetSimpleType(new XPathQName(Ns, "Code"), out var type);

        var valid = type!.TryValidate("  ABC\t", out var normalized);

        await Assert.That(valid).IsTrue();
        await Assert.That(normalized).IsEqualTo("ABC");
    }

    [Test]
    public async Task ToXPathSchemaProvider_SameValidator_SharesOneProvider()
    {
        var validator = Validator();

        await Assert.That(validator.ToXPathSchemaProvider()).IsSameReferenceAs(validator.ToXPathSchemaProvider());
    }

    [Test]
    public async Task ToXPathSchemaProvider_NullValidator_Throws() =>
        await Assert.That(() => XsdXPathExtensions.ToXPathSchemaProvider(null!)).Throws<ArgumentNullException>();

    [Test]
    [Arguments("'50' cast as t:Percent", "50")]
    [Arguments("'50' castable as t:Percent", "true")]
    [Arguments("'500' castable as t:Percent", "false")]
    [Arguments("'  ABC ' cast as t:Code", "ABC")]
    [Arguments("t:Percent('7')", "7")]
    [Arguments("t:Percent('7') instance of t:Percent", "true")]
    [Arguments("t:SmallPercent('7') instance of t:Percent", "true")]
    [Arguments("t:Percent('70') instance of t:SmallPercent", "false")]
    public async Task Adapter_UserDefinedAtomicTypes_WorkInXPath(string expression, string expected)
    {
        var provider = Validator().ToXPathSchemaProvider();

        var text = Evaluate(expression, provider);

        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    [Arguments("count('ABC DEF' cast as t:Codes)", "2")]
    [Arguments("count(() cast as t:Codes?)", "0")]
    [Arguments("'ABC DE' castable as t:Codes", "false")]
    [Arguments("'ABC DEF' castable as t:Codes", "true")]
    [Arguments("('ABC DEF' cast as t:Codes)[2] instance of t:Code", "true")]
    [Arguments("('50' cast as t:Either) instance of t:Percent", "true")]
    [Arguments("('ABC' cast as t:Either) instance of t:Code", "true")]
    [Arguments("'abc' castable as t:Either", "false")]
    [Arguments("t:Percent('7') instance of t:Either", "true")]
    public async Task Adapter_ListAndUnionTypes_WorkInXPath(string expression, string expected)
    {
        var provider = Validator().ToXPathSchemaProvider();

        var text = Evaluate(expression, provider);

        await Assert.That(text).IsEqualTo(expected);
    }

    [Test]
    public async Task Adapter_FacetViolationInCast_RaisesAnError()
    {
        var provider = Validator().ToXPathSchemaProvider();

        await Assert.That(() => Evaluate("'500' cast as t:Percent", provider)).Throws<XPathException>();
    }

    [Test]
    public async Task ValidateAndQuery_ValidInstance_ReturnsTheValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tree = XmlDocumentLoader.Load(
            "<root xmlns='urn:example:types'><share>5</share><share>6</share></root>".AsSpan(),
            null,
            new Uri("file:///i.xml")
        );
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("t", Ns).Build();

        var outcome = Validator()
            .ValidateAndQuery(tree, "count(/t:root/t:share[. castable as t:SmallPercent])", context, cancellationToken);

        await Assert.That(outcome.Validation.Result.IsValid).IsTrue();
        await Assert.That(outcome.IsEvaluated).IsTrue();
        await Assert.That(outcome.Value[0].TryGetInteger(out var count) ? count : -1).IsEqualTo(2L);
    }

    [Test]
    public async Task ValidateAndQuery_InvalidInstance_ReportsTheIssuesAndSkipsTheQuery(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tree = XmlDocumentLoader.Load(
            "<root xmlns='urn:example:types'><share>500</share></root>".AsSpan(),
            null,
            new Uri("file:///i.xml")
        );
        var context = XPathStaticContext.Default.ToBuilder().WithNamespace("t", Ns).Build();

        var outcome = Validator().ValidateAndQuery(tree, "count(/t:root/t:share)", context, cancellationToken);

        await Assert.That(outcome.Validation.Result.IsValid).IsFalse();
        await Assert.That(outcome.IsEvaluated).IsFalse();
        await Assert.That(outcome.Value.IsEmpty).IsTrue();
    }

    [Test]
    public async Task ValidateAndQuery_NullArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tree = XmlDocumentLoader.Load("<root/>".AsSpan(), null, new Uri("file:///i.xml"));

        await Assert
            .That(() => Validator().ValidateAndQuery(null!, "1", null, cancellationToken))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => Validator().ValidateAndQuery(tree, null!, null, cancellationToken))
            .Throws<ArgumentNullException>();
    }
}
