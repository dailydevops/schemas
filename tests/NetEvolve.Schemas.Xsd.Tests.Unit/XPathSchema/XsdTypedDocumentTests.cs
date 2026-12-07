namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class XsdTypedDocumentTests
{
    private const string Ns = "urn:example:typed";

    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:typed"
                   targetNamespace="urn:example:typed" elementFormDefault="qualified">
          <xs:simpleType name="Percent">
            <xs:restriction base="xs:integer">
              <xs:minInclusive value="0"/>
              <xs:maxInclusive value="100"/>
            </xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="SmallPercent">
            <xs:restriction base="t:Percent"><xs:maxInclusive value="10"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="Ints"><xs:list itemType="xs:integer"/></xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="small" type="t:SmallPercent"/>
                <xs:element name="big" type="t:Percent"/>
                <xs:element name="plain" type="xs:string"/>
                <xs:element name="list" type="t:Ints"/>
                <xs:element name="gone" type="xs:integer" nillable="true"/>
                <xs:element name="empty" type="t:Ints"/>
              </xs:sequence>
              <xs:attribute name="level" type="t:Percent"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance =
        "<root xmlns='urn:example:typed' level='42'><small>7</small><big>90</big><plain>x</plain>"
        + "<list>1 2 3</list><gone xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:nil='true'/><empty/></root>";

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///s.xsd")
        .Build();

    private static XsdAnnotatedResult Annotated()
    {
        var validator = Validator;
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///i.xml"));
        var result = validator.ValidateTree(tree, CancellationToken.None);
        if (!result.Result.IsValid)
        {
            throw new InvalidOperationException("The fixture instance must be valid.");
        }

        return result;
    }

    private static XPathStaticContext Static() =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("t", Ns)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .Build();

    private static XdmSequence Evaluate(string expression, XsdAnnotatedResult? typed)
    {
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed };
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode((typed ?? Annotated()).Document.Document)));
        return XPathExpression.Compile(expression, Static()).Evaluate(evaluation);
    }

    private static bool Boolean(string expression, XsdAnnotatedResult? typed) =>
        Evaluate(expression, typed)[0].TryGetBoolean(out var value) && value;

    [Test]
    public async Task Data_AnnotatedInteger_ReturnsTheTypedInteger()
    {
        var typed = Annotated();

        var value = Evaluate("fn:data(/t:root/t:small)", typed);

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetInteger(out var number) ? number : -1).IsEqualTo(7L);
    }

    [Test]
    public async Task Data_WithoutTypedDocument_ReturnsUntypedAtomic()
    {
        var value = Evaluate("fn:data(/t:root/t:small)", null);

        await Assert.That(value[0].TypeId).IsEqualTo(XdmTypeId.UntypedAtomic);
    }

    [Test]
    public async Task Data_ListType_ReturnsEveryItem()
    {
        var value = Evaluate("fn:data(/t:root/t:list)", Annotated());

        await Assert.That(value.Count).IsEqualTo(3);
        await Assert.That(value[2].TryGetInteger(out var last) ? last : -1).IsEqualTo(3L);
    }

    [Test]
    public async Task Data_NilledElement_ReturnsTheEmptySequence()
    {
        var value = Evaluate("fn:data(/t:root/t:gone)", Annotated());

        await Assert.That(value.IsEmpty).IsTrue();
    }

    [Test]
    public async Task Data_ElementOnlyContent_RaisesFoty0012()
    {
        var typed = Annotated();

        await Assert.That(() => Evaluate("fn:data(/t:root)", typed)).Throws<XPathException>();
    }

    [Test]
    public async Task Data_Attribute_ReturnsTheTypedValue()
    {
        var value = Evaluate("fn:data(/t:root/@level) + 1", Annotated());

        await Assert.That(value[0].TryGetInteger(out var number) ? number : -1).IsEqualTo(43L);
    }

    [Test]
    [Arguments("/t:root/t:small instance of element(*, t:SmallPercent)", true)]
    [Arguments("/t:root/t:small instance of element(*, t:Percent)", true)]
    [Arguments("/t:root/t:small instance of element(*, xs:integer)", true)]
    [Arguments("/t:root/t:big instance of element(*, t:SmallPercent)", false)]
    [Arguments("/t:root/t:plain instance of element(*, xs:integer)", false)]
    [Arguments("/t:root/@level instance of attribute(*, t:Percent)", true)]
    [Arguments("/t:root/@level instance of attribute(*, t:SmallPercent)", false)]
    [Arguments("/t:root/t:gone instance of element(*, xs:integer)", false)]
    [Arguments("/t:root/t:gone instance of element(*, xs:integer?)", true)]
    public async Task InstanceOf_AnnotatedNode_HonorsTheTypeAndDerivation(string expression, bool expected)
    {
        var typed = Annotated();

        await Assert.That(Boolean(expression, typed)).IsEqualTo(expected);
    }

    [Test]
    public async Task InstanceOf_WithoutTypedDocument_SeesUntypedNodes()
    {
        await Assert.That(Boolean("/t:root/t:small instance of element(*, xs:untyped)", null)).IsTrue();
        await Assert.That(Boolean("/t:root/t:small instance of element(*, t:Percent)", null)).IsFalse();
    }

    [Test]
    public async Task TreatAs_AnnotatedNode_PassesForTheTypeAndItsBase()
    {
        var value = Evaluate("(/t:root/t:small treat as element(*, t:Percent))/string()", Annotated());

        await Assert.That(value[0].TryGetString(out var text) ? text : "?").IsEqualTo("7");
    }

    [Test]
    public async Task TreatAs_NodeOfAnotherType_RaisesAnError()
    {
        var typed = Annotated();

        await Assert
            .That(() => Evaluate("/t:root/t:big treat as element(*, t:SmallPercent)", typed))
            .Throws<XPathException>();
    }

    [Test]
    public async Task TypedDocument_Reset_KeepsTheDocument()
    {
        var typed = Annotated();
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed };

        evaluation.Reset();

        await Assert.That(evaluation.TypedDocument).IsSameReferenceAs(typed);
    }

    [Test]
    public async Task TypedDocument_SetToNull_ReturnsToUntypedProcessing()
    {
        var typed = Annotated();
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed };
        evaluation.TypedDocument = null;
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(typed.Document.Document)));

        var value = XPathExpression.Compile("fn:data(/t:root/t:small)", Static()).Evaluate(evaluation);

        await Assert.That(value[0].TypeId).IsEqualTo(XdmTypeId.UntypedAtomic);
    }

    [Test]
    public async Task TryGetTypeAnnotation_AnnotatedAndUnannotatedNodes_Differ()
    {
        var typed = Annotated();
        var root = new XPathNode(typed.Document.Document.FirstChild);
        var small = new XPathNode(typed.Document.Document.FirstChild.FirstChild);

        var annotated = typed.TryGetTypeAnnotation(small, out var type);
        var document = typed.TryGetTypeAnnotation(new XPathNode(typed.Document.Document), out var documentType);

        await Assert.That(annotated).IsTrue();
        await Assert.That(type).IsNotEqualTo(XdmTypeId.Untyped);
        await Assert.That(document).IsFalse();
        await Assert.That(documentType).IsEqualTo(XdmTypeId.Untyped);
        await Assert.That(typed.HasTypedValue(root)).IsFalse();
        await Assert.That(typed.IsNilled(small)).IsFalse();
    }

    [Test]
    public async Task TryGetTypedValue_ForeignNode_IsNotAnnotated()
    {
        var typed = Annotated();
        var other = XmlDocumentLoader.Load("<a>1</a>".AsSpan(), null, new Uri("file:///o.xml"));
        var node = new XPathNode(other.Document.FirstChild);

        await Assert.That(typed.TryGetTypedValue(node, out var value)).IsFalse();
        await Assert.That(value.IsEmpty).IsTrue();
        await Assert.That(typed.HasTypedValue(node)).IsTrue();
        await Assert.That(typed.IsNilled(node)).IsFalse();
    }
}
