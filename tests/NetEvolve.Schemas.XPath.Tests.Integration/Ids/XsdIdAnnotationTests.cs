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
/// <c>fn:id</c> and <c>fn:element-with-id</c> read the ID typing of a schema-validated document through
/// <c>XPathEvaluationContext.TypedDocument</c>: attributes and elements of type <c>xs:ID</c> or a type derived from it, a list type
/// with one item, and a union whose accepting member is such a type (#2592). The schema and the document are synthetic.
/// </summary>
public class XsdIdAnnotationTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:ids"
                   targetNamespace="urn:example:ids" elementFormDefault="qualified">
          <xs:simpleType name="LowerId"><xs:restriction base="xs:ID"><xs:pattern value="[a-z]+"/></xs:restriction></xs:simpleType>
          <xs:simpleType name="IdList"><xs:list itemType="xs:ID"/></xs:simpleType>
          <xs:simpleType name="IdOrNumber"><xs:union memberTypes="t:LowerId xs:integer"/></xs:simpleType>
          <xs:element name="doc">
            <xs:complexType>
              <xs:choice maxOccurs="unbounded">
                <xs:element name="byAttribute">
                  <xs:complexType><xs:attribute name="id" type="xs:ID"/></xs:complexType>
                </xs:element>
                <xs:element name="byRestrictedAttribute">
                  <xs:complexType><xs:attribute name="id" type="t:LowerId"/></xs:complexType>
                </xs:element>
                <xs:element name="plain"><xs:complexType><xs:sequence><xs:element name="key" type="xs:ID"/></xs:sequence></xs:complexType></xs:element>
                <xs:element name="restricted"><xs:complexType><xs:sequence><xs:element name="key" type="t:LowerId"/></xs:sequence></xs:complexType></xs:element>
                <xs:element name="complex">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="key">
                        <xs:complexType>
                          <xs:simpleContent>
                            <xs:extension base="t:LowerId"><xs:attribute name="flag" type="xs:boolean"/></xs:extension>
                          </xs:simpleContent>
                        </xs:complexType>
                      </xs:element>
                    </xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="list"><xs:complexType><xs:sequence><xs:element name="key" type="t:IdList"/></xs:sequence></xs:complexType></xs:element>
                <xs:element name="union"><xs:complexType><xs:sequence><xs:element name="key" type="t:IdOrNumber"/></xs:sequence></xs:complexType></xs:element>
                <xs:element name="name"><xs:complexType><xs:sequence><xs:element name="key" type="xs:NCName"/></xs:sequence></xs:complexType></xs:element>
              </xs:choice>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance = """
        <doc xmlns="urn:example:ids">
          <byAttribute id="alpha"/>
          <byRestrictedAttribute id="beta"/>
          <plain><key>gamma</key></plain>
          <restricted><key>delta</key></restricted>
          <complex><key flag="false">epsilon</key></complex>
          <list><key>zeta</key></list>
          <list><key>eta theta</key></list>
          <union><key>iota</key></union>
          <union><key>853</key></union>
          <name><key>kappa</key></name>
        </doc>
        """;

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///ids.xsd")
        .Build();

    private static XsdAnnotatedResult Annotated()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///ids.xml"));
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
            .WithNamespace("t", "urn:example:ids")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .WithVersion(XPathVersion.V31)
            .Build();
        // fn:element-with-id belongs to XPath 3.x, which only the internal overload enables.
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
    [Arguments("alpha", "byAttribute")]
    [Arguments("beta", "byRestrictedAttribute")]
    public async Task ElementWithId_AnAttributeOfTypeIdOrDerived_ReturnsItsElement(string id, string expected) =>
        await Assert.That(Run($"element-with-id('{id}')/local-name()", typed: true)).IsEqualTo(expected);

    [Test]
    [Arguments("gamma", "plain")]
    [Arguments("delta", "restricted")]
    [Arguments("epsilon", "complex")]
    [Arguments("zeta", "list")]
    [Arguments("iota", "union")]
    public async Task ElementWithId_AnElementOfTypeIdOrDerived_ReturnsItsParent(string id, string expected) =>
        await Assert.That(Run($"element-with-id('{id}')/local-name()", typed: true)).IsEqualTo(expected);

    [Test]
    [Arguments("eta")]
    [Arguments("theta")]
    [Arguments("853")]
    [Arguments("kappa")]
    public async Task ElementWithId_NoIdValue_GivesTheEmptySequence(string id) =>
        await Assert.That(Run($"string(count(element-with-id('{id}')))", typed: true)).IsEqualTo("0");

    [Test]
    [Arguments("alpha beta gamma", "byAttribute byRestrictedAttribute plain")]
    [Arguments("zeta alpha", "byAttribute list")]
    public async Task ElementWithId_SeveralTokens_ReturnsDocumentOrder(string ids, string expected) =>
        await Assert.That(Run($"element-with-id('{ids}')/local-name()", typed: true)).IsEqualTo(expected);

    [Test]
    public async Task ElementWithId_WithoutTypedDocument_FindsNothing() =>
        await Assert.That(Run("string(count(element-with-id('alpha gamma epsilon')))", typed: false)).IsEqualTo("0");

    [Test]
    [Arguments("alpha", "byAttribute")]
    [Arguments("beta", "byRestrictedAttribute")]
    [Arguments("gamma", "key")]
    [Arguments("delta", "key")]
    [Arguments("epsilon", "key")]
    [Arguments("zeta", "key")]
    [Arguments("iota", "key")]
    public async Task Id_ReturnsTheElementThatIsTheId(string id, string expected) =>
        await Assert.That(Run($"id('{id}')/local-name()", typed: true)).IsEqualTo(expected);

    [Test]
    [Arguments("eta")]
    [Arguments("853")]
    [Arguments("kappa")]
    public async Task Id_NoIdValue_GivesTheEmptySequence(string id) =>
        await Assert.That(Run($"string(count(id('{id}')))", typed: true)).IsEqualTo("0");

    [Test]
    public async Task Id_WithoutTypedDocument_FindsNothing() =>
        await Assert.That(Run("string(count(id('alpha gamma')))", typed: false)).IsEqualTo("0");
}
