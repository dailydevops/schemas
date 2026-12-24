namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The comparison of composite sort key values (XSLT 4.0): the heads, then the tails item by item, and a prefix is the lesser.</summary>
public class CompositeSortValueTests
{
    private static SortValue Key(params object[] items)
    {
        if (items.Length == 0)
        {
            return SortValue.Empty;
        }

        var values = new SortValue[items.Length];
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i] is string text ? XdmItem.FromString(text) : XdmItem.FromInteger((int)items[i]);
            _ = SortValue.TryCreate(in item, false, false, out values[i]);
        }

        return items.Length == 1 ? values[0] : values[0].WithTail(values[1..]);
    }

    [Test]
    public async Task Compare_EqualHeads_ComparesTheTailsItemByItem()
    {
        var order = XsltSorter.Compare(Key(1, 2, 3), Key(1, 2, 4), out var comparable);

        await Assert.That(comparable).IsTrue();
        await Assert.That(order).IsLessThan(0);
    }

    [Test]
    public async Task Compare_PrefixIsLessThanTheLongerSequence_InBothDirections()
    {
        var shorter = XsltSorter.Compare(Key(1, 2), Key(1, 2, 3), out _);
        var longer = XsltSorter.Compare(Key(1, 2, 3), Key(1, 2), out _);
        var headOnly = XsltSorter.Compare(Key(1), Key(1, 2), out _);

        await Assert.That(shorter).IsLessThan(0);
        await Assert.That(longer).IsGreaterThan(0);
        await Assert.That(headOnly).IsLessThan(0);
    }

    [Test]
    public async Task Compare_EqualSequences_AreEqual()
    {
        var order = XsltSorter.Compare(Key(1, 2, 3), Key(1, 2, 3), out var comparable);

        await Assert.That(comparable).IsTrue();
        await Assert.That(order).IsEqualTo(0);
    }

    [Test]
    public async Task Compare_EmptySequence_IsLessThanAnySequence()
    {
        var order = XsltSorter.Compare(Key(), Key(1, 2), out _);

        await Assert.That(order).IsLessThan(0);
    }

    [Test]
    public async Task Compare_DifferentHead_DecidesBeforeTheTails()
    {
        var order = XsltSorter.Compare(Key(2, 1), Key(1, 9, 9), out _);

        await Assert.That(order).IsGreaterThan(0);
    }

    [Test]
    public async Task Compare_TailItemsOfOtherCategories_AreNotComparable()
    {
        var order = XsltSorter.Compare(Key(1, 2), Key(1, "x"), out var comparable);

        await Assert.That(comparable).IsFalse();
        await Assert.That(order).IsEqualTo(0);
    }
}
