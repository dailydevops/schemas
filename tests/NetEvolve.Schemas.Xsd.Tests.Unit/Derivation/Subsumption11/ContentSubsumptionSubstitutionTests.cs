namespace NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Subsumption11;

using NetEvolve.Schemas.Xsd.Derivation.Subsumption11;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.Substitution;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Particles10.ParticleKit;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Subsumption11.SubsumptionKit;

/// <summary>An element declaration that heads a substitution group stands for the group of its members (#1620).</summary>
public class ContentSubsumptionSubstitutionTests
{
    private static SubstitutionGroups Groups(ElementDeclaration head, params ElementDeclaration[] members) =>
        new(new() { [head] = [head, .. members] });

    private static SubsumptionOutcome Check(Particle restriction, Particle baseParticle, SubstitutionGroups? groups)
    {
        var subsumption = Subsumption();
        subsumption.Substitutions = groups;
        return subsumption.Check(restriction, baseParticle);
    }

    [Test]
    public async Task Member_AgainstItsHead_IsSubsumed_WithTheGroups()
    {
        var head = Declaration("a", global: true);
        var member = Declaration("b", global: true);
        var groups = Groups(head, member);

        await Assert.That(Check(Of(member), Of(head), groups).Verdict).IsEqualTo(SubsumptionVerdict.Subsumed);
        await Assert.That(Check(Of(member), Of(head), null).Verdict).IsEqualTo(SubsumptionVerdict.NotSubsumed);
    }

    [Test]
    public async Task Head_AgainstAMember_IsNotSubsumed()
    {
        var head = Declaration("a", global: true);
        var member = Declaration("b", global: true);

        await Assert
            .That(Check(Of(head), Of(member), Groups(head, member)).Verdict)
            .IsEqualTo(SubsumptionVerdict.NotSubsumed);
    }

    [Test]
    public async Task MembersInASequence_AgainstTheHeadsInAGroup_AreSubsumed()
    {
        var abstractHead = Declaration("aba", global: true);
        var a = Declaration("a", global: true);
        var d = Declaration("d", global: true);
        var groups = Groups(abstractHead, a);
        var restriction = Seq([Seq([Of(a)], 0, 1), Of(d)]);
        var baseParticle = Seq([Cho([Of(abstractHead)], 0, Unbounded), Of(d, 0, 1)]);

        await Assert.That(Check(restriction, baseParticle, groups).Verdict).IsEqualTo(SubsumptionVerdict.Subsumed);
    }

    [Test]
    public async Task AllGroup_OfMembers_AgainstAMemberOfTheHead_IsSubsumed()
    {
        var head = Declaration("a", global: true);
        var first = Declaration("a1", global: true);
        var second = Declaration("a2", global: true);
        var groups = Groups(head, first, second);
        var restriction = All([Of(first, 6, 8), Of(second, 6, 8)]);
        var baseParticle = All([Of(head, 10, 20), El("b", 0, 5), El("c", 0, Unbounded)]);

        await Assert.That(Check(restriction, baseParticle, groups).Verdict).IsEqualTo(SubsumptionVerdict.Subsumed);
        await Assert.That(Check(restriction, baseParticle, null).Verdict).IsEqualTo(SubsumptionVerdict.NotSubsumed);
    }

    [Test]
    public async Task Group_ThatExceedsTheCeiling_FallsBackToTheHeadAlone()
    {
        var head = Declaration("a", global: true);
        var members = Enumerable
            .Range(0, SubsumptionSide.MaxPositions + 1)
            .Select(i => Declaration("m" + i, global: true))
            .ToArray();

        await Assert
            .That(Check(Of(head), Of(head), Groups(head, members)).Verdict)
            .IsEqualTo(SubsumptionVerdict.Subsumed);
    }
}
