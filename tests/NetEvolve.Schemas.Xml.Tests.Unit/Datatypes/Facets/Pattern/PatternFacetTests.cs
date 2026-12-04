namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Facets.Pattern;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;
using NetEvolve.Schemas.Xml.Datatypes.Strings;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Parsing;

public class PatternFacetTests
{
    private const int Warmups = 50;

    [Test]
    [Arguments("123", true)]
    [Arguments("abc", true)]
    [Arguments("1a", false)]
    [Arguments("", false)]
    public async Task TwoPatternsInOneStep_AreAlternatives(string lexical, bool expected)
    {
        var facet = Create("[0-9]+", "[a-z]+");

        await Assert.That(facet.IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);
    }

    [Test]
    public async Task Facet_ExposesKindAndPatterns()
    {
        var facet = Create("[0-9]+", "[a-z]+");

        await Assert.That(facet.Kind).IsEqualTo(FacetKind.Pattern);
        await Assert.That(facet.Patterns.Count).IsEqualTo(2);
        await Assert.That(facet.Patterns[0]).IsEqualTo("[0-9]+");
        await Assert.That(facet.Patterns[1]).IsEqualTo("[a-z]+");
    }

    [Test]
    public async Task Pattern_MatchesTheWholeLexicalForm() =>
        await Assert.That(Create("[a-z]+").IsSatisfiedBy("abc1".AsSpan())).IsFalse();

    [Test]
    [Arguments("^abc$", true)]
    [Arguments("abc", false)]
    public async Task CaretAndDollarOutsideAClass_AreLiteralCharacters(string lexical, bool expected) =>
        await Assert.That(Create("^abc$").IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);

    [Test]
    public async Task PatternsOfEveryDerivationStep_AllApply()
    {
        var token = (AtomicDescriptor<XsdString>)BuiltInDatatypes.For(XsdVersion.V11).Get("token");
        var baseStep = new AtomicDescriptor<XsdString>("threeChars", token, null, [Create("[0-9a-c]{3}")]);
        var derivedStep = new AtomicDescriptor<XsdString>("letters", baseStep, null, [Create("[a-c]+")]);

        await Assert.That(derivedStep.Validate("abc".AsSpan()).IsValid).IsTrue();

        // Matches only the derived step's pattern.
        var onlyDerived = derivedStep.Validate("ab".AsSpan());
        await Assert.That(onlyDerived.IsValid).IsFalse();
        await Assert.That(onlyDerived.FailedFacet).IsEqualTo(FacetKind.Pattern);

        // Matches only the base step's pattern.
        var onlyBase = derivedStep.Validate("123".AsSpan());
        await Assert.That(onlyBase.IsValid).IsFalse();
        await Assert.That(onlyBase.FailedFacet).IsEqualTo(FacetKind.Pattern);
    }

    [Test]
    public async Task Pattern_IsAppliedToTheWhitespaceNormalizedLexicalForm()
    {
        var builtIns = BuiltInDatatypes.For(XsdVersion.V11);
        var facets = new IFacet[] { Create("a b") };
        var token = new AtomicDescriptor<XsdString>(
            "t",
            (AtomicDescriptor<XsdString>)builtIns.Get("token"),
            null,
            facets
        );
        var preserved = new AtomicDescriptor<XsdString>(
            "p",
            (AtomicDescriptor<XsdString>)builtIns.Get("string"),
            null,
            facets
        );

        // Collapse turns the tab, the line feed, and the runs of spaces into one space before the pattern runs.
        await Assert.That(token.Validate("  a \t\n  b  ".AsSpan()).IsValid).IsTrue();
        await Assert.That(preserved.Validate("  a \t\n  b  ".AsSpan()).IsValid).IsFalse();
        await Assert.That(preserved.Validate("a b".AsSpan()).IsValid).IsTrue();
    }

