namespace NetEvolve.Schemas.XPath.Tests.Unit.TypedDocument;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Fakes;
using NetEvolve.Schemas.XPath.Tests.Unit.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An evaluation reads type annotations and typed values from the typed document of its context (#2305).</summary>
public class TypedDocumentContextTests
{
    private sealed class FakeTypedDocument(
        XdmTypeId type,
        XdmSequence values,
        bool hasTypedValue = true,
        bool nilled = false
    ) : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId annotation)
        {
            annotation = node.Kind == XdmNodeKind.Element ? type : node.TypeAnnotation;
            return node.Kind == XdmNodeKind.Element;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            var annotated = hasTypedValue && node.Kind == XdmNodeKind.Element;
            typedValue = annotated ? values : XdmSequence.Empty;
            return annotated;
        }

        public bool HasTypedValue(in XPathNode node) => hasTypedValue || node.Kind != XdmNodeKind.Element;

        public bool IsNilled(in XPathNode node) => nilled && node.Kind == XdmNodeKind.Element;
    }

    private static XdmSequence Run(
        string expression,
        IXPathTypedDocument? typed,
        bool attribute = false,
        XPathVersion? version = null
    )
    {
        var tree = new FakeNodeSource();
        using var context = new XPathEvaluationContext { TypedDocument = typed };
        context.SetContextItem(XdmItem.FromNode(new XPathNode(attribute ? tree.Attribute : tree.Element)));
        var compiled = version is { } v
            ? XPathExpression
                .TryCompile(expression, TypeFixture.Statics.ToBuilder().WithVersion(v).Build(), XPathEngine.AllSlots)
                .Expression!
            : XPathExpression.Compile(expression);
        return compiled.Evaluate(context);
    }

    private static FakeTypedDocument Integer(long value) =>
        new(XdmTypeId.XsInteger, XdmSequence.Create(XdmItem.FromInteger(value)));

    [Test]
    public async Task Data_TypedElement_ReturnsTheTypedValue()
    {
        var value = Run("fn:data(.)", Integer(42));

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetInteger(out var number) ? number : -1).IsEqualTo(42L);
    }

    [Test]
    public async Task Data_UnannotatedNode_ReturnsUntypedAtomic()
    {
        var value = Run("fn:data(.)", Integer(42), attribute: true);

        await Assert.That(value[0].TypeId).IsEqualTo(XdmTypeId.UntypedAtomic);
    }

    [Test]
    public async Task Data_NoTypedDocument_ReturnsUntypedAtomic() =>
        await Assert.That(Run("fn:data(.)", null)[0].TypeId).IsEqualTo(XdmTypeId.UntypedAtomic);

    [Test]
    public async Task Data_SeveralTypedValues_ReturnsAllOfThem()
    {
        var typed = new FakeTypedDocument(
            XdmTypeId.XsInteger,
            XdmSequence.Create([XdmItem.FromInteger(1), XdmItem.FromInteger(2)])
        );

        await Assert.That(Run("fn:data(.)", typed).Count).IsEqualTo(2);
    }

    [Test]
    public async Task Data_NoTypedValue_RaisesAnError()
    {
        var typed = new FakeTypedDocument(XdmTypeId.XsInteger, XdmSequence.Empty, hasTypedValue: false);

        await Assert.That(() => Run("fn:data(.)", typed)).Throws<XPathException>();
    }

    [Test]
    public async Task InstanceOf_NilledElement_DependsOnTheOccurrenceOfTheType()
    {
        var typed = new FakeTypedDocument(XdmTypeId.XsInteger, XdmSequence.Empty, nilled: true);

        await Assert
            .That(Run(". instance of element(*, xs:integer)", typed)[0].TryGetBoolean(out var plain) && plain)
            .IsFalse();
        await Assert
            .That(Run(". instance of element(*, xs:integer?)", typed)[0].TryGetBoolean(out var nillable) && nillable)
            .IsTrue();
    }

    [Test]
    public async Task Nilled_NilledElement_ReturnsTrue()
    {
        var typed = new FakeTypedDocument(XdmTypeId.XsInteger, XdmSequence.Empty, nilled: true);

        await Assert.That(Run("fn:nilled(.)", typed)[0].TryGetBoolean(out var value) && value).IsTrue();
        await Assert.That(Run("fn:nilled(.)", Integer(1))[0].TryGetBoolean(out var plain) && plain).IsFalse();
    }

    [Test]
    public async Task InstanceOf_AnnotatedElement_UsesTheAnnotatedType()
    {
        var typed = Integer(1);

        await Assert
            .That(Run(". instance of element(*, xs:decimal)", typed)[0].TryGetBoolean(out var yes) && yes)
            .IsTrue();
        await Assert
            .That(Run(". instance of element(*, xs:string)", typed)[0].TryGetBoolean(out var no) && no)
            .IsFalse();
    }

    [Test]
    public async Task InstanceOf_NumericElementTest_MatchesAMemberOfTheUnion()
    {
        var typed = Integer(1);

        await Assert
            .That(
                Run(". instance of element(*, xs:numeric)", typed, version: XPathVersion.V31)[0]
                    .TryGetBoolean(out var yes) && yes
            )
            .IsTrue();
        await Assert
            .That(
                Run(". instance of element(*, xs:numeric?)", typed, version: XPathVersion.V31)[0]
                    .TryGetBoolean(out var nillable) && nillable
            )
            .IsTrue();
    }

    [Test]
    public async Task TypedDocument_Assigned_ReplacesTheInternalSourceUntilCleared()
    {
        var typed = Integer(1);
        using var context = new XPathEvaluationContext();
        var untyped = context.Annotations;

        context.TypedDocument = typed;
        var withDocument = context.Annotations;
        context.TypedDocument = null;

        await Assert.That(withDocument).IsNotSameReferenceAs(untyped);
        await Assert.That(context.Annotations).IsSameReferenceAs(untyped);
        await Assert.That(context.TypedDocument).IsNull();
    }

    [Test]
    public async Task Adapter_NullDocument_Throws() =>
        await Assert.That(() => new TypedDocumentAnnotationSource(null!)).Throws<ArgumentNullException>();

    [Test]
    public async Task Adapter_DocumentWithoutTypeSource_HasNoComplexType()
    {
        var tree = new FakeNodeSource();
        var node = new XPathNode(tree.Element);
        var adapter = new TypedDocumentAnnotationSource(Integer(1));

        await Assert.That(adapter.TryGetComplexType(in node, out var view)).IsFalse();
        await Assert.That(view).IsNull();
    }
}
