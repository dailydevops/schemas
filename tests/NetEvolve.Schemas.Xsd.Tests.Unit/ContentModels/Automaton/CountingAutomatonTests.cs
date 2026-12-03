namespace NetEvolve.Schemas.Xsd.Tests.Unit.ContentModels.Automaton;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Unit.Fakes;
using static AutomatonTestKit;

public class CountingAutomatonTests
{
    [Test]
    public async Task Sequence_AcceptsTheOrderAndRejectsTheRest()
    {
        var m = Compile(Seq(El(A), El(B)));

        await Assert.That(Accepts(m, A, B)).IsTrue();
        await Assert.That(Accepts(m, A)).IsFalse();
        await Assert.That(Accepts(m)).IsFalse();
        await Assert.That(Accepts(m, B, A)).IsFalse();
        await Assert.That(Accepts(m, A, B, B)).IsFalse();
    }

    [Test]
    public async Task Choice_AcceptsExactlyOneAlternative()
    {
        var m = Compile(Cho(El(A), El(B)));

        await Assert.That(Accepts(m, A)).IsTrue();
        await Assert.That(Accepts(m, B)).IsTrue();
        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m)).IsFalse();
    }

    [Test]
    public async Task NestedGroups_AcceptTheExpectedSequences()
    {
        // (a, (b | c)*, d)
        var m = Compile(Seq(El(A), Cho(0, Unbounded, El(B), El(C)), El(D)));

        await Assert.That(Accepts(m, A, D)).IsTrue();
        await Assert.That(Accepts(m, A, B, C, B, D)).IsTrue();
        await Assert.That(Accepts(m, A, B, D, D)).IsFalse();
        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m, D)).IsFalse();
    }

    [Test]
    public async Task EmptiableGroups_AcceptTheEmptyContentAndSkips()
    {
        // (a?, (b, c)?, d?)
        var m = Compile(Seq(El(A, 0, 1), Seq(0, 1, El(B), El(C)), El(D, 0, 1)));

        await Assert.That(Accepts(m)).IsTrue();
        await Assert.That(Accepts(m, A)).IsTrue();
        await Assert.That(Accepts(m, B, C)).IsTrue();
        await Assert.That(Accepts(m, A, B, C, D)).IsTrue();
        await Assert.That(Accepts(m, D)).IsTrue();
        await Assert.That(Accepts(m, B)).IsFalse();
        await Assert.That(Accepts(m, D, A)).IsFalse();
    }

    [Test]
    public async Task LongSequenceOfOptionalElements_AcceptsEverySubsequenceInOrder()
    {
        // 40 optional elements have 40 * 41 / 2 follow transitions, well beyond the first buffer of the compiler.
        const int count = 40;
        var children = new AutomatonParticle[count];
        for (var i = 0; i < count; i++)
        {
            children[i] = El(i, 0, 1);
        }

        var m = Compile(Seq(children));

        await Assert.That(Accepts(m)).IsTrue();
        await Assert.That(Accepts(m, 0, 17, 39)).IsTrue();
        await Assert.That(Accepts(m, 5, 6, 7, 8, 9)).IsTrue();
        await Assert.That(Accepts(m, 39)).IsTrue();
        await Assert.That(Accepts(m, 17, 5)).IsFalse();
        await Assert.That(Accepts(m, 3, 3)).IsFalse();
    }

    [Test]
    public async Task EmptiableBodyUnderACounter_AcceptsFewerIterations()
    {
        // (a?){2}: empty iterations pad the minimum.
        var m = Compile(Seq(2, 2, El(A, 0, 1)));

        await Assert.That(Accepts(m)).IsTrue();
        await Assert.That(Accepts(m, A)).IsTrue();
        await Assert.That(Accepts(m, A, A)).IsTrue();
        await Assert.That(Accepts(m, A, A, A)).IsFalse();
    }

    [Test]
    public async Task MaxOccursZero_RemovesTheParticle()
    {
        var m = Compile(Seq(El(A), El(B, 0, 0), El(C)));

        await Assert.That(m.PositionCount).IsEqualTo(2);
        await Assert.That(Accepts(m, A, C)).IsTrue();
        await Assert.That(Accepts(m, A, B, C)).IsFalse();
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(1, false)]
    [Arguments(2, true)]
    [Arguments(4, true)]
    [Arguments(5, false)]
    public async Task CounterBoundaries_LeafRange(int count, bool expected)
    {
        var m = Compile(El(A, 2, 4));

        await Assert.That(Accepts(m, Rep(A, count))).IsEqualTo(expected);
    }

    [Test]
    [Arguments(1, false)]
    [Arguments(2, false)]
    [Arguments(3, false)]
    [Arguments(4, true)]
    [Arguments(5, true)]
    [Arguments(6, true)]
    [Arguments(7, false)]
    [Arguments(8, false)]
    public async Task CounterBoundaries_NestedCountedGroups(int count, bool expected)
    {
        // (a{2,3}){2}: 4 = 2+2, 5 = 2+3, 6 = 3+3; 3 is one iteration short and 7 one over.
        var m = Compile(Seq(2, 2, El(A, 2, 3)));

        await Assert.That(Accepts(m, Rep(A, count))).IsEqualTo(expected);
    }

    [Test]
    public async Task CounterBoundaries_CountedGroupOfSequence()
    {
        // (a, b{1,2}){2,3}
        var m = Compile(Seq(2, 3, El(A), El(B, 1, 2)));

        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m, A, B, A, B)).IsTrue();
        await Assert.That(Accepts(m, A, B, B, A, B)).IsTrue();
        await Assert.That(Accepts(m, A, B, A, B, A, B)).IsTrue();
        await Assert.That(Accepts(m, A, B, A, B, A, B, A, B)).IsFalse();
        await Assert.That(Accepts(m, A, B, B, B, A, B)).IsFalse();
    }

    [Test]
    public async Task UnboundedWithMinimum_SaturatesTheCounter()
    {
        var m = Compile(El(A, 3, Unbounded));

        await Assert.That(Accepts(m, Rep(A, 2))).IsFalse();
        await Assert.That(Accepts(m, Rep(A, 3))).IsTrue();
        await Assert.That(Accepts(m, Rep(A, 1000))).IsTrue();
    }

    [Test]
    public async Task OverlappingCounterPaths_KeepEveryConfiguration()
    {
        // (a{1,2}){1,2}: after one a, one or two iterations are live.
        var m = Compile(Seq(1, 2, El(A, 1, 2)));

        await Assert.That(Accepts(m, Rep(A, 4))).IsTrue();
        await Assert.That(Accepts(m, Rep(A, 5))).IsFalse();
    }

    [Test]
    public async Task MaxOccursOfOneBillion_CompilesToTheSizeOfMaxOccursTwo()
    {
        var small = Compile(Seq(El(A, 1, 2), El(B)));
        var big = Compile(Seq(El(A, 1, 1_000_000_000), El(B)));
        var nestedBig = Compile(Seq(1, 1_000_000_000, El(A, 1, 1_000_000_000)));
        var nestedSmall = Compile(Seq(1, 2, El(A, 1, 2)));

        await Assert.That(big.PositionCount).IsEqualTo(small.PositionCount);
        await Assert.That(big.TransitionCount).IsEqualTo(small.TransitionCount);
        await Assert.That(big.CounterSlots).IsEqualTo(small.CounterSlots);
        await Assert.That(nestedBig.PositionCount).IsEqualTo(nestedSmall.PositionCount);
        await Assert.That(nestedBig.TransitionCount).IsEqualTo(nestedSmall.TransitionCount);
        await Assert.That(nestedBig.CounterSlots).IsEqualTo(nestedSmall.CounterSlots);
        await Assert.That(Accepts(big, A, A, A, B)).IsTrue();
    }

    [Test]
    public async Task MinOccursOfOneBillion_IsUnsatisfiedByAShortRun()
    {
        var m = Compile(El(A, 1_000_000_000, 1_000_000_000));

        await Assert.That(Accepts(m, Rep(A, 100))).IsFalse();
    }

    [Test]
    public async Task MatchStep_AllocatesNothing()
    {
        var m = Compile(Seq(2, 3, El(A), El(B, 1, 2), Cho(El(C), El(D, 0, Unbounded))));
        var run = m.CreateRun();
        int[] input = [A, B, C, A, B, B, D, D];

        AllocationAssert.NoAllocation(() =>
        {
            run.Reset();
            foreach (var id in input)
            {
                _ = run.TryStep(id, out _);
            }

            _ = run.CanEnd();
        });

        await Assert.That(run.CanEnd()).IsTrue();
    }

    [Test]
    public async Task FailedStep_ReportsTheExpectedNames_AndKeepsTheState()
    {
        var m = Compile(Seq(El(A), Cho(El(B), El(C)), El(D)));
        var run = m.CreateRun();
        _ = run.TryStep(A, out _);
        var expected = new int[8];

        var rejected = run.TryStep(D, out var matched);
        var written = run.CollectExpected(expected, out var wildcard);
        var list = new List<int>(expected[..written]);
        list.Sort();
        var recovers = run.TryStep(C, out _);

        await Assert.That(rejected).IsFalse();
        await Assert.That(matched).IsEqualTo(default(MatchedParticle));
        await Assert.That(list).IsEquivalentTo([B, C]);
        await Assert.That(wildcard).IsFalse();
        await Assert.That(recovers).IsTrue();
    }

    [Test]
    public async Task CollectExpected_IsBoundedByTheDestination_AndHonorsCounters()
    {
        var m = Compile(Seq(El(A, 2, 2), El(B)));
        var run = m.CreateRun();
        _ = run.TryStep(A, out _);
        var one = new int[1];

        var written = run.CollectExpected(one, out _);

        // After one of two required a, only a may follow, never b.
        await Assert.That(written).IsEqualTo(1);
        await Assert.That(one[0]).IsEqualTo(A);
    }

    [Test]
    public async Task Wildcard_MatchesByNameThroughTheSeam_AndReportsMatchedParticle()
    {
        var log = new List<string>();
        var any = new FakeWildcard(log, XsdProcessContents.Lax, "urn:x");
        var m = Compile(Seq(El(A), AutomatonParticle.Wildcard(0, Unbounded, any)));
        var run = m.CreateRun();

        var first = run.TryStep(A, new XPathQName("", "a"), out var matchedA);
        var second = run.TryStep(-1, new XPathQName("urn:x", "other"), out var matchedWildcard);
        var third = run.TryStep(-1, new XPathQName("urn:y", "other"), out _);

        await Assert.That(first).IsTrue();
        await Assert.That(matchedA.IsWildcard).IsFalse();
        await Assert.That(second).IsTrue();
        await Assert.That(matchedWildcard.IsWildcard).IsTrue();
        await Assert.That(matchedWildcard.ParticleIndex).IsEqualTo(1);
        await Assert.That(third).IsFalse();
        await Assert.That(run.CanEnd()).IsTrue();
    }

    [Test]
    public async Task Wildcard_ExpectedReportsTheWildcardFlag()
    {
        var any = new FakeWildcard([], XsdProcessContents.Skip, "urn:x");
        var m = Compile(Seq(El(A), AutomatonParticle.Wildcard(1, 1, any)));
        var run = m.CreateRun();
        _ = run.TryStep(A, out _);
        var expected = new int[4];

        var written = run.CollectExpected(expected, out var wildcard);

        await Assert.That(written).IsEqualTo(0);
        await Assert.That(wildcard).IsTrue();
    }

    [Test]
    public async Task ElementPriorityOverWildcard_PicksTheNamedParticle()
    {
        var any = new FakeWildcard([], XsdProcessContents.Lax, "");
        var m = Compile(Cho(AutomatonParticle.Wildcard(1, 1, any), El(A)));
        var run = m.CreateRun();

        _ = run.TryStep(A, new XPathQName("", "a"), out var matched);

        await Assert.That(matched.IsWildcard).IsFalse();
    }

    [Test]
    public async Task SubstitutionClosure_IsOnePositionWithManyNames()
    {
        var m = Compile(Seq(AutomatonParticle.Element(1, 1, A, B, C), El(D)));

        await Assert.That(m.PositionCount).IsEqualTo(2);
        await Assert.That(Accepts(m, B, D)).IsTrue();
        await Assert.That(Accepts(m, C, D)).IsTrue();
        await Assert.That(Accepts(m, D, D)).IsFalse();
    }

    [Test]
    public async Task Compile_AboveThePositionCeiling_ReportsTheEngineCode()
    {
        var leaves = new AutomatonParticle[CountingAutomatonCompiler.MaxPositions + 1];
        for (var i = 0; i < leaves.Length; i++)
        {
            leaves[i] = El(i + 1);
        }

        var result = Compile(Cho(leaves), out var collector);
        var issues = collector.ToResult().Issues;

        await Assert.That(result).IsNull();
        await Assert.That(issues).Count().IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(XsdRuleCodes.ContentModelPositionCeilingExceeded);
    }

    [Test]
    public async Task Compile_AboveTheTransitionCeiling_ReportsTheEngineCode()
    {
        // (s1 | ... | s2000)* with s = (a){2,3}: a position that leaves a counted member carries its own list, 4 million pairs.
        var leaves = new AutomatonParticle[2000];
        for (var i = 0; i < leaves.Length; i++)
        {
            leaves[i] = Seq(2, 3, El(i + 1));
        }

        var result = Compile(Cho(0, Unbounded, leaves), out var collector);
        var issues = collector.ToResult().Issues;

        await Assert.That(result).IsNull();
        await Assert.That(issues[0].Code).IsEqualTo(XsdRuleCodes.ContentModelTransitionCeilingExceeded);
    }

    // (s1 | ... | s1000)* with s = (a){2,3}: every position carries its own list, one million of the 1,048,576 transitions.
    private static AutomatonParticle NearlyFullCounted(int firstId)
    {
        var alternatives = new AutomatonParticle[1_000];
        for (var i = 0; i < alternatives.Length; i++)
        {
            alternatives[i] = Seq(2, 3, El(firstId + i));
        }

        return Cho(0, Unbounded, alternatives);
    }

    private static AutomatonParticle[] Elements(int firstId, int count)
    {
        var leaves = new AutomatonParticle[count];
        for (var i = 0; i < count; i++)
        {
            leaves[i] = El(firstId + i);
        }

        return leaves;
    }

    [Test]
    public async Task Compile_PrivateSequenceListsAboveTheCeiling_ReportTheEngineCode()
    {
        var root = Seq(NearlyFullCounted(1), Cho(Elements(2_000, 100)));

        var result = Compile(root, out var collector);

        await Assert.That(result).IsNull();
        await Assert
            .That(collector.ToResult().Issues[0].Code)
            .IsEqualTo(XsdRuleCodes.ContentModelTransitionCeilingExceeded);
    }

    [Test]
    public async Task Compile_SharedIterationAboveTheCeiling_ReportsTheEngineCode()
    {
        var root = Seq(NearlyFullCounted(1), Cho(0, Unbounded, Elements(2_000, 60_000)));

        var result = Compile(root, out var collector);

        await Assert.That(result).IsNull();
        await Assert
            .That(collector.ToResult().Issues[0].Code)
            .IsEqualTo(XsdRuleCodes.ContentModelTransitionCeilingExceeded);
    }

    [Test]
    public async Task Compile_SharedSequenceChainAboveTheCeiling_ReportsTheEngineCode()
    {
        var root = Seq(El(1_999), Cho(Elements(2_000, 60_000)), NearlyFullCounted(1));

        var result = Compile(root, out var collector);

        await Assert.That(result).IsNull();
        await Assert
            .That(collector.ToResult().Issues[0].Code)
            .IsEqualTo(XsdRuleCodes.ContentModelTransitionCeilingExceeded);
    }

    [Test]
    public async Task FlatChoiceWithManyAlternatives_UnderUnboundedMaxOccurs_IsLinear()
    {
        var leaves = new AutomatonParticle[1_024];
        for (var i = 0; i < leaves.Length; i++)
        {
            leaves[i] = El(i + 1);
        }

        var m = Compile(Cho(1, Unbounded, leaves));

        // One stored transition per alternative for the start state and one list shared by all positions.
        await Assert.That(m.TransitionCount).IsEqualTo(2 * leaves.Length);
        await Assert.That(Accepts(m)).IsFalse();
        await Assert.That(Accepts(m, 1)).IsTrue();
        await Assert.That(Accepts(m, 1_024, 1, 512, 1_024)).IsTrue();
        await Assert.That(Accepts(m, 1, 1_025)).IsFalse();
        await Assert.That(Accepts(m, 7, 1_024, 7)).IsTrue();
    }

    [Test]
    public async Task LongRunOfOptionalElements_IsLinear()
    {
        var members = new AutomatonParticle[1_450];
        for (var i = 0; i < members.Length; i++)
        {
            members[i] = El(i + 1, 0, 1);
        }

        var m = Compile(Seq(members));

        // The start state lists every member and the list of a member is the tail of the list of the member before it.
        await Assert.That(m.TransitionCount).IsEqualTo((2 * members.Length) - 1);
        await Assert.That(Accepts(m)).IsTrue();
        await Assert.That(Accepts(m, 1, 2, 1_450)).IsTrue();
        await Assert.That(Accepts(m, 700, 1_449)).IsTrue();
        await Assert.That(Accepts(m, 1_450)).IsTrue();
        await Assert.That(Accepts(m, 2, 1)).IsFalse();
        await Assert.That(Accepts(m, 5, 5)).IsFalse();
        await Assert.That(Accepts(m, 1_451)).IsFalse();
    }

    [Test]
    public async Task FlatChoiceWithManyAlternatives_MatchesWildcardsAfterTheElements()
    {
        var any = new FakeWildcard([], XsdProcessContents.Lax, "urn:x");
        var leaves = new AutomatonParticle[1_024];
        for (var i = 0; i < leaves.Length - 1; i++)
        {
            leaves[i] = El(i + 1);
        }

        leaves[^1] = AutomatonParticle.Wildcard(1, 1, any);
        var run = Compile(Cho(1, Unbounded, leaves)).CreateRun();

        var element = run.TryStep(3, new XPathQName("", "e3"), out var matchedElement);
        var wildcard = run.TryStep(-1, new XPathQName("urn:x", "other"), out var matchedWildcard);
        var refused = run.TryStep(-1, new XPathQName("urn:y", "other"), out _);

        await Assert.That(element).IsTrue();
        await Assert.That(matchedElement.IsWildcard).IsFalse();
        await Assert.That(wildcard).IsTrue();
        await Assert.That(matchedWildcard.IsWildcard).IsTrue();
        await Assert.That(refused).IsFalse();
    }

    [Test]
    public async Task OptionalRun_WithACountedMemberInside_KeepsTheExitsOfThatMember()
    {
        // (a?, (b){2,3}, c?, d): the exit of the counted member is on every move that leaves it.
        var m = Compile(Seq(El(A, 0, 1), Seq(2, 3, El(B)), El(C, 0, 1), El(D)));

        await Assert.That(Accepts(m, B, B, D)).IsTrue();
        await Assert.That(Accepts(m, A, B, B, B, C, D)).IsTrue();
        await Assert.That(Accepts(m, A, B, D)).IsFalse();
        await Assert.That(Accepts(m, B, B, B, B, D)).IsFalse();
    }

    [Test]
    public async Task RepeatedChoice_WithACountedAlternative_KeepsTheExitsOfThatAlternative()
    {
        // ((a){2,3} | b)*: leaving a run of a needs two of them, and the loop of b needs none.
        var m = Compile(Cho(0, Unbounded, Seq(2, 3, El(A)), El(B)));

        await Assert.That(Accepts(m, A, A, B, B, A, A, A)).IsTrue();
        await Assert.That(Accepts(m, A, B)).IsFalse();
        await Assert.That(Accepts(m, B, B, B)).IsTrue();
    }

    [Test]
    public async Task ConfigurationCeiling_StopsARunWithoutCorruptingIt()
    {
        // (((a{12,100}){12,100}){12,100}): counts below a minimum are never pruned, so about 13^3 configurations are live.
        var m = Compile(Seq(12, 100, Seq(12, 100, El(A, 12, 100))));
        var run = m.CreateRun();
        var accepted = 0;
        while (accepted < 20_000 && run.TryStep(A, out _))
        {
            accepted++;
        }

        await Assert.That(run.CeilingExceeded).IsTrue();
        await Assert.That(accepted).IsLessThan(20_000);
    }

    [Test]
    public async Task Run_StaleCountersOfLeftCountedSequences_DoNotMultiply()
    {
        // XSTS particlesZ034_a1: (a+){1,100}, b, (a+){1,100} over 2,080 a.
        var m = Compile(Seq(Seq(1, 100, El(A, 1, Unbounded)), El(B), Seq(1, 100, El(A, 1, Unbounded))));
        var ids = new int[2080];
        Array.Fill(ids, A, 0, 1000);
        ids[1000] = B;
        Array.Fill(ids, A, 1001, 1079);

        await Assert.That(Accepts(m, ids)).IsTrue();
    }

    [Test]
    public async Task Run_NestedCountersWithMinimumOne_StayBelowTheConfigurationCeiling()
    {
        // XSTS particlesZ036_c: ((a{1,100000000}){1,100000000} | b)* over 1,540 a and one b.
        var m = Compile(Cho(0, Unbounded, Seq(1, 100_000_000, El(A, 1, 100_000_000)), El(B)));
        var ids = new int[1541];
        Array.Fill(ids, A);
        ids[700] = B;

        await Assert.That(Accepts(m, ids)).IsTrue();
    }

    [Test]
    public async Task Run_CountedChoiceOverAnUnboundedElement_StaysBelowTheConfigurationCeiling()
    {
        // XSTS particlesZ036_b: ((a+){1,100000000} | b){1,100000} over 3,000 a, b, 3,000 a.
        var m = Compile(Cho(1, 100_000, Seq(1, 100_000_000, El(A, 1, Unbounded)), El(B)));
        var ids = new int[6001];
        Array.Fill(ids, A);
        ids[3000] = B;

        await Assert.That(Accepts(m, ids)).IsTrue();
    }

    [Test]
    public async Task Run_PrunedCounterConfigurations_KeepTheMaximumAndTheMinimum()
    {
        // (a{1,3}){2,2}: 1 a is too few, 2 to 6 are fine, 7 are too many.
        var m = Compile(Seq(2, 2, El(A, 1, 3)));

        await Assert.That(Accepts(m, Rep(A, 1))).IsFalse();
        await Assert.That(Accepts(m, Rep(A, 2))).IsTrue();
        await Assert.That(Accepts(m, Rep(A, 6))).IsTrue();
        await Assert.That(Accepts(m, Rep(A, 7))).IsFalse();
    }

    [Test]
    public async Task Reset_RestartsTheRun()
    {
        var m = Compile(Seq(El(A), El(B)));
        var run = m.CreateRun();
        _ = run.TryStep(A, out _);
        _ = run.TryStep(B, out _);

        run.Reset();

        await Assert.That(run.CanEnd()).IsFalse();
        await Assert.That(run.TryStep(A, out _)).IsTrue();
    }

    [Test]
    public async Task EmptyContentModel_AcceptsOnlyEmptyContent()
    {
        var m = Compile(Seq());

        await Assert.That(m.PositionCount).IsEqualTo(0);
        await Assert.That(Accepts(m)).IsTrue();
        await Assert.That(Accepts(m, A)).IsFalse();
    }

    [Test]
    public async Task Particle_InvalidRange_Throws()
    {
        await Assert.That(() => El(A, 3, 2)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => El(A, -1, 2)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => AutomatonParticle.Sequence(1, 1, null!)).Throws<ArgumentNullException>();
        await Assert.That(() => AutomatonParticle.Sequence(1, 1, El(A, 1, 1), null!)).Throws<ArgumentNullException>();
        await Assert.That(() => AutomatonParticle.Choice(1, 1, null!, El(A, 1, 1))).Throws<ArgumentNullException>();
    }
}
