namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XSLT 4.0 additions to <c>xsl:mode</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Modes", #2899, design #51): enclosing
/// modes, the <see langword="as"/>, <see langword="typed"/>, and <see langword="copy-namespaces"/> attributes. Under <c>xslt3</c> nothing changes.
/// </summary>
public class ModeXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    // f:runm applies the templates of mode m to the children of $n, f:runs to $n itself.
    private const string Runs =
        "<xsl:function name=\"f:runm\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\" mode=\"m\"/></xsl:function>"
        + "<xsl:function name=\"f:runs\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n\" mode=\"m\"/></xsl:function>";

    private static string Principal(string body, string test, string binding = "xslt4") =>
        Wrap(
            Ns
                + body
                + Runs
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static async Task AssertValid(string principal, string instance = "<a><b>x</b></a>")
    {
        var result = Validate(Build(principal), instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertInvalid(string principal, string instance = "<a><b>x</b></a>") =>
        await Assert.That(Validate(Build(principal), instance).IsValid).IsFalse();

    private static async Task AssertBuildError(string principal, string constraint, string? mention = null)
    {
        var failure = BuildFailure(principal);
        var text = string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}"));

        await Assert
            .That(failure.Issues.Any(issue => (issue.Constraint ?? string.Empty) == constraint))
            .IsTrue()
            .Because(text);
        if (mention is not null)
        {
            await Assert.That(text.Contains(mention, System.StringComparison.Ordinal)).IsTrue().Because(text);
        }
    }

    // ---- as

    [Test]
    public async Task As_ConvertsTheResultOfARule() =>
        await AssertValid(
            Principal(
                "<xsl:mode name=\"m\" as=\"xs:double\"/><xsl:template match=\"b\" mode=\"m\"><xsl:sequence select=\"1\"/></xsl:template>",
                "f:runm(.) instance of xs:double"
            )
        );

    [Test]
    public async Task As_ResultThatDoesNotMatch_FailsTheRun() =>
        await AssertInvalid(
            Principal(
                "<xsl:mode name=\"m\" as=\"xs:integer\"/><xsl:template match=\"b\" mode=\"m\"><xsl:sequence select=\"'a'\"/></xsl:template>",
                "exists(f:runm(.)) or empty(f:runm(.))"
            )
        );

    [Test]
    public async Task As_AppliesToTheBuiltInRule() =>
        await AssertInvalid(
            Principal("<xsl:mode name=\"m\" as=\"xs:integer\"/>", "exists(f:runm(.)) or empty(f:runm(.))")
        );

    [Test]
    public async Task As_BuiltInRuleThatMatches_IsAccepted() =>
        await AssertValid(Principal("<xsl:mode name=\"m\" as=\"xs:string\"/>", "string-join(f:runm(.), '') = 'x'"));

    [Test]
    public async Task As_NotASequenceType_IsRejectedAtBuild() =>
        await AssertBuildError(Principal("<xsl:mode name=\"m\" as=\"xs:\"/>", "true()"), "XPST0003", "as");

    [Test]
    public async Task Xslt3_As_HasNoEffect() =>
        await AssertValid(
            Principal(
                "<xsl:mode name=\"m\" as=\"xs:integer\"/><xsl:template match=\"b\" mode=\"m\"><xsl:sequence select=\"'a'\"/></xsl:template>",
                "f:runm(.) = 'a'",
                "xslt3"
            )
        );

    // ---- copy-namespaces

    private const string Declared = "<a xmlns:z=\"urn:z\"><b/></a>";

    [Test]
    [Arguments("shallow-copy")]
    [Arguments("deep-copy")]
    public async Task CopyNamespaces_No_LeavesTheUnusedNamespacesOut(string onNoMatch) =>
        await AssertValid(
            Principal(
                $"<xsl:mode name=\"m\" on-no-match=\"{onNoMatch}\" copy-namespaces=\"no\"/>",
                "not('z' = in-scope-prefixes(f:runs(.)))"
            ),
            Declared
        );

    [Test]
    [Arguments("shallow-copy", "yes")]
    [Arguments("deep-copy", "yes")]
    [Arguments("shallow-copy", null)]
    [Arguments("deep-copy", null)]
    public async Task CopyNamespaces_YesOrDefault_KeepsTheNamespaces(string onNoMatch, string? value) =>
        await AssertValid(
            Principal(
                $"<xsl:mode name=\"m\" on-no-match=\"{onNoMatch}\"{(value is null ? "" : $" copy-namespaces=\"{value}\"")}/>",
                "'z' = in-scope-prefixes(f:runs(.))"
            ),
            Declared
        );

    [Test]
    public async Task CopyNamespaces_ThatIsNotYesOrNo_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\" copy-namespaces=\"maybe\"/>", "true()"),
            "XTSE0020",
            "copy-namespaces"
        );

    [Test]
    public async Task Xslt3_CopyNamespaces_HasNoEffect() =>
        await AssertValid(
            Principal(
                "<xsl:mode name=\"m\" on-no-match=\"shallow-copy\" copy-namespaces=\"no\"/>",
                "'z' = in-scope-prefixes(f:runs(.))",
                "xslt3"
            ),
            Declared
        );

    // ---- typed

    [Test]
    [Arguments("no")]
    [Arguments("false")]
    [Arguments("0")]
    [Arguments("lax")]
    [Arguments("unspecified")]
    public async Task Typed_ThatNeedsNoTypeAnnotation_IsAccepted(string value) =>
        await AssertValid(Principal($"<xsl:mode name=\"m\" typed=\"{value}\"/>", "true()"));

    [Test]
    [Arguments("yes")]
    [Arguments("true")]
    [Arguments("1")]
    [Arguments("strict")]
    public async Task Typed_ThatNeedsTypedNodes_IsRejectedAtBuildNamingIt(string value) =>
        await AssertBuildError(Principal($"<xsl:mode name=\"m\" typed=\"{value}\"/>", "true()"), "", "typed");

    [Test]
    public async Task Typed_WithAnUnknownValue_IsRejectedAtBuild() =>
        await AssertBuildError(Principal("<xsl:mode name=\"m\" typed=\"maybe\"/>", "true()"), "XTSE0020", "typed");

    [Test]
    public async Task Xslt3_Typed_StaysUnsupported()
    {
        var failure = BuildFailure(Principal("<xsl:mode name=\"m\" typed=\"no\"/>", "true()", "xslt3"));

        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains("typed", System.StringComparison.Ordinal)))
            .IsTrue();
    }

    // ---- shallow-copy-all

    [Test]
    public async Task ShallowCopyAll_IsRejectedAtBuildNamingIt() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\" on-no-match=\"shallow-copy-all\"/>", "true()"),
            "",
            "shallow-copy-all"
        );

    // ---- enclosing modes

    private const string Enclosing =
        "<xsl:mode name=\"m\">"
        + "<xsl:template match=\"b\"><x><xsl:apply-templates select=\"node()\"/></x></xsl:template>"
        + "<xsl:template match=\"text()\" priority=\"2\">T</xsl:template>"
        + "<xsl:template match=\"text()\">U</xsl:template>"
        + "</xsl:mode>";

    [Test]
    public async Task Enclosing_Templates_BelongToTheMode() =>
        await AssertValid(Principal(Enclosing, "string-join(f:runm(.), '') = 'T'"));

    [Test]
    public async Task Enclosing_ApplyTemplates_DefaultsToTheEnclosingMode() =>
        await AssertValid(Principal(Enclosing, "string-join(f:runm(.), '') = 'T' and count(f:runm(.)) = 1"));

    [Test]
    public async Task Enclosing_Templates_AreNotInTheUnnamedMode() =>
        await AssertValid(
            Principal(
                Enclosing
                    + "<xsl:function name=\"f:rund\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\"/></xsl:function>",
                "string-join(f:rund(.), '') = 'x'"
            )
        );

    [Test]
    public async Task Enclosing_ModeWithAs_ConvertsTheResultsOfItsRules() =>
        await AssertValid(
            Principal(
                "<xsl:mode name=\"m\" as=\"xs:double\"><xsl:template match=\"b\"><xsl:sequence select=\"1\"/></xsl:template></xsl:mode>",
                "f:runm(.) instance of xs:double"
            )
        );

    [Test]
    public async Task Enclosing_WithoutAName_IsRejectedAtBuild() =>
        await AssertBuildError(Principal("<xsl:mode><xsl:template match=\"b\"/></xsl:mode>", "true()"), "XTSE4005");

    [Test]
    [Arguments("<xsl:template name=\"t\" match=\"b\"/>")]
    [Arguments("<xsl:template match=\"b\" mode=\"m\"/>")]
    [Arguments("<xsl:template/>")]
    public async Task Enclosing_TemplateThatIsNotAMatchRuleWithoutMode_IsRejectedAtBuild(string template) =>
        await AssertBuildError(Principal($"<xsl:mode name=\"m\">{template}</xsl:mode>", "true()"), "XTSE4010");

    [Test]
    public async Task Enclosing_DefaultModeThatDiffers_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\" default-mode=\"other\"><xsl:template match=\"b\"/></xsl:mode>", "true()"),
            "XTSE4015"
        );

    [Test]
    public async Task Enclosing_DefaultModeOfAChildTemplateThatDiffers_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\"><xsl:template match=\"b\" default-mode=\"other\"/></xsl:mode>", "true()"),
            "XTSE4015"
        );

    [Test]
    public async Task Enclosing_TemplateOutsideThatNamesTheMode_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal(
                "<xsl:mode name=\"m\"><xsl:template match=\"b\"/></xsl:mode><xsl:template match=\"a\" mode=\"m\"/>",
                "true()"
            ),
            "XTSE4020"
        );

    [Test]
    public async Task Enclosing_SecondDeclarationOfTheMode_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\"><xsl:template match=\"b\"/></xsl:mode><xsl:mode name=\"m\"/>", "true()"),
            "XTSE4025"
        );

    [Test]
    public async Task Enclosing_OtherContent_IsRejectedAtBuild() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\"><xsl:variable name=\"v\" select=\"1\"/></xsl:mode>", "true()"),
            "XTSE0010"
        );

    [Test]
    public async Task Xslt3_Enclosing_StaysRejected() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\"><xsl:template match=\"b\"/></xsl:mode>", "true()", "xslt3"),
            "XTSE0010"
        );
}
