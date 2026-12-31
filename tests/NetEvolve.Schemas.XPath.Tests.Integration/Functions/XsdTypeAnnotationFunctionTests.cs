namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>fn:type-of</c>, <c>fn:atomic-type-annotation</c>, <c>fn:node-type-annotation</c>, and <c>fn:schema-type</c> over the typed document of
/// a real XSD validation: anonymous simple types and complex types (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407).
/// </summary>
public class XsdTypeAnnotationFunctionTests
{
    private const string Ns = "urn:example:annotations";

    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:annotations"
                   targetNamespace="urn:example:annotations" elementFormDefault="qualified">
          <xs:simpleType name="Named">
            <xs:restriction base="xs:integer"><xs:minInclusive value="-100000000"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="NamedList"><xs:list itemType="t:Named"/></xs:simpleType>
          <xs:simpleType name="NamedUnion"><xs:union memberTypes="t:Named xs:boolean"/></xs:simpleType>
          <xs:complexType name="Box">
            <xs:sequence><xs:element name="x" type="xs:string" minOccurs="0"/></xs:sequence>
          </xs:complexType>
          <xs:complexType name="Derived">
            <xs:complexContent>
              <xs:extension base="t:Box">
                <xs:sequence><xs:element name="y" type="xs:string" minOccurs="0"/></xs:sequence>
              </xs:extension>
            </xs:complexContent>
          </xs:complexType>
          <xs:element name="doc">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="b" type="t:Named"/>
                <xs:element name="c">
                  <xs:simpleType>
                    <xs:restriction base="xs:integer"><xs:maxExclusive value="10000000"/></xs:restriction>
                  </xs:simpleType>
                </xs:element>
                <xs:element name="d">
                  <xs:simpleType>
                    <xs:restriction base="t:Named"><xs:maxExclusive value="10000000"/></xs:restriction>
                  </xs:simpleType>
                </xs:element>
                <xs:element name="e">
                  <xs:simpleType>
                    <xs:restriction base="xs:integer"><xs:maxExclusive value="100"/></xs:restriction>
                  </xs:simpleType>
                </xs:element>
                <xs:element name="nl" type="t:NamedList"/>
                <xs:element name="u" type="t:NamedUnion"/>
                <xs:element name="box" type="t:Box"/>
                <xs:element name="der" type="t:Derived"/>
                <xs:element name="mx">
                  <xs:complexType mixed="true">
                    <xs:sequence><xs:element name="z" type="xs:string" minOccurs="0"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="em"><xs:complexType/></xs:element>
                <xs:element name="sc">
                  <xs:complexType>
                    <xs:simpleContent>
                      <xs:extension base="t:Named"><xs:attribute name="k" type="xs:string"/></xs:extension>
                    </xs:simpleContent>
                  </xs:complexType>
                </xs:element>
                <xs:element name="plain" type="xs:string"/>
              </xs:sequence>
              <xs:attribute name="at">
                <xs:simpleType>
                  <xs:restriction base="xs:integer"><xs:maxExclusive value="1000"/></xs:restriction>
                </xs:simpleType>
              </xs:attribute>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance =
        "<doc xmlns='urn:example:annotations' at='5'><b>123</b><c>123</c><d>123</d><e>5</e><nl>1 2 3</nl><u>5</u>"
        + "<box/><der/><mx>t<z>q</z></mx><em/><sc k='v'>7</sc><plain>p</plain></doc>";

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///annotations.xsd")
        .Build();

