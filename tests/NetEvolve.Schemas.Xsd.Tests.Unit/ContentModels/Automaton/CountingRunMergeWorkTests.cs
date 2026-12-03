namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using static AutomatonTestKit;

/// <summary>Merging the configurations of a step looks at the configurations of one class only (#1910).</summary>
public sealed class CountingRunMergeWorkTests
{
    private const int Children = 1800;

    [Test]
    public async Task TryStep_ASequenceOfCountedParticles_MergesWithBoundedWork(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var automaton = Compile(Seq(900, 100_000, El(A, 1, 2)));
        var run = new CountingRun(automaton);

        for (var i = 0; i < Children; i++)
        {
            await Assert.That(run.TryStep(A, out _)).IsTrue();
        }

        await Assert.That(run.CeilingExceeded).IsFalse();
        await Assert.That(run.CanEnd()).IsTrue();

        // About 450 live configurations per child, one look each (roughly 400,000 in all); scanning every next configuration for
        // every candidate looked at 183 million.
        await Assert.That(run.ScannedConfigurations).IsLessThan(1_000_000L);
    }

    [Test]
    public async Task TryStep_TheLiveConfigurationsOfTheSequence_AreTheSameAsBefore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var automaton = Compile(Seq(900, 100_000, El(A, 1, 2)));

        await Assert.That(Accepts(automaton, Rep(A, 899))).IsFalse();
        await Assert.That(Accepts(automaton, Rep(A, 900))).IsTrue();
        await Assert.That(Accepts(automaton, Rep(A, 1800))).IsTrue();
        await Assert.That(Accepts(automaton, Rep(A, 200_000))).IsTrue();
        await Assert.That(Accepts(automaton, Rep(A, 200_001))).IsFalse();
    }
}
