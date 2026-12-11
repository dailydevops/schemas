namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas;

/// <summary>
/// An <c>xsl:template</c> with a <c>match</c> attribute in an <c>xsl:override</c> adds a rule to a public mode of the used package at a higher
/// precedence than the rules of the package (XSLT 3.0 3.5.4); it does not replace a rule (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    private static string Rule(string content, string mode = InM) =>
        Override($"<xsl:template match=\"a\"{mode}>{content}</xsl:template>");

    private static string Own(string overrides) => Use(Lib, "*", overrides) + Apply("own", InM);

    private static async Task AssertFailsWith(
        SchemaCompilationException failure,
        DiagnosticCode code,
        string? text = null
    ) =>
        await Assert
            .That(
                failure.Issues.Any(i =>
                    i.Code == code && (text is null || i.Message.Contains(text, StringComparison.Ordinal))
                )
            )
            .IsTrue()
            .Because(string.Join("|", failure.Issues.Select(i => i.Code + ":" + i.Message)));

    [Test]
    public async Task OverrideRule_InAPublicMode_BeatsThePackageRule() =>
        await AssertPasses(Build("f:own(.) = 'O'", Own(Rule("O")), ModeLib()));

    [Test]
    public async Task OverrideRule_BeatsAPackageRuleOfHigherPriority() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'O'",
                Own(Rule("O")),
                (Lib, "1.0", Mode("m", "public") + Text("P", mode: InM + " priority=\"5\"") + Apply("pub", InM))
            )
        );

    [Test]
    public async Task NextMatch_OfAnOverrideRule_ReachesThePackageRule() =>
        await AssertPasses(Build("f:own(.) = 'OP'", Own(Rule("O<xsl:next-match/>")), ModeLib()));

    [Test]
    public async Task OverrideRule_IsSeenByAFunctionOfThePackage() =>
        await AssertPasses(Build("f:pub(.) = 'O' and f:own(.) = 'O'", Own(Rule("O")), ModeLib()));

    [Test]
    public async Task OverrideRule_OfADifferentPattern_LeavesThePackageRuleInPlace() =>
        await AssertPasses(
            Build("f:own(.) = 'P'", Own(Override("<xsl:template match=\"b\" mode=\"m\">O</xsl:template>")), ModeLib())
        );

    [Test]
    public async Task OverrideRule_InAModeThatAnIntermediatePackageExposes_IsAccepted() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'O'",
                Use("urn:pkg:outer", "*", Rule("O")) + Apply("own", InM),
                ModeLib(),
                (
                    "urn:pkg:outer",
                    "1.0",
                    Use(Lib) + "<xsl:expose component=\"mode\" names=\"m\" visibility=\"public\"/>"
                )
            )
        );

    [Test]
    public async Task OverrideRule_InAPrivateMode_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O")), ModeLib("private")),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_InAFinalMode_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O")), ModeLib("final")),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_InAHiddenMode_IsAnError() =>
        await AssertFailsWith(
            Fail(
                "true()",
                Use(Lib, "*", "<xsl:accept component=\"mode\" names=\"m\" visibility=\"hidden\"/>" + Rule("O")),
                ModeLib()
            ),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_InAnUndeclaredMode_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", " mode=\"zzz\"")), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_WithoutAMode_IsXTSE3440() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", "")), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3440"
        );

    [Test]
    [Arguments(" mode=\"#all\"")]
    [Arguments(" mode=\"#unnamed\"")]
    public async Task OverrideRule_InAnUnnamedOrAllModes_IsXTSE3440(string mode) =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", mode)), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3440"
        );

    [Test]
    public async Task OverrideRule_WithAnInvalidModeName_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", " mode=\"1bad\"")), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    private const string InN = " mode=\"n\"";

    private static (string, string, string) TwoModeLib(string visibilityN = "public", string extra = "") =>
        (
            Lib,
            "1.0",
            Mode("m", "public")
                + Mode("n", visibilityN)
                + Text("P", mode: InM)
                + Text("Q", mode: InN)
                + Apply("pub", InM)
                + extra
        );

    [Test]
    public async Task OverrideRule_InSeveralPublicModes_IsAddedToEach() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'O' and f:own2(.) = 'O'",
                Use(Lib, "*", Rule("O", " mode=\"m n\"")) + Apply("own", InM) + Apply("own2", InN),
                TwoModeLib()
            )
        );

    [Test]
    public async Task OverrideRule_InSeveralModes_OneOfThemPrivate_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", " mode=\"m n\"")), TwoModeLib("private")),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_InSeveralModes_OneOfThemUndeclared_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O", " mode=\"m n\"")), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideRule_InModesOfDifferentPackages_IsUnsupported() =>
        await AssertFailsWith(
            Fail(
                "true()",
                Use("urn:pkg:outer", "*", Rule("O", " mode=\"m n\"")),
                ModeLib(),
                (
                    "urn:pkg:outer",
                    "1.0",
                    Use(Lib)
                        + "<xsl:expose component=\"mode\" names=\"m\" visibility=\"public\"/>"
                        + Mode("n", "public")
                )
            ),
            SchematronDiagnosticCodes.XsltUnsupported
        );

    [Test]
    public async Task ApplyImports_InAnOverrideRule_IsXTSE3460() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O<xsl:apply-imports/>")), ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3460"
        );

    [Test]
    public async Task Original_InAnOverrideRule_IsAnError()
    {
        var failure = Fail("true()", Own(Rule("<xsl:call-template name=\"xsl:original\"/>")), ModeLib());

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ModeDeclaration_InAnOverride_IsUnsupported() =>
        await AssertFailsWith(
            Fail("true()", Own(Override(Mode("m", "public"))), ModeLib()),
            SchematronDiagnosticCodes.XsltUnsupported
        );

    [Test]
    public async Task OverrideRule_OfAPackageUsedTwice_IsUnsupported() =>
        await AssertFailsWith(
            Fail("true()", Own(Rule("O")) + Use(Lib), ModeLib()),
            SchematronDiagnosticCodes.XsltUnsupported
        );

    private const string Via = "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>";

    private static string NamedRule(string content, string attributes = InM) =>
        Override($"<xsl:template name=\"f:tpl\" match=\"a\"{attributes}>{content}</xsl:template>");

    private static (string, string, string) NamedLib() =>
        ModeLib(extra: "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>");

    [Test]
    public async Task OverrideNamedRule_ReplacesTheNamedTemplate() =>
        await AssertPasses(Build("string(f:via()) = 'O'", Use(Lib, "*", NamedRule("O")) + Via, NamedLib()));

    [Test]
    public async Task OverrideNamedRule_AlsoAddsTheRuleToThePublicMode() =>
        await AssertPasses(Build("f:own(.) = 'O'", Use(Lib, "*", NamedRule("O")) + Apply("own", InM), NamedLib()));

    [Test]
    public async Task OverrideNamedRule_WithoutAMode_IsXTSE3440() =>
        await AssertFailsWith(
            Fail("true()", Use(Lib, "*", NamedRule("O", "")) + Via, NamedLib()),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3440"
        );

    [Test]
    public async Task OverrideNamedRule_InAPrivateMode_IsAnError() =>
        await AssertFailsWith(
            Fail(
                "true()",
                Use(Lib, "*", NamedRule("O")) + Via,
                ModeLib("private", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
            ),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideNamedRule_OfAnUnknownTemplate_IsAnError() =>
        await AssertFailsWith(
            Fail("true()", Use(Lib, "*", NamedRule("O")) + Via, ModeLib()),
            SchematronDiagnosticCodes.AttributeInvalid
        );

    [Test]
    public async Task OverrideNamedRule_WithApplyImports_IsXTSE3460() =>
        await AssertFailsWith(
            Fail("true()", Use(Lib, "*", NamedRule("O<xsl:apply-imports/>")) + Via, NamedLib()),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3460"
        );

    [Test]
    public async Task OverrideNamedRule_InSeveralModes_AddsTheRuleToEveryMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'O' and f:own2(.) = 'O' and string(f:via()) = 'O'",
                Use(Lib, "*", NamedRule("O", " mode=\"m n\"")) + Apply("own", InM) + Apply("own2", InN) + Via,
                TwoModeLib(extra: "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
            )
        );

    [Test]
    public async Task OverrideNamedRule_WithAModeOfAnotherPackage_IsUnsupported() =>
        await AssertFailsWith(
            Fail(
                "true()",
                Use("urn:pkg:outer", "*", NamedRule("O", " mode=\"n\"")) + Via,
                NamedLib(),
                (
                    "urn:pkg:outer",
                    "1.0",
                    Use(Lib)
                        + "<xsl:expose component=\"template\" names=\"f:tpl\" visibility=\"public\"/>"
                        + Mode("n", "public")
                )
            ),
            SchematronDiagnosticCodes.XsltUnsupported
        );

    [Test]
    public async Task OverrideRule_BeyondThePlacementLimit_IsRefused()
    {
        var outputs = string.Concat(Enumerable.Repeat("<xsl:output/>", 999_997));

        await Assert.That(Build("true()", Use(Lib), ModeLib(extra: outputs))).IsNotNull();
        await AssertFailsWith(
            Fail("true()", Own(Rule("O")), ModeLib(extra: outputs)),
            CoreDiagnosticCodes.ExternalResourceLimitExceeded
        );
    }
}