    private static XsdAnnotatedResult Annotated()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///annotations.xml"));
        var result = Validator.ValidateTree(tree, CancellationToken.None);
        return result.Result.IsValid ? result : throw new InvalidOperationException("The fixture must be valid.");
    }

    private static XPathStaticContext Static(bool withProvider) =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("t", Ns)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaProvider(withProvider ? Validator.ToXPathSchemaProvider() : null)
            .Build();

    private static XdmSequence Evaluate(string expression, bool withProvider = true)
    {
        var typed = Annotated();
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed };
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(typed.Document.Document)));
        var compiled = XPathExpression.TryCompile(expression, Static(withProvider), XPathEngine.AllSlots);
        return (compiled.Success ? compiled.Expression! : throw new XPathException(compiled.Diagnostic)).Evaluate(
            evaluation
        );
    }

    private static bool Boolean(string expression, bool withProvider = true)
    {
        var value = Evaluate(expression, withProvider);
        return value.Count == 1 && value[0].TryGetBoolean(out var flag) && flag;
    }

    private const string Anonymous =
        "empty($r ? name) and $r ? is-simple and $r ? base-type() ? name = xs:QName('xs:integer')"
        + " and $r ? primitive-type() ? name = xs:QName('xs:decimal') and $r ? variety = 'atomic'"
        + " and not($r ? matches(42)) and $r ? constructor('-1') = -1";

    [Test]
    [Arguments(
        "let $r := atomic-type-annotation(/t:doc/t:b) return $r ? name = xs:QName('t:Named') and $r ? constructor('-1') = -1"
    )]
    [Arguments("let $r := atomic-type-annotation(/t:doc/t:c) return " + Anonymous)]
    [Arguments("let $r := node-type-annotation(/t:doc/t:c) return " + Anonymous)]
    [Arguments(
        "let $r := node-type-annotation(/t:doc/@at) return empty($r ? name) and $r ? base-type() ? name = xs:QName('xs:integer')"
    )]
    [Arguments(
        "let $r := atomic-type-annotation(/t:doc/t:d) return empty($r ? name) and $r ? is-simple"
            + " and $r ? base-type() ? name = xs:QName('t:Named') and $r ? base-type() ? base-type() ? name = xs:QName('xs:integer')"
            + " and $r ? primitive-type() ? name = xs:QName('xs:decimal') and $r ? constructor('-1') = -1"
    )]
    [Arguments("deep-equal(atomic-type-annotation(/t:doc/t:c), atomic-type-annotation(/t:doc/t:c))")]
    [Arguments("deep-equal(atomic-type-annotation(/t:doc/t:c), node-type-annotation(/t:doc/t:c))")]
    [Arguments("not(deep-equal(atomic-type-annotation(/t:doc/t:c), atomic-type-annotation(/t:doc/t:e)))")]
    [Arguments("not(deep-equal(atomic-type-annotation(/t:doc/t:c), atomic-type-annotation(/t:doc/t:d)))")]
    [Arguments("not(deep-equal(node-type-annotation(/t:doc/t:c), node-type-annotation(/t:doc/t:e)))")]
    public async Task AnonymousSimpleType_IsDescribed(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments(
        "let $r := node-type-annotation(/t:doc) return empty($r ? name) and not($r ? is-simple) and $r ? base-type() ? name = xs:QName('xs:anyType') and $r ? variety = 'element-only' and empty($r ? simple-content-type) and empty($r ? matches) and empty($r ? constructor)"
    )]
    [Arguments("node-type-annotation(/t:doc/t:mx) ? variety = 'mixed'")]
    [Arguments("node-type-annotation(/t:doc/t:em) ? variety = 'empty'")]
    [Arguments(
        "let $r := node-type-annotation(/t:doc/t:sc) return empty($r ? name) and not($r ? is-simple) and $r ? variety = 'simple' and $r ? simple-content-type() ? name = xs:QName('t:Named') and $r ? base-type() ? name = xs:QName('t:Named')"
    )]
    [Arguments(
        "let $r := node-type-annotation(/t:doc/t:box) return $r ? name = xs:QName('t:Box') and not($r ? is-simple) and $r ? base-type() ? name = xs:QName('xs:anyType')"
    )]
    [Arguments(
        "let $r := node-type-annotation(/t:doc/t:der) return $r ? name = xs:QName('t:Derived') and $r ? base-type() ? name = xs:QName('t:Box')"
    )]
    [Arguments("not(deep-equal(node-type-annotation(/t:doc), node-type-annotation(/t:doc/t:mx)))")]
    [Arguments("deep-equal(node-type-annotation(/t:doc), node-type-annotation(/t:doc))")]
    [Arguments("node-type-annotation(/t:doc/t:plain) ? name = xs:QName('xs:string')")]
    public async Task ComplexType_IsDescribed(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments(
        "let $r := schema-type(xs:QName('t:Box')) return not($r ? is-simple) and $r ? variety = 'element-only' and $r ? name = xs:QName('t:Box')"
    )]
    [Arguments("schema-type(xs:QName('t:Derived')) ? base-type() ? name = xs:QName('t:Box')")]
    [Arguments("deep-equal(schema-type(xs:QName('t:Box')), node-type-annotation(/t:doc/t:box))")]
    [Arguments("empty(schema-type(xs:QName('t:Missing')))")]
    [Arguments("schema-type(xs:QName('xs:anyType')) ? variety = 'mixed'")]
    public async Task SchemaType_FindsNamedComplexTypes(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments("atomic-type-annotation(data(/t:doc/t:nl)[2]) ? name = xs:QName('t:Named')")]
    [Arguments("count(data(/t:doc/t:nl)) = 3 and sum(data(/t:doc/t:nl)) = 6")]
    [Arguments("atomic-type-annotation(data(/t:doc/t:u)) ? name = xs:QName('t:Named')")]
    [Arguments("atomic-type-annotation(data(/t:doc/t:sc)) ? name = xs:QName('t:Named')")]
    [Arguments("atomic-type-annotation(data(/t:doc/@at)) ? base-type() ? name = xs:QName('xs:integer')")]
    [Arguments("atomic-type-annotation(data(/t:doc/t:plain)) ? name = xs:QName('xs:string')")]
    public async Task TypedValues_CarryTheUserDefinedType(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments("data(/t:doc/t:c) + 1 = 124")]
    [Arguments("data(/t:doc/t:c) = 123 and data(/t:doc/t:c) lt data(/t:doc/t:d) + 1")]
    [Arguments("data(/t:doc/t:b) + data(/t:doc/t:c) = 246")]
    [Arguments("data(/t:doc/t:c) instance of xs:integer and data(/t:doc/t:c) instance of xs:decimal")]
    [Arguments("data(/t:doc/t:b) instance of t:Named and not(data(/t:doc/t:c) instance of t:Named)")]
    [Arguments("string(data(/t:doc/t:c)) = '123' and xs:double(data(/t:doc/t:c)) = 123e0")]
    [Arguments("data(/t:doc/t:c) castable as xs:string and (data(/t:doc/t:c) cast as xs:string) = '123'")]
    [Arguments("deep-equal(data(/t:doc/t:c), 123)")]
    [Arguments("map { data(/t:doc/t:c): 'x' }(123) = 'x' and map { 123: 'y' }(data(/t:doc/t:c)) = 'y'")]
    [Arguments("count(distinct-values((data(/t:doc/t:c), data(/t:doc/t:b), 123))) = 1")]
    [Arguments("count((data(/t:doc/t:c), data(/t:doc/t:d), 123) ! xs:string(.)[. = '123']) = 3")]
    [Arguments("type-of(data(/t:doc/t:c)) = 'xs:integer'")]
    [Arguments("type-of(data(/t:doc/t:b)) = 'Q{urn:example:annotations}Named'")]
    [Arguments("type-of((data(/t:doc/t:c), data(/t:doc/t:b))) = '(xs:integer|Q{urn:example:annotations}Named)+'")]
    public async Task AnonymousTypedValues_BehaveAsTheirBuiltInType(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    public async Task WithoutStaticSchemaProvider_AnonymousTypeFallsBackToItsBuiltInAncestor(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string expression = "node-type-annotation(/t:doc/t:c) ? name = xs:QName('xs:integer')";

        await Assert.That(Boolean(expression, withProvider: false)).IsTrue();
    }

    [Test]
    public async Task UnvalidatedNodes_KeepTheUntypedAnnotation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var untyped = "node-type-annotation(parse-xml('<a/>')/*) ? name = xs:QName('xs:untyped')";

        await Assert.That(Boolean(untyped)).IsTrue();
    }
}
