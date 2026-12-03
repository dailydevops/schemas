namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Identity;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Dtd.Validation.Identity;

public class DtdIdTableTests
{
    [Test]
    [Arguments(1u)]
    [Arguments(0xDEADBEEFu)]
    public async Task IdTable_AnySeed_SameResults(uint seed)
    {
        var table = new DtdIdTable(seed);
        for (var i = 0; i < 500; i++)
        {
            await Assert.That(table.TryAdd(("id" + i).AsSpan(), int.MaxValue)).IsEqualTo(DtdIdAddResult.Added);
        }

        for (var i = 0; i < 500; i++)
        {
            await Assert.That(table.Contains(("id" + i).AsSpan())).IsTrue();
            await Assert.That(table.TryAdd(("id" + i).AsSpan(), int.MaxValue)).IsEqualTo(DtdIdAddResult.Duplicate);
        }

        await Assert.That(table.Contains("absent".AsSpan())).IsFalse();
        await Assert.That(table.TryAdd("limit".AsSpan(), 500)).IsEqualTo(DtdIdAddResult.LimitExceeded);
        await Assert.That(table.Count).IsEqualTo(500);
    }

    [Test]
    public async Task IdTable_DefaultConstructor_Works()
    {
        var table = new DtdIdTable();

        await Assert.That(table.TryAdd("a".AsSpan(), 10)).IsEqualTo(DtdIdAddResult.Added);
        await Assert.That(table.Contains("a".AsSpan())).IsTrue();
    }
}
