namespace NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Subsumption11;

using NetEvolve.Schemas.Xsd.Derivation.Subsumption11;

/// <summary>The exact zones of counters that are not run in step: values <c>start + t * step</c>, and the points they are found from.</summary>
public class ProgressionZoneTests
{
    private static CounterZone Point(params long[] values) => CounterZone.Point(values);

    // Counter 1 adds one and counter 2 adds two per step, starting at (1, 1): (1,1) (2,3) (3,5) ... (6,11).
    private static CounterZone Line() => CounterZone.Progression([1, 1], [1, 2], 5);

    [Test]
    public async Task Progression_HoldsExactlyItsValues()
    {
        var zone = Line();

        await Assert.That(zone.Variables).IsEqualTo(2);
        await Assert.That(zone.Contains([4, 7])).IsTrue();
        await Assert.That(zone.Contains([4, 8])).IsFalse();
        await Assert.That(zone.Contains([7, 13])).IsFalse();
        await Assert.That(zone.Contains([0, -1])).IsFalse();
        await Assert.That(zone.Minimum(2)).IsEqualTo(1);
        await Assert.That(zone.Maximum(2)).IsEqualTo(11);
        await Assert.That(zone.TryPoint(out _)).IsFalse();
    }

    [Test]
    public async Task Progression_WithoutAStepOrALength_IsAPoint()
    {
        await Assert.That(CounterZone.Progression([3, 4], [0, 0], 9).TryPoint(out var values)).IsTrue();
        await Assert.That(values).IsEquivalentTo(new long[] { 3, 4 });
        await Assert.That(CounterZone.Progression([3, 4], [1, 1], 0).TryPoint(out _)).IsTrue();
    }

