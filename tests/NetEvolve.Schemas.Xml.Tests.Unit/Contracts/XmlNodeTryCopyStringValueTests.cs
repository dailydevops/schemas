namespace NetEvolve.Schemas.Xml.Tests.Unit.Contracts;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;

/// <summary>The span-based string-value accessor of <see cref="XmlNode"/> (#530).</summary>
public class XmlNodeTryCopyStringValueTests
{
    private const string Xml = "<a xmlns:p=\"urn:p\" id=\"1\"><b>t1</b><!--c--><?pi d?><b>t2</b></a>";

    private static XmlNode Find(XmlNode node, XmlNodeKind kind)
    {
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == kind)
            {
                return child;
            }

            var nested = Find(child, kind);
            if (!nested.IsEmpty)
            {
                return nested;
            }
        }

        return default;
    }

    private static async Task AssertCopies(XmlNode node)
    {
        var expected = node.StringValue;
        var buffer = new char[expected.Length + 3];
        buffer.AsSpan().Fill('#');

        var copied = node.TryCopyStringValue(buffer, out var written);

        await Assert.That(copied).IsTrue();
        await Assert.That(written).IsEqualTo(expected.Length);
        await Assert.That(new string(buffer, 0, written)).IsEqualTo(expected);
        await Assert.That(buffer[written]).IsEqualTo('#');
    }

    private static async Task AssertTooSmall(XmlNode node)
    {
        var expected = node.StringValue;
        var buffer = new char[expected.Length - 1];
        buffer.AsSpan().Fill('#');

        var copied = node.TryCopyStringValue(buffer, out var written);

        await Assert.That(copied).IsFalse();
        await Assert.That(written).IsEqualTo(0);
        await Assert.That(new string(buffer)).IsEqualTo(new string('#', buffer.Length));
    }

    [Test]
    public async Task DocumentTree_EveryNodeKind_CopiesTheStringValue()
    {
        var tree = XmlDocumentLoader.Load(Xml.AsSpan());
        var root = tree.Document;
        var element = root.FirstChild;

        await AssertCopies(root);
        await AssertCopies(element);
        await AssertCopies(element.FirstChild);
        await AssertCopies(Find(root, XmlNodeKind.Text));
        await AssertCopies(Find(root, XmlNodeKind.Comment));
        await AssertCopies(Find(root, XmlNodeKind.ProcessingInstruction));
        await AssertCopies(element.FirstAttribute);
        await AssertCopies(element.FirstNamespace);
    }

    [Test]
    public async Task DocumentTree_TooSmallDestination_ReturnsFalseAndWritesNothing()
    {
        var tree = XmlDocumentLoader.Load(Xml.AsSpan());
        var element = tree.Document.FirstChild;

        await AssertTooSmall(tree.Document);
        await AssertTooSmall(element);
        await AssertTooSmall(element.FirstChild.FirstChild);
        await AssertTooSmall(element.FirstNamespace);
    }

    [Test]
    public async Task DocumentTree_EmptyStringValue_SucceedsWithEmptyDestination()
    {
        var tree = XmlDocumentLoader.Load("<a/>".AsSpan());

        var copied = tree.Document.FirstChild.TryCopyStringValue([], out var written);

        await Assert.That(copied).IsTrue();
        await Assert.That(written).IsEqualTo(0);
    }

    [Test]
    public async Task DocumentTree_ExactSizeDestination_Succeeds()
    {
        var tree = XmlDocumentLoader.Load(Xml.AsSpan());
        var buffer = new char[4];

        var copied = tree.Document.TryCopyStringValue(buffer, out var written);

        await Assert.That(copied).IsTrue();
        await Assert.That(new string(buffer, 0, written)).IsEqualTo("t1t2");
    }

    [Test]
    public async Task CustomTree_UsesTheStringValueByDefault()
    {
        var tree = new FakeXmlTree();
        var a = tree.AddElement(0, "a");
        var b = tree.AddElement(a, "b");
        _ = tree.AddText(b, "t1");
        _ = tree.AddText(a, "t2");
        var element = new XmlNode(tree, a);

        await AssertCopies(element);
        await AssertCopies(tree.Document);
        await AssertTooSmall(element);
    }

    [Test]
    public async Task CustomTree_EmptyValue_SucceedsWithEmptyDestination()
    {
        var tree = new FakeXmlTree();
        var a = tree.AddElement(0, "a");

        var copied = new XmlNode(tree, a).TryCopyStringValue([], out var written);

        await Assert.That(copied).IsTrue();
        await Assert.That(written).IsEqualTo(0);
    }
}