    [Test]
    public async Task PathologicalPattern_ReturnsTheStepLimitDiagnostic_NotAnExceptionOrATimeout()
    {
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(5_000);
        var facet = Create(limits, "(a*)*b");
        var input = new string('a', 10_000);

        var satisfied = facet.Match(input.AsSpan(), out var diagnostic);

        await Assert.That(satisfied).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.StepLimitExceeded);
        await Assert.That(diagnostic.Pattern).IsEqualTo("(a*)*b");
        await Assert.That(diagnostic.PatternIndex).IsEqualTo(0);
        await Assert.That(facet.IsSatisfiedBy(input.AsSpan())).IsFalse();
    }

    [Test]
    public async Task StepLimit_OnADescriptor_IsAFailedPatternFacet()
    {
        var facet = Create(RegexStepLimits.Default.WithMaxNfaSteps(5_000), "(a*)*b");
        var restricted = new AtomicDescriptor<XsdString>(
            "t",
            (AtomicDescriptor<XsdString>)BuiltInDatatypes.For(XsdVersion.V11).Get("token"),
            null,
            [facet]
        );

        var result = restricted.Validate(new string('a', 10_000).AsSpan());

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.FailedFacet).IsEqualTo(FacetKind.Pattern);
    }

    [Test]
    public async Task StepLimit_OfOnePattern_DoesNotHideAMatchOfAnother()
    {
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(5_000);
        var input = new string('a', 1_000);

        // On 1,000 characters "a+" takes about 4,000 steps and "(a*)*b" about 6,000: the second pattern matches within the
        // ceiling, and the order of the patterns does not change the answer.
        var abortFirst = Create(limits, "(a*)*b", "a+");
        var abortLast = Create(limits, "a+", "(a*)*b");

        await Assert.That(abortFirst.Match(input.AsSpan(), out var first)).IsTrue();
        await Assert.That(first.Code).IsEqualTo(PatternDiagnosticCode.None);
        await Assert.That(abortLast.Match(input.AsSpan(), out var last)).IsTrue();
        await Assert.That(last.Code).IsEqualTo(PatternDiagnosticCode.None);
    }

    [Test]
    public async Task StepLimit_NamesTheFirstPatternThatReachedTheCeiling()
    {
        var limits = RegexStepLimits.Default.WithMaxNfaSteps(5_000);
        var facet = Create(limits, "b+", "(a*)*b");

        var satisfied = facet.Match(new string('a', 10_000).AsSpan(), out var diagnostic);

        await Assert.That(satisfied).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.StepLimitExceeded);
        await Assert.That(diagnostic.Pattern).IsEqualTo("(a*)*b");
        await Assert.That(diagnostic.PatternIndex).IsEqualTo(1);
    }

    [Test]
    public async Task Mismatch_BelowTheCeiling_HasNoDiagnostic()
    {
        var facet = Create("[0-9]+");

        var satisfied = facet.Match("abc".AsSpan(), out var diagnostic);

        await Assert.That(satisfied).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.None);
    }

    [Test]
    [Arguments("a)", RegexError.Unbalanced, 1)]
    [Arguments("a|*", RegexError.InvalidQuantifier, 2)]
    public async Task InvalidPattern_IsACodedDiagnosticWithThePositionAndThePatternText(
        string pattern,
        RegexError error,
        int position
    )
    {
        var created = PatternFacet.TryCreate(
            ["[0-9]+", pattern],
            XsdVersion.V11,
            null,
            out var facet,
            out var diagnostic
        );

        await Assert.That(created).IsFalse();
        await Assert.That(facet).IsNull();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.InvalidPattern);
        await Assert.That(diagnostic.Pattern).IsEqualTo(pattern);
        await Assert.That(diagnostic.PatternIndex).IsEqualTo(1);
        await Assert.That(diagnostic.RegexError).IsEqualTo(error);
        await Assert.That(diagnostic.Position).IsEqualTo(position);
    }

    [Test]
    public async Task PatternBeyondTheProgramSizeCap_IsACodedDiagnostic()
    {
        var created = PatternFacet.TryCreate(
            ["(a{1,40000}b{1,40000}){2,9}"],
            XsdVersion.V11,
            null,
            out _,
            out var diagnostic
        );

        await Assert.That(created).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.InvalidPattern);
        await Assert.That(diagnostic.RegexError).IsEqualTo(RegexError.LimitExceeded);
        await Assert.That(diagnostic.Pattern).IsEqualTo("(a{1,40000}b{1,40000}){2,9}");
    }

    [Test]
    public async Task ValidPatterns_GiveNoDiagnostic()
    {
        var created = PatternFacet.TryCreate(["[0-9]+", ""], XsdVersion.V10, null, out var facet, out var diagnostic);

        await Assert.That(created).IsTrue();
        await Assert.That(facet).IsNotNull();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.None);
        await Assert.That(facet!.IsSatisfiedBy(ReadOnlySpan<char>.Empty)).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task NameEscapes_UseTheFifthEditionInBothVersions(XsdVersion version)
    {
        // U+0132 is a name start character in the Fifth Edition only; the name datatypes split by version, the regex escapes do not.
        var created = PatternFacet.TryCreate([@"\i"], version, null, out var facet, out _);

        await Assert.That(created).IsTrue();
        await Assert.That(facet!.IsSatisfiedBy("Ĳ".AsSpan())).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10, @"\i", "Ĳ", true)]
    [Arguments(XsdVersion.V10, @"\i", "͆", false)]
    [Arguments(XsdVersion.V10, @"\i", "𐀀", true)]
    [Arguments(XsdVersion.V10, @"\c", "Ĳ", true)]
    [Arguments(XsdVersion.V10, @"\c", "͆", true)]
    [Arguments(XsdVersion.V10, @"\c", "𐀀", true)]
    [Arguments(XsdVersion.V10, @"\I", "Ĳ", false)]
    [Arguments(XsdVersion.V10, @"\I", "͆", true)]
    [Arguments(XsdVersion.V10, @"\I", "𐀀", false)]
    [Arguments(XsdVersion.V10, @"\C", "Ĳ", false)]
    [Arguments(XsdVersion.V10, @"\C", "͆", false)]
    [Arguments(XsdVersion.V10, @"\C", "𐀀", false)]
    [Arguments(XsdVersion.V11, @"\i", "Ĳ", true)]
    [Arguments(XsdVersion.V11, @"\i", "͆", false)]
    [Arguments(XsdVersion.V11, @"\i", "𐀀", true)]
    [Arguments(XsdVersion.V11, @"\c", "Ĳ", true)]
    [Arguments(XsdVersion.V11, @"\c", "͆", true)]
    [Arguments(XsdVersion.V11, @"\c", "𐀀", true)]
    [Arguments(XsdVersion.V11, @"\I", "Ĳ", false)]
    [Arguments(XsdVersion.V11, @"\I", "͆", true)]
    [Arguments(XsdVersion.V11, @"\I", "𐀀", false)]
    [Arguments(XsdVersion.V11, @"\C", "Ĳ", false)]
    [Arguments(XsdVersion.V11, @"\C", "͆", false)]
    [Arguments(XsdVersion.V11, @"\C", "𐀀", false)]
    public async Task NameEscapes_MatchTheFifthEditionClasses(
        XsdVersion version,
        string pattern,
        string text,
        bool expected
    )
    {
        var created = PatternFacet.TryCreate([pattern], version, null, out var facet, out _);

        await Assert.That(created).IsTrue();
        await Assert.That(facet!.IsSatisfiedBy(text.AsSpan())).IsEqualTo(expected);
    }

    [Test]
    public async Task TryCreate_WithoutPatterns_IsRejected() =>
        await Assert
            .That(() => PatternFacet.TryCreate([], XsdVersion.V11, null, out _, out _))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task TryCreate_WithNullPatterns_IsRejected() =>
        await Assert
            .That(() => PatternFacet.TryCreate(null!, XsdVersion.V11, null, out _, out _))
            .Throws<ArgumentNullException>();

    [Test]
    public async Task TryCreate_WithANullPattern_IsRejected() =>
        await Assert
            .That(() => PatternFacet.TryCreate(["a", null!], XsdVersion.V11, null, out _, out _))
            .Throws<ArgumentNullException>();

    [Test]
    [Arguments("abc123", "[a-z]+[0-9]+")]
    [Arguments("DE89370400440532013000", "[A-Z]{2}[0-9]{2}[A-Z0-9]{1,30}")]
    [Arguments("x", "[a-z]|[0-9]")]
    public async Task Validate_OnACompiledPatternFacet_AllocatesNothing(string lexical, string pattern)
    {
        var facet = Create(pattern, "[0-9]+");
        var satisfied = facet.IsSatisfiedBy(lexical.AsSpan());

        AllocationAssert.NoAllocation(() => _ = facet.IsSatisfiedBy(lexical.AsSpan()), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = facet.Match(lexical.AsSpan(), out _), warmups: Warmups);

        await Assert.That(satisfied).IsTrue();
    }

    [Test]
    public async Task StepLimit_AllocatesNothing()
    {
        var facet = Create(RegexStepLimits.Default.WithMaxNfaSteps(1_000), "(a*)*b");
        var input = new string('a', 500);

        AllocationAssert.NoAllocation(() => _ = facet.Match(input.AsSpan(), out _), warmups: Warmups);

        await Assert.That(facet.Match(input.AsSpan(), out var diagnostic)).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.StepLimitExceeded);
    }

    [Test]
    [Arguments(XsdVersion.V10, @"\p{Lu}", "Ƞ", false)]
    [Arguments(XsdVersion.V11, @"\p{Lu}", "Ƞ", true)]
    [Arguments(XsdVersion.V10, @"\P{Lu}", "Ƞ", true)]
    [Arguments(XsdVersion.V10, @"\p{Lu}", "A", true)]
    [Arguments(XsdVersion.V10, @"\p{IsGothic}", "\U00010330", true)]
    [Arguments(XsdVersion.V10, @"\p{IsGreek}", "α", true)]
    [Arguments(XsdVersion.V10, @"\p{IsPrivateUse}", "", true)]
    public async Task UnicodeEscapes_FollowTheTablesOfTheXsdVersion(
        XsdVersion version,
        string pattern,
        string lexical,
        bool expected
    )
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(lexical);
        var created = PatternFacet.TryCreate([pattern], version, null, out var facet, out _);

        await Assert.That(created).IsTrue();
        await Assert.That(facet!.IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);
    }

    [Test]
    [Arguments(XsdVersion.V10, @"\p{IsTagalog}", false)]
    [Arguments(XsdVersion.V11, @"\p{IsTagalog}", true)]
    [Arguments(XsdVersion.V10, @"\p{IsCyrillicSupplementary}", false)]
    [Arguments(XsdVersion.V11, @"\p{IsCyrillicSupplementary}", true)]
    [Arguments(XsdVersion.V10, @"\p{IsGreekandCoptic}", false)]
    [Arguments(XsdVersion.V11, @"\p{IsGreekandCoptic}", true)]
    public async Task BlockEscapes_UnknownInTheUnicodeOfTheVersion_AreInvalidPatterns(
        XsdVersion version,
        string pattern,
        bool expectedValid
    )
    {
        ArgumentNullException.ThrowIfNull(pattern);

        await Assert.That(PatternFacet.TryCreate([pattern], version, null, out _, out _)).IsEqualTo(expectedValid);
    }

    // XSD 1.1 lets a hyphen stand between members of a class; XSD 1.0 allows it first or last only.
    [Test]
    [Arguments(XsdVersion.V10, "[a-d-b-c]", false)]
    [Arguments(XsdVersion.V11, "[a-d-b-c]", true)]
    [Arguments(XsdVersion.V10, "[a-z-+]", false)]
    [Arguments(XsdVersion.V11, "[a-z-+]", true)]
    [Arguments(XsdVersion.V10, "[^a-d-b-c]", false)]
    [Arguments(XsdVersion.V11, "[^a-d-b-c]", true)]
    [Arguments(XsdVersion.V11, "[a-a-x-x]+", true)]
    [Arguments(XsdVersion.V11, "[a-c-1-4x-z-7-9]*", true)]
    [Arguments(XsdVersion.V11, "[--z]*", false)]
    public async Task MiddleHyphen_IsValidOnlyInXsd11(XsdVersion version, string pattern, bool expectedValid) =>
        await Assert.That(PatternFacet.TryCreate([pattern], version, null, out _, out _)).IsEqualTo(expectedValid);

    // An escaped hyphen is a member or a range end, never the hyphen of the class syntax: only an unescaped hyphen before an
    // unescaped hyphen is invalid.
    [Test]
    [Arguments(XsdVersion.V10, @"[a\--b]", true)]
    [Arguments(XsdVersion.V11, @"[a\--b]", true)]
    [Arguments(XsdVersion.V10, @"[a\-\-b]", true)]
    [Arguments(XsdVersion.V11, @"[a\-\-b]", true)]
    [Arguments(XsdVersion.V10, "[--z]", false)]
    [Arguments(XsdVersion.V11, "[--z]", false)]
    [Arguments(XsdVersion.V10, "[a-]", true)]
    [Arguments(XsdVersion.V11, "[a-]", true)]
    [Arguments(XsdVersion.V10, "[-a]", true)]
    [Arguments(XsdVersion.V11, "[-a]", true)]
    [Arguments(XsdVersion.V10, "[a--b]", false)]
    [Arguments(XsdVersion.V11, "[a--b]", false)]
    [Arguments(XsdVersion.V10, @"[+-\--x]", false)]
    [Arguments(XsdVersion.V11, @"[+-\--x]", true)]
    [Arguments(XsdVersion.V11, @"[+-\---x]", false)]
    public async Task EscapedHyphen_IsNotTheHyphenOfTheClassSyntax(
        XsdVersion version,
        string pattern,
        bool expectedValid
    ) => await Assert.That(PatternFacet.TryCreate([pattern], version, null, out _, out _)).IsEqualTo(expectedValid);

    [Test]
    [Arguments(@"[a\--b]", "-", true)]
    [Arguments(@"[a\--b]", "c", false)]
    [Arguments(@"[+-\--x]", "x", true)]
    [Arguments(@"[+-\--x]", ",", true)]
    [Arguments(@"[+-\--x]", ".", false)]
    public async Task EscapedHyphen_MatchesItsMembers(string pattern, string lexical, bool expected)
    {
        var facet = Create(pattern);

        await Assert.That(facet.IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);
    }

    [Test]
    [Arguments("[a-d-b-c]", "-", true)]
    [Arguments("[a-d-b-c]", "e", false)]
    [Arguments("[a-z-+]", "+", true)]
    [Arguments("[a-z-+]", "-", true)]
    [Arguments("[a-z-+]", "0", false)]
    [Arguments("[^a-d-b-c]", "-", false)]
    [Arguments("[^a-d-b-c]", "e", true)]
    [Arguments("[a-c-1-4x-z-7-9]*", "z-9", true)]
    public async Task MiddleHyphen_IsALiteralMember(string pattern, string lexical, bool expected)
    {
        var facet = Create(pattern);

        await Assert.That(facet.IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);
    }

    // XSD 1.1 treats a block name it does not know as the set of all characters; XSD 1.0 reports an invalid pattern.
    [Test]
    [Arguments(XsdVersion.V10, @"\p{IsaA0-a9}", false)]
    [Arguments(XsdVersion.V11, @"\p{IsaA0-a9}", true)]
    [Arguments(XsdVersion.V10, @"\P{IsFoo}", false)]
    [Arguments(XsdVersion.V11, @"\P{IsFoo}", true)]
    public async Task UnknownBlockName_IsValidOnlyInXsd11(XsdVersion version, string pattern, bool expectedValid) =>
        await Assert.That(PatternFacet.TryCreate([pattern], version, null, out _, out _)).IsEqualTo(expectedValid);

    [Test]
    [Arguments(@"\p{IsaA0-a9}", "a", true)]
    [Arguments(@"\p{IsaA0-a9}", "&", true)]
    [Arguments(@"\p{IsaA0-a9}", "́", true)]
    [Arguments(@"\p{IsaA0-a9}", "𐀀", true)]
    [Arguments(@"\P{IsFoo}", "a", false)]
    public async Task UnknownBlockName_MatchesEveryCharacter(string pattern, string lexical, bool expected)
    {
        var facet = Create(pattern);

        await Assert.That(facet.IsSatisfiedBy(lexical.AsSpan())).IsEqualTo(expected);
    }

    private static string LongPattern(int length) => string.Concat("a|", new string('b', length - 2));

    [Test]
    public async Task TryCreate_PatternAboveTheDefaultLimit_IsInvalidWithoutRegexLimits()
    {
        var created = PatternFacet.TryCreate(
            [LongPattern(5_000)],
            XsdVersion.V11,
            null,
            out var facet,
            out var diagnostic
        );

        await Assert.That(created).IsFalse();
        await Assert.That(facet).IsNull();
        await Assert.That(diagnostic.Code).IsEqualTo(PatternDiagnosticCode.InvalidPattern);
    }

    [Test]
    public async Task TryCreate_PatternAboveTheDefaultLimit_CompilesWithRaisedRegexLimits()
    {
        var limits = RegexLimits.Default.WithMaxPatternLength(PatternFacet.MaxPatternLengthCeiling);

        var created = PatternFacet.TryCreate([LongPattern(5_000)], XsdVersion.V11, null, out var facet, out _, limits);

        await Assert.That(created).IsTrue();
        await Assert.That(facet!.IsSatisfiedBy("a".AsSpan())).IsTrue();
        await Assert.That(facet.IsSatisfiedBy("c".AsSpan())).IsFalse();
    }

    [Test]
    public async Task TryCreate_RegexLimitsAtTheCeiling_AreAccepted()
    {
        var limits = RegexLimits.Default.WithMaxPatternLength(PatternFacet.MaxPatternLengthCeiling);

        var created = PatternFacet.TryCreate(
            [LongPattern(PatternFacet.MaxPatternLengthCeiling)],
            XsdVersion.V11,
            null,
            out _,
            out _,
            limits
        );

        await Assert.That(created).IsTrue();
    }

    [Test]
    public async Task TryCreate_RegexLimitsAboveTheCeiling_Throw()
    {
        var limits = RegexLimits.Default.WithMaxPatternLength(PatternFacet.MaxPatternLengthCeiling + 1);

        await Assert
            .That(() => PatternFacet.TryCreate(["a"], XsdVersion.V11, null, out _, out _, limits))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task MaxPatternLengthCeiling_IsFourTimesTheDefault()
    {
        var ceiling = PatternFacet.MaxPatternLengthCeiling;

        await Assert.That(ceiling).IsEqualTo(4 * RegexLimits.Default.MaxPatternLength);
    }

    private static PatternFacet Create(params string[] patterns) => Create(null, patterns);

    private static PatternFacet Create(RegexStepLimits? limits, params string[] patterns)
    {
        var created = PatternFacet.TryCreate(patterns, XsdVersion.V11, limits, out var facet, out _);
        if (!created)
        {
            throw new InvalidOperationException("The test pattern is invalid.");
        }

        return facet!;
    }
}
