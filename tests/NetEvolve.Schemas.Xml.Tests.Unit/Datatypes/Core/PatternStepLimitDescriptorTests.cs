namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Core;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;
using NetEvolve.Schemas.Xml.Datatypes.Strings;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Core.Fakes;

public class PatternStepLimitDescriptorTests
{
    private static readonly string Pathological = new('a', 10_000);

    private static AtomicDescriptor<XsdString> Restricted(params string[] patterns)
    {
        var created = PatternFacet.TryCreate(
            patterns,
            XsdVersion.V11,
            RegexStepLimits.Default.WithMaxNfaSteps(5_000),
            out var facet,
            out _
        );
        if (!created)
        {
            throw new InvalidOperationException("The test pattern is invalid.");
        }

        return new AtomicDescriptor<XsdString>(
            "t",
            (AtomicDescriptor<XsdString>)BuiltInDatatypes.For(XsdVersion.V11).Get("token"),
            null,
            [facet!]
        );
    }

    [Test]
    public async Task DatatypeError_PatternStepLimit_IsDt0015()
    {
        var code = Enum.Parse<DatatypeError>("PatternStepLimit");

        await Assert.That((int)code).IsEqualTo(15);
    }

    [Test]
    public async Task Atomic_StepLimit_ReportsTheCodeBesideThePatternFacet()
    {
        var result = Restricted("(a*)*b").Validate(Pathological.AsSpan());

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.PatternStepLimit);
        await Assert.That(result.FailedFacet).IsEqualTo(FacetKind.Pattern);
    }

    [Test]
    public async Task Atomic_PlainMismatch_HasNoCode()
    {
        var result = Restricted("[0-9]+").Validate("abc".AsSpan());

        await Assert.That(result.Error).IsEqualTo(DatatypeError.None);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.None);
        await Assert.That(result.FailedFacet).IsEqualTo(FacetKind.Pattern);
    }

    [Test]
    public async Task Atomic_Match_IsValid() =>
        await Assert.That(Restricted("a+").Validate("aaa".AsSpan()).IsValid).IsTrue();

    [Test]
    public async Task Atomic_Parse_StillReportsAFacetViolation()
    {
        var result = Restricted("(a*)*b").Parse(Pathological.AsSpan());

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.FacetViolation);
    }

    [Test]
    public async Task Atomic_FacetWithoutDiagnostic_KeepsTheFailedFacetOnly()
    {
        var restricted = new AtomicDescriptor<int>(
            "d",
            new AtomicDescriptor<int>("digits", XsdVersion.V11, new FakeDigitsMapping()),
            null,
            [new FakeMaxInclusiveFacet(9)]
        );

        var result = restricted.Validate("50".AsSpan());

        await Assert.That(result.Error).IsEqualTo(DatatypeError.None);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.None);
    }

    [Test]
    public async Task List_StepLimit_ReportsTheCodeInAdditionToInvalidListItem()
    {
        var list = new ListDescriptor("l", Restricted("x", "(a*)*b"));

        var result = list.Validate(($"x {Pathological}").AsSpan(), out var itemIndex);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidListItem);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.PatternStepLimit);
        await Assert.That(result.FailedFacet).IsEqualTo(FacetKind.Pattern);
        await Assert.That(itemIndex).IsEqualTo(1);
    }

    [Test]
    public async Task List_PlainMismatch_HasNoDiagnostic()
    {
        var list = new ListDescriptor("l", Restricted("[0-9]+"));

        var result = list.Validate("abc".AsSpan());

        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidListItem);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.None);
    }

    [Test]
    public async Task Union_StepLimit_ReportsTheCodeAndMemberIndexInAdditionToNoUnionMember()
    {
        var union = new UnionDescriptor("u", [Restricted("[0-9]+"), Restricted("(a*)*b")]);

        var result = union.Validate(Pathological.AsSpan(), out var memberIndex);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.NoUnionMember);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.PatternStepLimit);
        await Assert.That(memberIndex).IsEqualTo(1);
        await Assert.That(union.Validate(Pathological.AsSpan()).Diagnostic).IsEqualTo(DatatypeError.PatternStepLimit);
    }

    [Test]
    public async Task Union_PlainMismatch_HasNoDiagnostic()
    {
        var union = new UnionDescriptor("u", [Restricted("[0-9]+")]);

        var result = union.Validate("abc".AsSpan(), out var memberIndex);

        await Assert.That(result.Error).IsEqualTo(DatatypeError.NoUnionMember);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.None);
        await Assert.That(memberIndex).IsEqualTo(-1);
    }

    [Test]
    public async Task Union_AcceptingMember_IsValid()
    {
        var union = new UnionDescriptor("u", [Restricted("(a*)*b"), Restricted("a+")]);

        var result = union.Validate("aaa".AsSpan(), out var memberIndex);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(memberIndex).IsEqualTo(-1);
    }

    [Test]
    public async Task ListOfUnion_CarriesTheNestedDiagnostic()
    {
        var union = new UnionDescriptor("u", [Restricted("(a*)*b")]);
        var list = new ListDescriptor("l", union);

        var result = list.Validate(Pathological.AsSpan());

        await Assert.That(result.Error).IsEqualTo(DatatypeError.InvalidListItem);
        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.PatternStepLimit);
    }

    [Test]
    public async Task Invalid_WithADiagnostic_CarriesIt()
    {
        var result = ValidationResult.Invalid(
            DatatypeError.NoUnionMember,
            FacetKind.None,
            0,
            DatatypeError.PatternStepLimit
        );

        await Assert.That(result.Diagnostic).IsEqualTo(DatatypeError.PatternStepLimit);
        await Assert.That(ValidationResult.Valid.Diagnostic).IsEqualTo(DatatypeError.None);
    }
}
