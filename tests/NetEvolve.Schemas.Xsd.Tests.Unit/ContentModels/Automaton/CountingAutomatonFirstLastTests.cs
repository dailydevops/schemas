namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton;

using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using static AutomatonTestKit;

public class CountingAutomatonFirstLastTests
{
    private static readonly int[] Expected = [2, 5, 9];

    [Test]
    public async Task NullablePrefixAndSuffix_AllowSkippingAndOrdering()
    {
        var m = Compile(Seq(El(A, 0, 1), El(B, 0, 1), El(C), El(D, 0, 1)));

        await Assert.That(Accepts(m, C)).IsTrue();
        await Assert.That(Accepts(m, A, C)).IsTrue();
        await Assert.That(Accepts(m, B, C, D)).IsTrue();
        await Assert.That(Accepts(m, A, B, C, D)).IsTrue();
        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m, C, B)).IsFalse();
        await Assert.That(Accepts(m, D)).IsFalse();
        await Assert.That(m.PositionCount).IsEqualTo(4);
    }

    [Test]
    public async Task NestedChoiceAndSequence_UseFirstAndLastOfTheChildren()
    {
        var m = Compile(Seq(Cho(El(A), Seq(El(B), El(C, 0, 1))), Cho(0, Unbounded, El(D))));

        await Assert.That(Accepts(m, A)).IsTrue();
        await Assert.That(Accepts(m, B)).IsTrue();
        await Assert.That(Accepts(m, B, C, D, D)).IsTrue();
        await Assert.That(Accepts(m, A, D)).IsTrue();
        await Assert.That(Accepts(m, C)).IsFalse();
        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m, D, A)).IsFalse();
    }

    [Test]
    public async Task EmptyAndRemovedGroups_MatchOnlyTheEmptyContent()
    {
        var empty = Compile(Seq());
        var removed = Compile(Seq(El(A, 0, 0)));

        await Assert.That(Accepts(empty)).IsTrue();
        await Assert.That(Accepts(empty, A)).IsFalse();
        await Assert.That(Accepts(removed)).IsTrue();
        await Assert.That(Accepts(removed, A)).IsFalse();
    }

    [Test]
    public async Task RepeatedGroup_LoopsFromLastToFirst()
    {
        var m = Compile(Seq(1, Unbounded, El(A), El(B, 0, 1)));

        await Assert.That(Accepts(m, A, B, A, A, B)).IsTrue();
        await Assert.That(Accepts(m, A, A)).IsTrue();
        await Assert.That(Accepts(m, B)).IsFalse();
        await Assert.That(Accepts(m, A, B, B)).IsFalse();
    }

    [Test]
    public async Task ElementOwning_KeepsTheGivenAscendingIds()
    {
        var particle = AutomatonParticle.ElementOwning(1, 1, [2, 5, 9]);

        await Assert.That(particle.NameIds).IsEquivalentTo(Expected);
        await Assert.That(Accepts(Compile(particle), 5)).IsTrue();
    }
}
