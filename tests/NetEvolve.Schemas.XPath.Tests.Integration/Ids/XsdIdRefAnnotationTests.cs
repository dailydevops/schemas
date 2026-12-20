namespace NetEvolve.Schemas.XPath.Tests.Integration.Ids;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>fn:idref</c> reads the IDREF typing of a schema-validated document through <c>XPathEvaluationContext.TypedDocument</c>: attributes and
/// elements whose typed value is one or more atomic values of <c>xs:IDREF</c> or a type derived from it, a list type per item, and a union by
/// the accepting member (#2592). The schema and the document are synthetic.
/// </summary>
public class XsdIdRefAnnotationTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:refs"
                   targetNamespace="urn:example:refs" elementFormDefault="qualified">
          <xs:simpleType name="Ref"><xs:restriction base="xs:IDREF"><xs:pattern value="[a-z]+"/></xs:restriction></xs:simpleType>
          <xs:simpleType name="RefList"><xs:list itemType="xs:IDREF"/></xs:simpleType>
          <xs:simpleType name="RefOrNumber"><xs:union memberTypes="t:Ref xs:integer"/></xs:simpleType>
          <xs:element name="doc">
            <xs:complexType>
              <xs:sequence maxOccurs="unbounded">
                <xs:element name="anchor" maxOccurs="unbounded">
                  <xs:complexType><xs:attribute name="id" type="xs:ID"/></xs:complexType>
                </xs:element>
                <xs:choice maxOccurs="unbounded" minOccurs="0">
                  <xs:element name="byAttribute"><xs:complexType><xs:attribute name="to" type="xs:IDREF"/></xs:complexType></xs:element>
                  <xs:element name="byRestrictedAttribute"><xs:complexType><xs:attribute name="to" type="t:Ref"/></xs:complexType></xs:element>
                  <xs:element name="byListAttribute"><xs:complexType><xs:attribute name="to" type="xs:IDREFS"/></xs:complexType></xs:element>
                  <xs:element name="byUnionAttribute"><xs:complexType><xs:attribute name="to" type="t:RefOrNumber"/></xs:complexType></xs:element>
                  <xs:element name="plain" type="xs:IDREF"/>
                  <xs:element name="restricted" type="t:Ref"/>
                  <xs:element name="list" type="t:RefList"/>
                  <xs:element name="idrefs" type="xs:IDREFS"/>
                  <xs:element name="union" type="t:RefOrNumber"/>
                  <xs:element name="nil" type="xs:IDREF" nillable="true"/>
                  <xs:element name="name" type="xs:NCName"/>
                </xs:choice>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance = """
        <doc xmlns="urn:example:refs" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
          <anchor id="alpha"/><anchor id="beta"/><anchor id="gamma"/><anchor id="delta"/><anchor id="epsilon"/><anchor id="zeta"/><anchor id="eta"/><anchor id="theta"/>
          <byAttribute to="alpha"/>
          <byRestrictedAttribute to="beta"/>
          <byListAttribute to="gamma delta"/>
          <byUnionAttribute to="epsilon"/>
          <byUnionAttribute to="853"/>
          <plain>alpha</plain>
          <restricted>beta</restricted>
          <list>gamma zeta</list>
          <idrefs>delta zeta</idrefs>
          <union>eta</union>
          <union>853</union>
          <nil xsi:nil="true"/>
          <name>theta</name>
        </doc>
        """;

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///refs.xsd")
        .Build();

    private static XsdAnnotatedResult Annotated()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///refs.xml"));
        var result = Validator.ValidateTree(tree, CancellationToken.None);
        if (!result.Result.IsValid)
        {
            throw new InvalidOperationException("The fixture instance must be valid.");
        }

        return result;
    }

    private static string Run(string expression, bool typed)
    {
        var annotated = Annotated();
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed ? annotated : null };
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(annotated.Document.Document)));
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("t", "urn:example:refs")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .WithVersion(XPathVersion.V31)
            .Build();
        var compiled = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        if (!compiled.Success)
        {
            throw new InvalidOperationException(compiled.Diagnostic.Code + ": " + compiled.Diagnostic.Message);
        }

        var value = compiled.Expression!.Evaluate(evaluation);
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            _ = value[i].TryGetString(out var text);
            parts[i] = text ?? string.Empty;
        }

        return string.Join(" ", parts);
    }

    [Test]
    [Arguments("alpha", "to plain")]
    [Arguments("beta", "to restricted")]
    [Arguments("gamma", "to list")]
    [Arguments("delta", "to idrefs")]
    [Arguments("epsilon", "to")]
    [Arguments("zeta", "list idrefs")]
    [Arguments("eta", "union")]
    public async Task Idref_NodesOfTypeIdrefOrDerived_AreFoundByTheirItems(string id, string expected) =>
        await Assert.That(Run($"idref('{id}')/local-name()", typed: true)).IsEqualTo(expected);

    [Test]
    [Arguments("853")]
    [Arguments("theta")]
    [Arguments("zzz")]
    public async Task Idref_NoIdrefValue_GivesTheEmptySequence(string id) =>
        await Assert.That(Run($"string(count(idref('{id}')))", typed: true)).IsEqualTo("0");

    [Test]
    public async Task Idref_AttributesAreOwnedByTheirElement() =>
        await Assert
            .That(Run("idref('gamma')[self::attribute()]/../local-name()", typed: true))
            .IsEqualTo("byListAttribute");

    [Test]
    public async Task Idref_SeveralTokens_ReturnsDocumentOrderWithoutDuplicates() =>
        await Assert
            .That(Run("idref(('zeta','alpha','zeta'))/local-name()", typed: true))
            .IsEqualTo("to plain list idrefs");

    [Test]
    public async Task Idref_WithoutTypedDocument_FindsNothing() =>
        await Assert.That(Run("string(count(idref('alpha beta gamma zeta')))", typed: false)).IsEqualTo("0");
}