    [Test]
    public async Task Progression_WithBadArguments_Throws()
    {
        await Assert.That(() => CounterZone.Progression(null!, [1], 1)).Throws<ArgumentNullException>();
        await Assert.That(() => CounterZone.Progression([1], null!, 1)).Throws<ArgumentNullException>();
        await Assert.That(() => CounterZone.Progression([1], [1, 1], 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => CounterZone.Progression([1], [1], -1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => CounterZone.Progression([1], [-1], 1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Bounds_CutTheLine_AtWholeSteps()
    {
        // Counter 2 is odd and from one to eleven; at least four means at least five.
        var above = Line().AtLeast(2, 4)!;
        await Assert.That(above.Contains([3, 5])).IsTrue();
        await Assert.That(above.Contains([2, 3])).IsFalse();
        await Assert.That(above.Minimum(2)).IsEqualTo(5);

        var below = Line().AtMost(2, 8)!;
        await Assert.That(below.Maximum(2)).IsEqualTo(7);
        await Assert.That(below.Maximum(1)).IsEqualTo(4);

        await Assert.That(Line().AtLeast(1, 0)).IsNotNull();
        await Assert.That(Line().AtMost(2, 11)).IsNotNull();
        await Assert.That(Line().AtLeast(1, 7)).IsNull();
        await Assert.That(Line().AtMost(1, 0)).IsNull();
        await Assert.That(Line().AtMost(2, 0)).IsNull();
    }

    [Test]
    public async Task Bounds_OnACounterThatStays_KeepOrDropTheWholeLine()
    {
        var zone = CounterZone.Progression([1, 5], [1, 0], 3);

        await Assert.That(zone.AtLeast(2, 5)).IsNotNull();
        await Assert.That(zone.AtLeast(2, 6)).IsNull();
        await Assert.That(zone.AtMost(2, 5)).IsNotNull();
        await Assert.That(zone.AtMost(2, 4)).IsNull();
        await Assert.That(zone.AtLeast(1, 4)!.TryPoint(out var values)).IsTrue();
        await Assert.That(values).IsEquivalentTo(new long[] { 4, 5 });
    }

    [Test]
    public async Task Assign_AndIncrement_KeepTheLineExact()
    {
        var assigned = Line().Assign(2, 1);
        await Assert.That(assigned.Contains([4, 1])).IsTrue();
        await Assert.That(assigned.Contains([4, 7])).IsFalse();

        var incremented = Line().Increment(2);
        await Assert.That(incremented.Contains([4, 8])).IsTrue();
        await Assert.That(incremented.Contains([4, 7])).IsFalse();

        // Both counters set: nothing moves any more.
        await Assert.That(assigned.Assign(1, 2).TryPoint(out _)).IsTrue();
    }

    [Test]
    public async Task Subset_OfProgressions_NeedsTheSameLine()
    {
        var line = Line();

        await Assert.That(line.AtMost(1, 3)!.IsSubsetOf(line)).IsTrue();
        await Assert.That(line.AtLeast(1, 3)!.IsSubsetOf(line)).IsTrue();
        await Assert.That(line.IsSubsetOf(line.AtMost(1, 3)!)).IsFalse();
        await Assert.That(line.IsSubsetOf(CounterZone.Progression([1, 2], [1, 2], 5))).IsFalse();
        await Assert.That(line.IsSubsetOf(CounterZone.Progression([1, 1], [1, 1], 5))).IsFalse();
        await Assert.That(Point(3, 5).IsSubsetOf(line)).IsTrue();
        await Assert.That(Point(3, 6).IsSubsetOf(line)).IsFalse();
        await Assert.That(Point(3, 5).Hull(Point(4, 7)).IsSubsetOf(line)).IsFalse();
    }

    [Test]
    public async Task Subset_OfAProgression_InADifferenceBound_NeedsBothEnds()
    {
        var box = Point(1, 1).Hull(Point(6, 11));

        await Assert.That(Line().IsSubsetOf(box)).IsTrue();
        await Assert.That(Line().IsSubsetOf(Point(1, 1).Hull(Point(5, 11)))).IsFalse();
        await Assert.That(Line().IsSubsetOf(Point(2, 1).Hull(Point(6, 11)))).IsFalse();
    }

    [Test]
    public async Task Hull_AndWiden_OfAProgression_UseItsEnds()
    {
        var hull = Line().Hull(Point(0, 0));
        await Assert.That(hull.Contains([0, 0])).IsTrue();
        await Assert.That(hull.Contains([6, 11])).IsTrue();
        await Assert.That(hull.Contains([7, 11])).IsFalse();

        var other = Point(1, 1).Hull(Line());
        await Assert.That(other.Maximum(2)).IsEqualTo(11);

        var widened = Point(1, 1).Widen(Line(), [20, 40]);
        await Assert.That(widened.Contains([6, 11])).IsTrue();
        await Assert.That(widened.Contains([20, 40])).IsTrue();
    }

    [Test]
    public async Task Accelerate_OfPointsThatCountInTurn_FindsOneLinePerPhase()
    {
        // The two counters of (a{2,2}){1,n} against a{2,m}: counter 1 counts the groups, counter 2 the a inside, counter 3 the a.
        var points = new List<CounterZone>();
        for (var i = 0; i < 70; i++)
        {
            points.Add(Point((i / 2) + 1, (i % 2) + 1, i + 1));
        }

        var found = CounterZone.Accelerate(points, [1_000_000_000, 2, 2_000_000_000], 8)!;

        await Assert.That(found.Count).IsEqualTo(2);
        await Assert.That(found[0].Contains([1_000_000_000, 1, 1_999_999_999])).IsTrue();
        await Assert.That(found[0].Contains([1_000_000_000, 1, 1_999_999_998])).IsFalse();
        await Assert.That(found[1].Contains([1_000_000_000, 2, 2_000_000_000])).IsTrue();
        await Assert.That(found[1].Contains([1_000_000_001, 2, 2_000_000_002])).IsFalse();
        await Assert.That(found[0].Contains([5, 1, 9])).IsTrue();
        await Assert.That(found[0].Contains([5, 1, 10])).IsFalse();
    }

    [Test]
    public async Task Accelerate_OfPointsThatDoNotRepeat_FindsNothing()
    {
        long[] caps = [100, 100];

        await Assert.That(CounterZone.Accelerate([Point(0, 0), Point(1, 0)], caps, 8)).IsNull();

        // Not a point.
        await Assert
            .That(CounterZone.Accelerate([Point(0, 0), Point(1, 0).Hull(Point(2, 0)), Point(3, 0)], caps, 8))
            .IsNull();

        // A step that changes within a phase, and one that goes back.
        await Assert
            .That(CounterZone.Accelerate([Point(0, 0), Point(1, 0), Point(3, 0), Point(4, 0), Point(7, 0)], caps, 1))
            .IsNull();
        await Assert
            .That(CounterZone.Accelerate([Point(5, 0), Point(4, 0), Point(3, 0), Point(2, 0)], caps, 1))
            .IsNull();

        // A line that the largest values cannot hold.
        await Assert
            .That(CounterZone.Accelerate([Point(0, 0), Point(5, 0), Point(10, 0), Point(15, 0)], [12, 0], 1))
            .IsNull();
    }

    [Test]
    public async Task Accelerate_WithBadArguments_Throws()
    {
        await Assert.That(() => CounterZone.Accelerate(null!, [1], 8)).Throws<ArgumentNullException>();
        await Assert.That(() => CounterZone.Accelerate([], null!, 8)).Throws<ArgumentNullException>();
    }
}
