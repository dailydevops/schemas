namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Nodes;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The item model of JNodes (Data Model 4.0, "JNodes"; qt4cg/qtspecs commit f0c99407): the four kinds, the children, the identity, and the
/// document order, on synthetic maps and arrays.
/// </summary>
public class XPathJNodeTests
{
    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmItem Number(long value) => XdmItem.FromInteger(value);

    private static XdmSequence Items(params XdmItem[] items) => XdmSequence.Create(items);

    private static XPathJNode Root(in XdmSequence value) => XPathJNode.Create(in value);

    private static XdmItem MapOf(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(Text(key), value);
        }

        return XdmItem.FromFunction(map);
    }

    private static XdmItem ArrayOf(params XdmSequence[] members) => XdmArray.Create(members).ToItem();

    private static List<XPathJNode> Children(in XPathJNode node) => [.. node.Children()];

    [Test]
    public async Task Create_RootHasNoParentAndNoKey_AndKeepsTheValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(Number(1), Number(2));
        var root = Root(in value);

        await Assert.That(root.IsRoot).IsTrue();
        await Assert.That(root.Parent).IsNull();
        await Assert.That(root.Key).IsNull();
        await Assert.That(root.Value).IsEqualTo(value);
    }

    [Test]
    public async Task Kind_IsDerivedFromTheValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var empty = XdmSequence.Empty;
        var atomic = Items(Number(1));
        var array = Items(ArrayOf(Items(Number(1))));
        var map = Items(MapOf(("a", Items(Number(1)))));
        var several = Items(Number(1), Number(2));
        var emptyArray = Items(ArrayOf());
        var boolean = Items(XdmItem.FromBoolean(true));

        await Assert.That(Root(in empty).Kind).IsEqualTo(XPathJNodeKind.Leaf);
        await Assert.That(Root(in atomic).Kind).IsEqualTo(XPathJNodeKind.Leaf);
        await Assert.That(Root(in array).Kind).IsEqualTo(XPathJNodeKind.Array);
        await Assert.That(Root(in emptyArray).Kind).IsEqualTo(XPathJNodeKind.Array);
        await Assert.That(Root(in map).Kind).IsEqualTo(XPathJNodeKind.Map);
        await Assert.That(Root(in boolean).Kind).IsEqualTo(XPathJNodeKind.Leaf);
        await Assert.That(Root(in several).Kind).IsEqualTo(XPathJNodeKind.Sequence);
    }

    [Test]
    public async Task Kind_OfAFunctionItemThatIsNeitherMapNorArray_IsLeafWithoutChildren(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(XdmItem.FromFunction(new ProbeFunction()));
        var root = Root(in value);

        await Assert.That(root.Kind).IsEqualTo(XPathJNodeKind.Leaf);
        await Assert.That(Children(root)).IsEmpty();
    }

    [Test]
    public async Task Children_OfALeaf_AreNone(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var empty = XdmSequence.Empty;
        var atomic = Items(Text("x"));

        await Assert.That(Children(Root(in empty))).IsEmpty();
        await Assert.That(Children(Root(in atomic))).IsEmpty();
    }

    [Test]
    public async Task Children_OfAnArray_AreTheMembersKeyedByPosition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Text("a")), XdmSequence.Empty, Items(Number(1), Number(2))));
        var root = Root(in value);

        var children = Children(root);

        await Assert.That(children.Count).IsEqualTo(3);
        await Assert.That(children[0].Key).IsEqualTo(Number(1));
        await Assert.That(children[0].Value).IsEqualTo(Items(Text("a")));
        await Assert.That(children[0].Kind).IsEqualTo(XPathJNodeKind.Leaf);
        await Assert.That(children[1].Key).IsEqualTo(Number(2));
        await Assert.That(children[1].Value.IsEmpty).IsTrue();
        await Assert.That(children[2].Key).IsEqualTo(Number(3));
        await Assert.That(children[2].Kind).IsEqualTo(XPathJNodeKind.Sequence);
        await Assert.That(children[2].Value.Count).IsEqualTo(2);
        await Assert.That(children[0].IsRoot).IsFalse();
        await Assert.That(children[0].Parent).IsEqualTo(root);
    }

    [Test]
    public async Task Children_OfAMap_AreTheEntriesInMapOrderKeyedByTheKey(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(MapOf(("z", Items(Number(1))), ("a", Items(ArrayOf())), ("m", XdmSequence.Empty)));
        var root = Root(in value);

        var children = Children(root);

        await Assert.That(children.Count).IsEqualTo(3);
        await Assert.That(children[0].Key).IsEqualTo(Text("z"));
        await Assert.That(children[1].Key).IsEqualTo(Text("a"));
        await Assert.That(children[1].Kind).IsEqualTo(XPathJNodeKind.Array);
        await Assert.That(children[2].Key).IsEqualTo(Text("m"));
        await Assert.That(children[2].Value.IsEmpty).IsTrue();
    }

    [Test]
    public async Task Children_OfASequence_AreTheItemsKeyedByPosition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(Text("x"), ArrayOf(), Number(7));
        var children = Children(Root(in value));

        await Assert.That(children.Count).IsEqualTo(3);
        await Assert.That(children[0].Key).IsEqualTo(Number(1));
        await Assert.That(children[0].Value).IsEqualTo(Items(Text("x")));
        await Assert.That(children[1].Key).IsEqualTo(Number(2));
        await Assert.That(children[1].Kind).IsEqualTo(XPathJNodeKind.Array);
        await Assert.That(children[2].Key).IsEqualTo(Number(3));
    }

    [Test]
    public async Task IsSameNode_TheSameChildReachedTwice_IsTheSameNode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Text("a")), Items(MapOf(("k", Items(Number(1)))))));
        var root = Root(in value);

        var first = Children(root)[1];
        var second = Children(root)[1];
        var grandFirst = Children(first)[0];
        var grandSecond = Children(second)[0];

        await Assert.That(first.IsSameNode(in second)).IsTrue();
        await Assert.That(first.Equals(second)).IsTrue();
        await Assert.That(first.GetHashCode()).IsEqualTo(second.GetHashCode());
        await Assert.That(grandFirst.IsSameNode(in grandSecond)).IsTrue();
        await Assert.That(grandFirst.GetHashCode()).IsEqualTo(grandSecond.GetHashCode());
    }

    [Test]
    public async Task IsSameNode_DifferentChildrenOfOneParent_AreDifferent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Text("a")), Items(Text("a"))));
        var children = Children(Root(in value));

        await Assert.That(children[0].IsSameNode(children[1])).IsFalse();
        await Assert.That(children[0].Equals(children[1])).IsFalse();
    }

    [Test]
    public async Task IsSameNode_TwoRootsOverTheSameValue_AreDifferent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Text("a"))));
        var first = Root(in value);
        var second = Root(in value);

        await Assert.That(first.IsSameNode(in second)).IsFalse();
        await Assert.That(Children(first)[0].IsSameNode(Children(second)[0])).IsFalse();
        await Assert.That(first.IsSameNode(in first)).IsTrue();
    }

    [Test]
    public async Task IsSameNode_ChildWithANonStringKey_IsTheSameNodeWhenReachedTwice(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromDouble(1), Items(Text("v")));
        var value = Items(XdmItem.FromFunction(map));
        var root = Root(in value);

        var first = Children(root)[0];
        var second = Children(root)[0];

        await Assert.That(first.IsSameNode(in second)).IsTrue();
        await Assert.That(first.Key).IsEqualTo(XdmItem.FromDouble(1));
    }

    [Test]
    public async Task CompareDocumentOrder_ParentBeforeChildrenAndSiblingsInOrder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(
            ArrayOf(Items(ArrayOf(Items(Number(1)), Items(Number(2)))), Items(MapOf(("k", Items(Number(3))))))
        );
        var root = Root(in value);
        var first = Children(root)[0];
        var firstInner = Children(first)[0];
        var firstInnerSecond = Children(first)[1];
        var second = Children(root)[1];
        var secondInner = Children(second)[0];

        await Assert.That(root.CompareDocumentOrder(in first)).IsLessThan(0);
        await Assert.That(first.CompareDocumentOrder(in root)).IsGreaterThan(0);
        await Assert.That(first.CompareDocumentOrder(in firstInner)).IsLessThan(0);
        await Assert.That(firstInner.CompareDocumentOrder(in firstInnerSecond)).IsLessThan(0);
        await Assert.That(firstInnerSecond.CompareDocumentOrder(in second)).IsLessThan(0);
        await Assert.That(second.CompareDocumentOrder(in firstInner)).IsGreaterThan(0);
        await Assert.That(second.CompareDocumentOrder(in secondInner)).IsLessThan(0);
        await Assert.That(first.CompareDocumentOrder(in first)).IsEqualTo(0);
    }

    [Test]
    public async Task CompareDocumentOrder_AcrossTrees_IsStableAndAntisymmetric(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Number(1))));
        var one = Root(in value);
        var two = Root(in value);
        var oneChild = Children(one)[0];
        var twoChild = Children(two)[0];

        var forward = one.CompareDocumentOrder(in two);
        var backward = two.CompareDocumentOrder(in one);

        await Assert.That(forward).IsNotEqualTo(0);
        await Assert.That(Math.Sign(forward)).IsEqualTo(-Math.Sign(backward));
        await Assert.That(one.CompareDocumentOrder(in two)).IsEqualTo(forward);
        // Trees do not interleave: the whole of one tree comes before the whole of the other.
        await Assert.That(Math.Sign(oneChild.CompareDocumentOrder(in twoChild))).IsEqualTo(Math.Sign(forward));
        await Assert.That(Math.Sign(oneChild.CompareDocumentOrder(in two))).IsEqualTo(Math.Sign(forward));
        await Assert.That(Math.Sign(one.CompareDocumentOrder(in twoChild))).IsEqualTo(Math.Sign(forward));
    }

    [Test]
    public async Task IsSameNode_NodesAtTheSameDepthWithDifferentKeys_AreDifferent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(
            ArrayOf(Items(ArrayOf(Items(Number(1)), Items(Number(2)))), Items(ArrayOf(Items(Number(3)))))
        );
        var root = Root(in value);
        var firstInner = Children(Children(root)[0])[0];
        var secondInner = Children(Children(root)[1])[0];
        var siblingInner = Children(Children(root)[0])[1];

        await Assert.That(firstInner.IsSameNode(in secondInner)).IsFalse();
        await Assert.That(firstInner.IsSameNode(in siblingInner)).IsFalse();
        await Assert.That(firstInner.IsSameNode(in root)).IsFalse();
        await Assert.That(firstInner.Equals((object)secondInner)).IsFalse();
        await Assert.That(firstInner.Equals((object)"x")).IsFalse();
        await Assert.That(firstInner.Equals((object)Children(Children(root)[0])[0])).IsTrue();
        await Assert.That(firstInner.CompareDocumentOrder(in secondInner)).IsLessThan(0);
        await Assert.That(secondInner.CompareDocumentOrder(in firstInner)).IsGreaterThan(0);
        await Assert.That(firstInner.CompareDocumentOrder(in root)).IsGreaterThan(0);
    }

    [Test]
    public async Task Default_IsNoJNode_ButEqualToItself(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var none = default(XPathJNode);
        var value = Items(Number(1));
        var root = Root(in value);

        await Assert.That(none.Equals(default(XPathJNode))).IsTrue();
        await Assert.That(none.Equals(root)).IsFalse();
        await Assert.That(root.Equals(none)).IsFalse();
        await Assert.That(none.GetHashCode()).IsEqualTo(0);
        await Assert.That(() => none.IsRoot).Throws<InvalidOperationException>();
        await Assert.That(() => none.Kind).Throws<InvalidOperationException>();
        await Assert.That(() => root.IsSameNode(in none)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Item_FromJNode_RoundTripsAndKeepsIdentity(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Items(ArrayOf(Items(Text("a"))));
        var root = Root(in value);
        var child = Children(root)[0];

        var item = XdmItem.FromJNode(in child);
        var same = XdmItem.FromJNode(Children(root)[0]);
        var other = XdmItem.FromJNode(in root);

        await Assert.That(item.Kind).IsEqualTo(XdmItemKind.JNode);
        await Assert.That(item.IsJNode).IsTrue();
        await Assert.That(item.IsGNode).IsTrue();
        await Assert.That(item.IsNode).IsFalse();
        await Assert.That(item.TryGetJNode(out var back)).IsTrue();
        await Assert.That(back).IsEqualTo(child);
        await Assert.That(item).IsEqualTo(same);
        await Assert.That(item.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(item == other).IsFalse();
        await Assert.That(item.TryGetNode(out _)).IsFalse();
    }

    [Test]
    public async Task Item_OfOtherKinds_IsNoJNode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var item = Text("a");

        await Assert.That(item.IsJNode).IsFalse();
        await Assert.That(item.IsGNode).IsFalse();
        await Assert.That(item.TryGetJNode(out var node)).IsFalse();
        await Assert.That(node.Equals(default(XPathJNode))).IsTrue();
    }

    [Test]
    public async Task FromJNode_OfDefault_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var node = default(XPathJNode);

        await Assert.That(() => XdmItem.FromJNode(in node)).Throws<ArgumentNullException>();
    }

    private sealed class ProbeFunction()
        : XdmFunction(new XPathQName("urn:example", "probe"), new FunctionSignature([], SequenceTypeInfo.AnyItems))
    {
        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments) =>
            XdmSequence.Empty;
    }
}
