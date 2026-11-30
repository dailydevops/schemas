namespace NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Subsumption11;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Derivation.Subsumption11;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.Wildcards.Negation;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Particles10.ParticleKit;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Derivation.Subsumption11.SubsumptionKit;

/// <summary>The names that <c>##defined</c> and <c>##definedSibling</c> refer to are symbols of the comparison.</summary>
public class ContentSubsumptionDefinedTests
{
    private const string Clause1 = "cos-content-act-restrict.1";

    private static Particle Keyword(bool defined, bool sibling, long min = 1, long max = 1, int line = 1) =>
        Particle.Create(
            At(line),
            min,
            max,
            NegatedWildcard.Create(
                NameConstraint.Create(true, [], [], defined, sibling),
                XsdProcessContents.Lax,
                At(line)
            )
        );

    [Test]
    public async Task Wildcard_AllowingTheDefinedNames_IsNotSubsumedByOneThatDisallowsThem()
    {
        var global = Declaration("g", global: true);

        var outcome = Check(Keyword(false, false, line: 3), Keyword(true, false), global);

        await Assert.That(outcome.Verdict).IsEqualTo(SubsumptionVerdict.NotSubsumed);
        await Assert.That(outcome.Violation.Clause).IsEqualTo(Clause1);
        await Assert.That(outcome.Violation.Location.Line).IsEqualTo(3);
    }

    [Test]
    public async Task Wildcard_DisallowingTheDefinedNames_IsSubsumedByOneThatDoesToo()
    {
        var global = Declaration("g", global: true);

        await Assert
            .That(Check(Keyword(true, false), Keyword(true, false), global).Verdict)
            .IsEqualTo(SubsumptionVerdict.Subsumed);
        await Assert
            .That(Check(Keyword(true, false), Keyword(false, false), global).Verdict)
            .IsEqualTo(SubsumptionVerdict.Subsumed);
    }

    [Test]
    public async Task DefinedNames_InAnotherNamespace_AreToldApart() =>
        await Assert
            .That(
                Check(
                    Keyword(false, false),
                    Keyword(true, false),
                    Declaration("g", global: true, ns: "urn:elsewhere")
                ).Verdict
            )
            .IsEqualTo(SubsumptionVerdict.NotSubsumed);

    [Test]
    public async Task DefinedNames_AlreadyNamedByAModel_AddNoSymbol() =>
        await Assert
            .That(
                Check(
                    Seq([El("g"), Keyword(true, false)]),
                    Seq([El("g"), Keyword(true, false)]),
                    Declaration("g", global: true)
                ).Verdict
            )
            .IsEqualTo(SubsumptionVerdict.Subsumed);

    [Test]
    public async Task Wildcard_WithoutDeclaredNames_DisallowsNothingForTheKeyword() =>
        await Assert
            .That(Check(Keyword(false, false), Keyword(true, false)).Verdict)
            .IsEqualTo(SubsumptionVerdict.Subsumed);

    [Test]
    public async Task Wildcard_AllowingTheSiblings_IsNotSubsumedByOneThatDisallowsThem()
    {
        var outcome = Check(Seq([El("a"), Keyword(false, false, line: 4)]), Seq([El("a"), Keyword(false, true)]));

        await Assert.That(outcome.Verdict).IsEqualTo(SubsumptionVerdict.NotSubsumed);
        await Assert.That(outcome.Violation.Clause).IsEqualTo(Clause1);
    }

    [Test]
    public async Task Wildcard_DisallowingTheSiblings_IsSubsumedByOneThatDoesToo() =>
        await Assert
            .That(Check(Seq([El("a"), Keyword(false, true)]), Seq([El("a"), Keyword(false, true)])).Verdict)
            .IsEqualTo(SubsumptionVerdict.Subsumed);

    [Test]
    public async Task AllGroup_BindsItsWildcardToo()
    {
        var global = Declaration("g", global: true);
        var restriction = Group(ModelGroupCompositor.All, [Keyword(false, false, min: 0)]);
        var baseParticle = Group(ModelGroupCompositor.All, [Keyword(true, false, min: 0)]);

        await Assert.That(Check(restriction, baseParticle, global).Verdict).IsEqualTo(SubsumptionVerdict.NotSubsumed);
        await Assert.That(Check(baseParticle, baseParticle, global).Verdict).IsEqualTo(SubsumptionVerdict.Subsumed);
    }
}
