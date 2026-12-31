namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate.EvaluateTests;

/// <summary>The edge paths of <c>xsl:evaluate</c> (DEF-10, issue #22): result types, failing operands, odd children, and the build errors.</summary>
public class EvaluateEdgeTests
{
    private static async Task AssertBuildFails(string lets, string expected)
    {
        var failure = Capture(() => _ = EvaluateTests.Build(Schema(lets, "true()"), Enabled));

        await Assert.That(failure.Message).Contains(expected);
    }

    [Test]
    [Arguments("'1 = 1'", "xs:boolean", "true")]
    [Arguments("'''x'''", "xs:string", "x")]
    [Arguments("'1'", "xs:double", "1")]
    public async Task As_SupportedType_AcceptsItsKinds(string expression, string type, string expected) =>
        await AssertHolds(
            Let("t", $"<xsl:evaluate xpath=\"{expression}\" as=\"{type}\"/>"),
            $"string($t) = '{expected}'"
        );

    [Test]
    public async Task As_WithAnEvaluationError_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1 idiv 0'\" as=\"xs:integer\"/>"), "FOAR0001");

    [Test]
    public async Task Expression_WithAnEvaluationError_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1 idiv 0'\"/>"), "FOAR0001");

    [Test]
    public async Task Xpath_ThatFails_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"1 idiv 0\"/>"), "FOAR0001");

    [Test]
    public async Task ContextItem_ThatFails_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1'\" context-item=\"1 idiv 0\"/>"), "FOAR0001");

    [Test]
    public async Task NamespaceContext_ThatFails_FailsTheEvaluation() =>
        await AssertEvaluationFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\" namespace-context=\"1 idiv 0\"/>"),
            "FOAR0001"
        );

    [Test]
    public async Task WithParam_ThatFails_FailsTheEvaluation() =>
        await AssertEvaluationFails(
            Let("t", "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\" select=\"1 idiv 0\"/></xsl:evaluate>"),
            "FOAR0001"
        );

    [Test]
    public async Task NamespaceContext_WithADefaultNamespace_BindsOnlyThePrefixes() =>
        await AssertHolds(
            Fn("<xsl:evaluate xpath=\"'count(q:x)'\" context-item=\"$c\" namespace-context=\"$c\"/>"),
            "string(f:e(.)) = '1'",
            "<r xmlns=\"urn:d\" xmlns:q=\"urn:q\"><q:x/></r>"
        );

    [Test]
    public async Task FallbackChild_IsIgnored() =>
        await AssertHolds(
            Let(
                "t",
                "<xsl:evaluate xpath=\"'1'\"><xsl:fallback><xsl:value-of select=\"2\"/></xsl:fallback></xsl:evaluate>"
            ),
            "string($t) = '1'"
        );

    [Test]
    public async Task WhitespaceAndCommentChildren_AreIgnored() =>
        await AssertHolds(Let("t", "<xsl:evaluate xpath=\"'1'\">  <!-- c --> </xsl:evaluate>"), "string($t) = '1'");

    [Test]
    public async Task TextChild_FailsTheBuild() =>
        await AssertBuildFails(Let("t", "<xsl:evaluate xpath=\"'1'\">text</xsl:evaluate>"), "xsl:with-param");

    [Test]
    public async Task Xpath_ThatIsNoExpression_FailsTheBuild() =>
        await AssertBuildFails(Let("t", "<xsl:evaluate xpath=\"1 +\"/>"), "NES3202");

    [Test]
    public async Task ContextItem_ThatIsNoExpression_FailsTheBuild() =>
        await AssertBuildFails(Let("t", "<xsl:evaluate xpath=\"'1'\" context-item=\"1 +\"/>"), "NES3202");

    // A variable with content wraps its items in a document node, so the typed items need the as attribute of the variable.
    private static string LetAs(string name, string content) =>
        $"<xsl:variable name=\"{name}\" as=\"item()*\">{content}</xsl:variable>";

    [Test]
    public async Task As_WithAnUnknownType_FailsTheBuild() =>
        await AssertBuildFails(Let("t", "<xsl:evaluate xpath=\"'1'\" as=\"xs:nosuch\"/>"), "xs:nosuch");

    [Test]
    public async Task As_SequenceType_AcceptsASequence() =>
        await AssertHolds(LetAs("t", "<xsl:evaluate xpath=\"'(1, 2)'\" as=\"xs:integer*\"/>"), "count($t) = 2");

    [Test]
    public async Task As_WithAnotherAtomicType_ChecksTheResult() =>
        await AssertHolds(
            LetAs("t", "<xsl:evaluate xpath=\"'xs:date(''2020-01-02'')'\" as=\"xs:date\"/>"),
            "$t instance of xs:date"
        );

    [Test]
    public async Task As_IntegerForDouble_IsPromoted() =>
        await AssertHolds(LetAs("t", "<xsl:evaluate xpath=\"'1'\" as=\"xs:double\"/>"), "$t instance of xs:double");

    [Test]
    public async Task As_UntypedAtomicForInteger_IsCast() =>
        await AssertHolds(
            LetAs("t", "<xsl:evaluate xpath=\"'xs:untypedAtomic(''4'')'\" as=\"xs:integer\"/>"),
            "$t instance of xs:integer"
        );

    [Test]
    public async Task As_SequenceForSingleItemType_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'(1, 2)'\" as=\"xs:integer\"/>"), "XPTY0004");

    [Test]
    public async Task WithParam_WithoutName_FailsTheBuild() =>
        await AssertBuildFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\"><xsl:with-param select=\"1\"/></xsl:evaluate>"),
            "xsl:with-param"
        );

    [Test]
    public async Task WithParam_WithoutSelect_FailsTheBuild() =>
        await AssertBuildFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\"><xsl:with-param name=\"x\"/></xsl:evaluate>"),
            "xsl:with-param"
        );

    [Test]
    public async Task WithParam_SelectThatIsNoExpression_FailsTheBuild() =>
        await AssertBuildFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\"><xsl:with-param name=\"x\" select=\"1 +\"/></xsl:evaluate>"),
            "NES3202"
        );

    [Test]
    public async Task BaseUriAndDefaultNamespaceAttributes_FailTheBuild()
    {
        await AssertBuildFails(Let("t", "<xsl:evaluate xpath=\"'1'\" base-uri=\"x\"/>"), "base-uri");
        await AssertBuildFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\" xpath-default-namespace=\"urn:x\"/>"),
            "xpath-default-namespace"
        );
    }

    [Test]
    public async Task AtTopLevel_FailsTheBuildAsMisplaced() =>
        await AssertBuildFails("<xsl:evaluate xpath=\"'1'\"/>", "xsl:evaluate");

    [Test]
    public async Task Disabled_InAFunctionBody_FailsTheBuildWithTheDisabledMessage()
    {
        var failure = BuildFailure(Schema(Fn("<xsl:evaluate xpath=\"'1'\"/>"), "true()"), SystemId);

        await Assert.That(failure.Message).Contains("dynamic evaluation is disabled");
    }

    [Test]
    public async Task Enabled_BuildOptions_DoNotLeakIntoTheNextBuild()
    {
        var schema = Schema(Let("t", "<xsl:evaluate xpath=\"'1'\"/>"), "true()");
        _ = EvaluateTests.Build(schema, Enabled);

        var failure = BuildFailure(schema, SystemId);

        await Assert.That(failure.Message).Contains("dynamic evaluation is disabled");
    }
}
