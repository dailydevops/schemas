namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Values;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class XdmSequenceOwnedArrayTests
{
    [Test]
    public async Task FromOwnedArray_WithEmptyArray_IsEmpty()
    {
        var sequence = XdmSequence.FromOwnedArray([]);

        await Assert.That(sequence.Count).IsEqualTo(0);
    }

    [Test]
    public async Task FromOwnedArray_WithOneItem_IsASingleton()
    {
        var sequence = XdmSequence.FromOwnedArray([XdmItem.FromInteger(4)]);

        await Assert.That(sequence.Count).IsEqualTo(1);
        await Assert.That(sequence.TryGetArray(out _)).IsFalse();
        await Assert.That(sequence[0].TryGetInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(4L);
    }

    [Test]
    public async Task FromOwnedArray_WithSeveralItems_WrapsTheArrayWithoutCopying()
    {
        XdmItem[] items = [XdmItem.FromInteger(1), XdmItem.FromInteger(2), XdmItem.FromInteger(3)];

        var sequence = XdmSequence.FromOwnedArray(items);

        await Assert.That(sequence.TryGetArray(out var array)).IsTrue();
        await Assert.That(ReferenceEquals(array, items)).IsTrue();
    }

    [Test]
    public async Task Create_WithSpan_StillCopies()
    {
        XdmItem[] items = [XdmItem.FromInteger(1), XdmItem.FromInteger(2)];

        var sequence = XdmSequence.Create(items);

        await Assert.That(sequence.TryGetArray(out var array)).IsTrue();
        await Assert.That(ReferenceEquals(array, items)).IsFalse();
    }

    [Test]
    [Arguments(-1)]
    [Arguments(2)]
    public async Task Indexer_OutsideTheSequence_Throws(int index)
    {
        var sequence = XdmSequence.FromOwnedArray([XdmItem.FromInteger(1), XdmItem.FromInteger(2)]);

        await Assert.That(() => sequence[index]).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AddRange_OfASequence_AddsEveryItemInOrder()
    {
        using var list = new XdmItemList(100, new SourceSpan(0, 1));
        list.Add(XdmItem.FromInteger(0));
        list.AddRange(XdmSequence.FromOwnedArray([XdmItem.FromInteger(1), XdmItem.FromInteger(2)]));
        list.AddRange(XdmSequence.Create(XdmItem.FromInteger(3)));
        list.AddRange(XdmSequence.Empty);

        var sequence = list.ToSequence();

        await Assert.That(sequence.Count).IsEqualTo(4);
        for (var i = 0; i < 4; i++)
        {
            await Assert.That(sequence[i].TryGetInteger(out var value)).IsTrue();
            await Assert.That(value).IsEqualTo((long)i);
        }
    }

    [Test]
    public async Task Enumerator_WalksArraySingletonAndEmpty()
    {
        var sum = 0L;
        foreach (var item in XdmSequence.FromOwnedArray([XdmItem.FromInteger(1), XdmItem.FromInteger(2)]))
        {
            _ = item.TryGetInteger(out var v);
            sum += v;
        }

        foreach (var item in XdmSequence.Create(XdmItem.FromInteger(10)))
        {
            _ = item.TryGetInteger(out var v);
            sum += v;
        }

        foreach (var _ in XdmSequence.Empty)
        {
            sum += 100;
        }

        await Assert.That(sum).IsEqualTo(13L);
    }
}
