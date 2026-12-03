namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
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

        // The chains of a step belong to the thread, so the work is counted around one synchronous loop.
        var before = CountingRun.ScannedConfigurations;
        var accepted = 0;
        for (var i = 0; i < Children; i++)
        {
            if (run.TryStep(A, out _))
            {
                accepted++;
            }
        }

        var scanned = CountingRun.ScannedConfigurations - before;

        await Assert.That(accepted).IsEqualTo(Children);
        await Assert.That(run.CeilingExceeded).IsFalse();
        await Assert.That(run.CanEnd()).IsTrue();

        // About 450 live configurations per child, one look each (roughly 400,000 in all); scanning every next configuration for
        // every candidate looked at 183 million.
        await Assert.That(scanned).IsLessThan(1_000_000L);
    }

    [Test]
    public async Task TryStep_ASmallCountedModel_AllocatesNoBuffersForChaining(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var automaton = Compile(Seq(2, 3, El(A, 1, 2)));

        // A frame of a small counted model holds a few configurations; the chain buffers and the class heads are only for sets that
        // outgrow the linear scan, so the frame pays for its own buffers and nothing else.
        var bytes = AllocationAssert.Measure(() =>
        {
            var run = new CountingRun(automaton);
            for (var i = 0; i < 4; i++)
            {
                _ = run.TryStep(A, out _);
            }
        });

        await Assert.That(bytes).IsLessThan(640);
    }

    [Test]
    public async Task TryStep_ASetThatOutgrowsTheLinearScan_ChainsTheConfigurationsAlreadyHeld(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var automaton = Compile(Seq(20, 40, El(A, 1, 2)));

        // The live set passes eight configurations after a few children; the verdicts must match those of the linear scan.
        await Assert.That(Accepts(automaton, Rep(A, 19))).IsFalse();
        await Assert.That(Accepts(automaton, Rep(A, 20))).IsTrue();
        await Assert.That(Accepts(automaton, Rep(A, 80))).IsTrue();
        await Assert.That(Accepts(automaton, Rep(A, 81))).IsFalse();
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
