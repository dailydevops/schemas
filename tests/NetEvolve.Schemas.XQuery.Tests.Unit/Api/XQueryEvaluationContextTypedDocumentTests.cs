namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using System.Text;
using System.Threading;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>The typed document of the evaluation context: the host hands in a validated source, the engine reads its annotations.</summary>
public class XQueryEvaluationContextTypedDocumentTests
{
    [Test]
    public async Task TypedDocument_ByDefault_IsNullAndReadsBack()
    {
        using var context = new XQueryEvaluationContext();
        var types = new IntegerTypes();

        await Assert.That(context.TypedDocument).IsNull();

        context.TypedDocument = types;

        await Assert.That(context.TypedDocument).IsSameReferenceAs(types);

        context.TypedDocument = null;

        await Assert.That(context.TypedDocument).IsNull();
    }

    [Test]
    public async Task TypedDocument_Set_SuppliesTheTypedValuesToTheQuery(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes("<r><n>1</n></r>"));
        var query = XQueryExpression.Compile("data(/r/n) instance of xs:integer", null, cancellationToken);
        using var typed = new XQueryEvaluationContext
        {
            TypedDocument = new IntegerTypes(),
            CancellationToken = cancellationToken,
        };
        using var untyped = new XQueryEvaluationContext();
        typed.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));
        untyped.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        var isTyped = query.Evaluate(typed)[0].TryGetBoolean(out var typedResult) && typedResult;
        var isUntyped = query.Evaluate(untyped)[0].TryGetBoolean(out var untypedResult) && untypedResult;

        await Assert.That(isTyped).IsTrue();
        await Assert.That(isUntyped).IsFalse();
    }

    // Annotates every element as an xs:integer with the typed value 1.
    private sealed class IntegerTypes : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = XdmTypeId.XsInteger;
            return node.Kind == XdmNodeKind.Element;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Create(XdmItem.FromInteger(1));
            return node.Kind == XdmNodeKind.Element;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }
}
