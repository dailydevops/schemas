namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The coercion rule for JNodes (XPath 4.0, Coercion Rules): a JNode that does not match the item type is replaced by the items of its value.
/// Synthetic data only.
/// </summary>
public class JNodeReplacementTests
{
    private static readonly XPathStaticContext _statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    private static SequenceTypeMatcher Matcher(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var expression, out var diagnostic)
            ? SequenceTypeMatcher.Create(((InstanceOfExpression)expression!).Type, _statics)
            : throw new InvalidOperationException(diagnostic.Code);
    }

    private static XdmItem Wrap(params XdmItem[] inner)
    {
        var node = XPathJNode.Create(XdmSequence.Create(inner));
        return XdmItem.FromJNode(in node);
    }

    [Test]
    public async Task TryReplaceJNodes_NoJNode_ReturnsFalse()
    {
        var value = XdmSequence.Create([XdmItem.FromInteger(1), XdmItem.FromInteger(2)]);

        var changed = Matcher("xs:integer*")
            .TryReplaceJNodes(value, UntypedAnnotationSource.Instance, out var replaced);

        await Assert.That(changed).IsFalse();
        await Assert.That(replaced.Count).IsEqualTo(0);
    }

    [Test]
    public async Task TryReplaceJNodes_MixedValue_ReplacesEachJNodeInPlaceAndKeepsTheRest()
    {
        var value = XdmSequence.Create([
            XdmItem.FromInteger(1),
            Wrap(XdmItem.FromInteger(2), XdmItem.FromInteger(3)),
            XdmItem.FromInteger(4),
            Wrap(),
            Wrap(XdmItem.FromInteger(5)),
        ]);

        var changed = Matcher("xs:integer*")
            .TryReplaceJNodes(value, UntypedAnnotationSource.Instance, out var replaced);

        await Assert.That(changed).IsTrue();
        await Assert.That(replaced.Count).IsEqualTo(5);
        for (var i = 0; i < 5; i++)
        {
            await Assert.That(replaced[i]).IsEqualTo(XdmItem.FromInteger(i + 1));
        }
    }

    [Test]
    public async Task TryReplaceJNodes_AllJNodesEmpty_YieldsTheEmptySequence()
    {
        var value = XdmSequence.Create([Wrap(), Wrap()]);

        var changed = Matcher("xs:integer*")
            .TryReplaceJNodes(value, UntypedAnnotationSource.Instance, out var replaced);

        await Assert.That(changed).IsTrue();
        await Assert.That(replaced.Count).IsEqualTo(0);
    }

    [Test]
    public async Task TryReplaceJNodes_SingleInnerItem_YieldsThatItem()
    {
        var value = XdmSequence.Create(Wrap(XdmItem.FromInteger(9)));

        var changed = Matcher("xs:integer").TryReplaceJNodes(value, UntypedAnnotationSource.Instance, out var replaced);

        await Assert.That(changed).IsTrue();
        await Assert.That(replaced.Count).IsEqualTo(1);
        await Assert.That(replaced[0]).IsEqualTo(XdmItem.FromInteger(9));
    }

    [Test]
    public async Task TryReplaceJNodes_ManyInnerItems_AllocatesNoMoreThanTheResultArrayPlusTheCollector()
    {
        var inner = new XdmItem[64];
        for (var i = 0; i < inner.Length; i++)
        {
            inner[i] = XdmItem.FromInteger(i);
        }

        var value = XdmSequence.Create(Wrap(inner));
        var matcher = Matcher("xs:integer*");
        var changed = false;
        XdmSequence replaced = default;

        AllocationAssert.AtMost(1700, () =>
            changed = matcher.TryReplaceJNodes(value, UntypedAnnotationSource.Instance, out replaced)
        );

        await Assert.That(changed).IsTrue();
        await Assert.That(replaced.Count).IsEqualTo(64);
        await Assert.That(replaced[63]).IsEqualTo(XdmItem.FromInteger(63));
    }
}
