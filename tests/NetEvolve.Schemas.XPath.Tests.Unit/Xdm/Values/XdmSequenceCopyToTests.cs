namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Values;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class XdmSequenceCopyToTests
{
    private static XdmItem I(long value) => XdmItem.FromInteger(value);

    private static long At(XdmItem[] items, int index) => items[index].TryGetInteger(out var v) ? v : -1;

    [Test]
    public async Task CopyTo_ExactFit_CopiesAllItemsInOrder()
    {
        var sequence = XdmSequence.Create([I(1), I(2), I(3)]);
        var destination = new XdmItem[3];

        sequence.CopyTo(destination);

        await Assert.That(At(destination, 0)).IsEqualTo(1L);
        await Assert.That(At(destination, 1)).IsEqualTo(2L);
        await Assert.That(At(destination, 2)).IsEqualTo(3L);
    }

    [Test]
    public async Task CopyTo_LongerDestination_LeavesTheRestUntouched()
    {
        var sequence = XdmSequence.Create([I(1), I(2)]);
        XdmItem[] destination = [I(9), I(9), I(7)];

        sequence.CopyTo(destination);

        await Assert.That(At(destination, 0)).IsEqualTo(1L);
        await Assert.That(At(destination, 1)).IsEqualTo(2L);
        await Assert.That(At(destination, 2)).IsEqualTo(7L);
    }

    [Test]
    public async Task CopyTo_TooShortDestination_ThrowsArgumentException()
    {
        var sequence = XdmSequence.Create([I(1), I(2), I(3)]);

        await Assert.That(() => sequence.CopyTo(new XdmItem[2])).Throws<ArgumentException>();
    }

    [Test]
    public async Task CopyTo_EmptySequence_CopiesNothing()
    {
        XdmItem[] destination = [I(5)];

        XdmSequence.Empty.CopyTo(destination);
        XdmSequence.Empty.CopyTo([]);

        await Assert.That(At(destination, 0)).IsEqualTo(5L);
    }

    [Test]
    public async Task CopyTo_Singleton_CopiesTheItem()
    {
        var destination = new XdmItem[1];

        XdmSequence.Create(I(4)).CopyTo(destination);

        await Assert.That(At(destination, 0)).IsEqualTo(4L);
        await Assert.That(() => XdmSequence.Create(I(4)).CopyTo([])).Throws<ArgumentException>();
    }

    [Test]
    public async Task CopyTo_OwnedArray_CopiesAndDoesNotAliasTheDestination()
    {
        var sequence = XdmSequence.FromOwnedArray([I(1), I(2)]);
        var destination = new XdmItem[2];

        sequence.CopyTo(destination);
        destination[0] = I(8);

        await Assert.That(sequence[0] == I(1)).IsTrue();
    }

    [Test]
    public async Task CopyTo_LazySequence_EnumeratesTheSourceOnce()
    {
        var source = new CountingSource();
        var sequence = XdmSequence.FromLazy(source);
        var destination = new XdmItem[3];

        sequence.CopyTo(destination);
        sequence.CopyTo(destination);

        await Assert.That(At(destination, 0)).IsEqualTo(1L);
        await Assert.That(At(destination, 2)).IsEqualTo(3L);
        await Assert.That(source.Enumerations).IsEqualTo(1);
        await Assert.That(() => sequence.CopyTo(new XdmItem[2])).Throws<ArgumentException>();
    }

    private sealed class CountingSource : IEnumerable<XdmItem>
    {
        public int Enumerations { get; private set; }

        public IEnumerator<XdmItem> GetEnumerator()
        {
            Enumerations++;
            yield return I(1);
            yield return I(2);
            yield return I(3);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
