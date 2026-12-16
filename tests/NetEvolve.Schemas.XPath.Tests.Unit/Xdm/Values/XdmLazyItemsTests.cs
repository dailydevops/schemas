namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Values;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class XdmLazyItemsTests
{
    private static IEnumerable<XdmItem> Source(int count)
    {
        for (var i = 0; i < count; i++)
        {
            yield return XdmItem.FromInteger(i);
        }
    }

    [Test]
    public async Task Items_ReadFromTwoThreadsAtOnce_BothSeeAllItemsAndTheSameArray(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const int Rounds = 200;
        const int Count = 20_000;

        for (var round = 0; round < Rounds; round++)
        {
            var lazy = new XdmLazyItems(Source(Count));
            using var barrier = new Barrier(2);

            XdmItem[] Read()
            {
                _ = barrier.SignalAndWait(TimeSpan.FromSeconds(30), cancellationToken);
                return lazy.Items;
            }

            var first = Task.Factory.StartNew(
                Read,
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default
            );
            var second = Task.Factory.StartNew(
                Read,
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default
            );
            var results = await Task.WhenAll(first, second);

            await Assert.That(results[0].Length).IsEqualTo(Count);
            await Assert.That(results[1]).IsSameReferenceAs(results[0]);
        }
    }

    [Test]
    public async Task UnreadSource_AfterTheFirstRead_IsNull(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var lazy = new XdmLazyItems(Source(3));

        await Assert.That(lazy.UnreadSource).IsNotNull();
        await Assert.That(lazy.Items.Length).IsEqualTo(3);
        await Assert.That(lazy.UnreadSource).IsNull();
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(17)]
    [Arguments(5000)]
    public async Task Items_DrainsEverySourceSizeInOrder(int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = new XdmLazyItems(Source(count)).Items;

        await Assert.That(items.Length).IsEqualTo(count);
        for (var i = 0; i < count; i++)
        {
            await Assert.That(items[i].Equals(XdmItem.FromInteger(i))).IsTrue();
        }
    }

    [Test]
    public async Task Items_SourceThrowsWhileDraining_PropagatesAndStaysUnread(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        static IEnumerable<XdmItem> Failing()
        {
            yield return XdmItem.FromInteger(1);
            throw new InvalidOperationException();
        }

        var lazy = new XdmLazyItems(Failing());

        Assert.Throws<InvalidOperationException>(() => _ = lazy.Items);
        await Assert.That(lazy.UnreadSource).IsNotNull();
    }
}
