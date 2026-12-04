namespace NetEvolve.Schemas.Xml.Tests.Unit.Text.NameTable;

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>The concurrent shared name table with snapshots (#403, AP11 option C).</summary>
public class ConcurrentNameTableTests
{
    [Test]
    public async Task Constructor_InvalidArguments_Throw()
    {
        await Assert.That(() => new ConcurrentNameTable(0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => new ConcurrentNameTable(10, 0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task New_HoldsOnlyTheEmptyString()
    {
        var table = new ConcurrentNameTable(10);

        await Assert.That(table.Count).IsEqualTo(1);
        await Assert.That(table.IsFrozen).IsFalse();
        await Assert.That(table.TryIntern([], out var symbol)).IsEqualTo(XmlNameTableStatus.Ok);
        await Assert.That(symbol.IsEmpty).IsTrue();
        await Assert.That(table.GetString(default)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TryIntern_EqualNames_ShareOneSymbolAndOneString()
    {
        var table = new ConcurrentNameTable(100, 1);

        var first = table.Intern("alpha");
        var second = table.Intern("alpha".AsSpan());
        var other = table.Intern("beta");

        await Assert.That(first).IsEqualTo(second);
        await Assert.That(first).IsNotEqualTo(other);
        await Assert.That(table.Count).IsEqualTo(3);
        await Assert.That(ReferenceEquals(table.GetString(first), table.GetString(second))).IsTrue();
        await Assert.That(table.TryGet("beta", out var found)).IsTrue();
        await Assert.That(found).IsEqualTo(other);
        await Assert.That(table.TryGet("gamma", out _)).IsFalse();
        await Assert.That(table.Lookup("alpha")).IsEqualTo("alpha");
    }

    [Test]
    public async Task TryIntern_ManyNames_GrowsAndKeepsEverySymbol()
    {
        var table = new ConcurrentNameTable(10_000, 1);
        var symbols = Enumerable.Range(0, 2000).Select(i => table.Intern($"n{i}")).ToArray();

        for (var i = 0; i < symbols.Length; i++)
        {
            await Assert.That(table.GetString(symbols[i])).IsEqualTo($"n{i}");
            await Assert.That(table.Intern($"n{i}")).IsEqualTo(symbols[i]);
        }

        await Assert.That(table.Count).IsEqualTo(2001);
    }

    [Test]
    public async Task TryIntern_AtTheLimit_ReportsLimitExceededButStillFindsKnownNames()
    {
        var table = new ConcurrentNameTable(2);
        var known = table.Intern("a");

        await Assert.That(table.TryIntern("b", out var symbol)).IsEqualTo(XmlNameTableStatus.LimitExceeded);
        await Assert.That(symbol).IsEqualTo(default(XmlSymbol));
        await Assert.That(table.TryIntern("a", out var again)).IsEqualTo(XmlNameTableStatus.Ok);
        await Assert.That(again).IsEqualTo(known);
    }

    [Test]
    public async Task Freeze_RefusesNewNamesAndKeepsLookups()
    {
        var table = new ConcurrentNameTable(10);
        var known = table.Intern("a");

        table.Freeze();

        await Assert.That(table.IsFrozen).IsTrue();
        await Assert.That(table.TryIntern("b", out _)).IsEqualTo(XmlNameTableStatus.Frozen);
        await Assert.That(table.TryIntern("a", out var again)).IsEqualTo(XmlNameTableStatus.Ok);
        await Assert.That(again).IsEqualTo(known);
        await Assert.That(() => table.Intern("b")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task GetString_OfAForeignSymbol_ThrowsAndTryGetStringReturnsFalse()
    {
        var table = new ConcurrentNameTable(10);

        await Assert.That(() => table.GetString(new XmlSymbol(5))).Throws<ArgumentOutOfRangeException>();
        await Assert.That(table.TryGetString(new XmlSymbol(5), out var text)).IsFalse();
        await Assert.That(text).IsNull();
        await Assert.That(table.TryGetString(default, out var empty)).IsTrue();
        await Assert.That(empty).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Snapshot_IsFrozenAndKeepsTheSymbolsOfTheTable()
    {
        var table = new ConcurrentNameTable(100);
        var a = table.Intern("a");
        var b = table.Intern("b");

        var snapshot = table.Snapshot();
        var late = table.Intern("late");

        await Assert.That(snapshot.IsFrozen).IsTrue();
        await Assert.That(snapshot.Count).IsEqualTo(3);
        await Assert.That(snapshot.GetString(a)).IsEqualTo("a");
        await Assert.That(snapshot.GetString(b)).IsEqualTo("b");
        await Assert.That(snapshot.TryGet("a", out var found)).IsTrue();
        await Assert.That(found).IsEqualTo(a);
        await Assert.That(snapshot.TryGet("late", out _)).IsFalse();
        await Assert.That(snapshot.TryGetString(a, out var known)).IsTrue();
        await Assert.That(known).IsEqualTo("a");
        await Assert.That(snapshot.TryGetString(late, out var text)).IsFalse();
        await Assert.That(text).IsNull();
        await Assert.That(() => snapshot.GetString(late)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(snapshot.TryIntern("late", out _)).IsEqualTo(XmlNameTableStatus.Frozen);
        await Assert.That(snapshot.TryIntern("a", out var again)).IsEqualTo(XmlNameTableStatus.Ok);
        await Assert.That(again).IsEqualTo(a);
        await Assert.That(table.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Snapshot_SurvivesTheGrowthOfTheTable()
    {
        var table = new ConcurrentNameTable(10_000, 1);
        var a = table.Intern("a");
        var snapshot = table.Snapshot();

        for (var i = 0; i < 2000; i++)
        {
            _ = table.Intern($"n{i}");
        }

        await Assert.That(snapshot.Count).IsEqualTo(2);
        await Assert.That(snapshot.GetString(a)).IsEqualTo("a");
        await Assert.That(snapshot.TryGet("n10", out _)).IsFalse();
    }

    [Test]
    public async Task Snapshot_FreezeIsANoOp_AndTheSnapshotOfAFrozenTableIsComplete()
    {
        var table = new ConcurrentNameTable(10);
        _ = table.Intern("a");
        table.Freeze();

        var snapshot = table.Snapshot();
        snapshot.Freeze();

        await Assert.That(snapshot.Count).IsEqualTo(2);
        await Assert.That(snapshot.IsFrozen).IsTrue();
    }

    [Test]
    public async Task TryIntern_FromManyThreads_GivesOneSymbolPerName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var table = new ConcurrentNameTable(100_000, 1);
        var seen = new ConcurrentDictionary<string, int>();

        _ = Parallel.For(
            0,
            16,
            new ParallelOptions { CancellationToken = cancellationToken, MaxDegreeOfParallelism = 16 },
            worker =>
            {
                for (var i = 0; i < 3000; i++)
                {
                    var name = $"n{(i + worker * 7) % 1500}";
                    var symbol = table.Intern(name);
                    var existing = seen.GetOrAdd(name, symbol.Value);
                    if (existing != symbol.Value || table.GetString(symbol) != name)
                    {
                        throw new InvalidOperationException($"Conflict for {name}");
                    }
                }
            }
        );

        await Assert.That(table.Count).IsEqualTo(1501);
        await Assert.That(seen.Values.Distinct().Count()).IsEqualTo(1500);
    }

    [Test]
    public async Task SharedBetweenParallelLoads_GivesEveryTreeTheSameSymbolsAndIsNotFrozen(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var table = new ConcurrentNameTable(10_000);
        var options = XmlReaderOptions.Default.WithNameTable(table);
        var documents = Enumerable
            .Range(0, 32)
            .Select(i => $"<root xmlns:p=\"urn:p\"><p:item{i % 4} a=\"1\"/><shared b=\"2\"/></root>")
            .ToArray();

        var trees = new NetEvolve.Schemas.Xml.Model.XmlDocumentTree[documents.Length];
        _ = Parallel.For(0, documents.Length, new ParallelOptions { CancellationToken = cancellationToken }, i =>
            trees[i] = XmlDocumentLoader.Load(documents[i].AsSpan(), options)
        );

        await Assert.That(table.IsFrozen).IsFalse();
        await Assert.That(trees.All(tree => ReferenceEquals(tree.Names, table))).IsTrue();
        await Assert.That(table.TryGet("shared", out var shared)).IsTrue();
        foreach (var tree in trees)
        {
            var root = tree.Document.FirstChild;
            await Assert.That(root.FirstChild.NextSibling.Name.Local).IsEqualTo(shared);
        }
    }

    [Test]
    public async Task Seed_FixedSeed_IsKeptByTableAndSnapshot()
    {
        var table = new ConcurrentNameTable(100, 4, 42u);
        _ = table.Intern("alpha");

        var snapshot = (NameTableSnapshot)table.Snapshot();

        await Assert.That(table.Seed).IsEqualTo(42u);
        await Assert.That(snapshot.Seed).IsEqualTo(42u);
    }

    [Test]
    public async Task Seed_Default_DiffersBetweenInstances()
    {
        var seeds = Enumerable.Range(0, 16).Select(_ => new ConcurrentNameTable(10).Seed).Distinct().Count();

        await Assert.That(seeds).IsGreaterThan(1);
    }

    [Test]
    public async Task Seed_CollidingNamesUnderSeedZero_SpreadUnderAnotherSeed()
    {
        var zero = new ConcurrentNameTable(10_000, 2, 0u);
        var other = new ConcurrentNameTable(10_000, 2, 0xC0FFEEu);
        var colliding = Enumerable
            .Range(0, 4096)
            .Select(i => "n" + i)
            .Where(n => (HashSeed.Fnv1a(n, zero.Seed) & 63) == 0)
            .ToArray();

        var spread = colliding.Select(n => HashSeed.Fnv1a(n, other.Seed) & 63).Distinct().Count();

        await Assert.That(colliding.Length).IsGreaterThan(8);
        await Assert.That(spread).IsGreaterThan(1);
    }

    [Test]
    [Arguments(0u)]
    [Arguments(1u)]
    [Arguments(0xDEADBEEFu)]
    public async Task AnySeed_SameResultsForTableAndSnapshot(uint seed)
    {
        var table = new ConcurrentNameTable(10_000, 2, seed);
        var symbols = new XmlSymbol[300];
        for (var i = 0; i < symbols.Length; i++)
        {
            _ = table.TryIntern(("name" + i).AsSpan(), out symbols[i]);
        }

        var snapshot = table.Snapshot();
        for (var i = 0; i < symbols.Length; i++)
        {
            await Assert.That(table.TryGet(("name" + i).AsSpan(), out var again)).IsTrue();
            await Assert.That(again).IsEqualTo(symbols[i]);
            await Assert.That(symbols[i].Value).IsEqualTo(i + 1);
            await Assert.That(snapshot.TryGet(("name" + i).AsSpan(), out var fromSnapshot)).IsTrue();
            await Assert.That(fromSnapshot).IsEqualTo(symbols[i]);
        }

        await Assert.That(table.TryGet(string.Empty.AsSpan(), out var empty)).IsTrue();
        await Assert.That(empty.IsEmpty).IsTrue();
        await Assert.That(table.TryGet("absent", out _)).IsFalse();
        await Assert.That(snapshot.TryGet("absent", out _)).IsFalse();
    }
}
