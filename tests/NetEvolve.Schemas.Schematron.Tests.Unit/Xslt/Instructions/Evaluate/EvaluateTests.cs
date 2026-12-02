namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:evaluate</c> (XSLT 3.0 section 10.4, DEF-10, issue #22): off by default, and with
/// <see cref="SchematronCompileOptions.AllowDynamicEvaluation"/> the expression text is compiled at run time with a restricted static
/// context and a bounded cache.
/// </summary>
public class EvaluateTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string SystemId = "file:///schemas/rules.sch";
    private static readonly SchematronCompileOptions Enabled = new(allowDynamicEvaluation: true);

    private static string Schema(string lets, string test) =>
        Wrap(
            "<ns prefix=\"p\" uri=\"urn:p\"/>"
                + "<pattern id=\"p\"><rule context=\"r\">"
                + lets
                + $"<assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}"
        );

    private static string Let(string name, string content) => $"<let name=\"{name}\">{content}</let>";

    private static ISchematronValidator Build(string schema, SchematronCompileOptions options) =>
        SchemaValidator.ForSchematron(schema.AsSpan(), SystemId, options).Build();

    private static async Task AssertHolds(
        string lets,
        string test,
        string instance = "<r/>",
        SchematronCompileOptions? options = null
    )
    {
        var result = Validate(Build(Schema(lets, test), options ?? Enabled), instance);

        await Assert.That(result.IsValid).IsTrue();
    }

    private static async Task AssertEvaluationFails(
        string lets,
        string instance = "<r/>",
        SchematronCompileOptions? options = null
    )
    {
        var result = Validate(Build(Schema(lets, "string($t) = 'x'"), options ?? Enabled), instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Code == "SCH-EVAL-FAILED")).IsTrue();
    }

    [Test]
    public async Task Disabled_ByDefault_FailsTheBuildWithTheDisabledMessage()
    {
        var failure = BuildFailure(Schema(Let("t", "<xsl:evaluate xpath=\"'1'\"/>"), "true()"), SystemId);

        await Assert.That(failure.Message).Contains("dynamic evaluation is disabled");
        await Assert.That(failure.Message).Contains("xsl:evaluate");
    }

    [Test]
    public async Task Disabled_ExplicitOptions_FailsTheBuildWithTheDisabledMessage()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Schema(Let("t", "<xsl:evaluate xpath=\"'1'\"/>"), "true()").AsSpan(),
                    SystemId,
                    new SchematronCompileOptions()
                )
                .Build()
        );

        await Assert.That(failure.Message).Contains("dynamic evaluation is disabled");
    }

    [Test]
    public async Task Disabled_ElementAvailable_IsFalse() =>
        await AssertHolds(
            Let("t", "<xsl:value-of select=\"element-available('xsl:evaluate')\"/>"),
            "string($t) = 'false'",
            options: new SchematronCompileOptions()
        );

    [Test]
    public async Task Enabled_ElementAvailable_IsTrue() =>
        await AssertHolds(
            Let("t", "<xsl:value-of select=\"element-available('xsl:evaluate')\"/>"),
            "string($t) = 'true'"
        );

    [Test]
    public async Task Enabled_Expression_IsEvaluatedFromTheStringValue() =>
        await AssertHolds(Let("t", "<xsl:evaluate xpath=\"'1 + 2'\"/>"), "string($t) = '3'");

    [Test]
    public async Task Enabled_ExpressionBuiltAtRunTime_UsesTheInstanceText() =>
        await AssertHolds(
            Let("t", "<xsl:evaluate xpath=\"concat('count(', @e, ')')\" context-item=\".\"/>"),
            "string($t) = '2'",
            "<r e=\"*\"><a/><b/></r>"
        );

    [Test]
    public async Task Enabled_WithParams_BindTheDeclaredVariables() =>
        await AssertHolds(
            Let(
                "t",
                "<xsl:evaluate xpath=\"'$x * $y'\"><xsl:with-param name=\"x\" select=\"6\"/>"
                    + "<xsl:with-param name=\"y\" select=\"7\"/></xsl:evaluate>"
            ),
            "string($t) = '42'"
        );

    [Test]
    public async Task Enabled_WithParams_AreVisibleOnlyToTheEvaluatedExpression() =>
        await AssertHolds(
            Let("a", "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\" select=\"'one'\"/></xsl:evaluate>")
                + Let("b", "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\" select=\"'two'\"/></xsl:evaluate>"),
            "string($a) = 'one' and string($b) = 'two'"
        );

    [Test]
    public async Task Enabled_ContextItem_IsTheFocusOfTheExpression() =>
        await AssertHolds(
            Let("t", "<xsl:evaluate xpath=\"'string(@k)'\" context-item=\".\"/>"),
            "string($t) = 'v'",
            "<r k=\"v\"/>"
        );

    [Test]
    public async Task Enabled_WithoutContextItem_TheExpressionSeesNoFocus() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'@k'\"/>"), "<r k=\"v\"/>");

    [Test]
    public async Task Enabled_NamespaceContext_BindsThePrefixesOfTheNode() =>
        await AssertHolds(
            Let("n", "<e xmlns:q=\"urn:q\"/>")
                + Let(
                    "t",
                    "<xsl:evaluate xpath=\"'count(q:x)'\" context-item=\".\" namespace-context=\"$n/e\"/>"
                ),
            "string($t) = '1'",
            "<r xmlns:q=\"urn:q\"><q:x/></r>"
        );

    [Test]
    public async Task Enabled_WithoutNamespaceContext_UsesTheNamespacesOfTheSchema() =>
        await AssertHolds(
            Let("t", "<xsl:evaluate xpath=\"'count(p:x)'\" context-item=\".\"/>"),
            "string($t) = '1'",
            "<r xmlns:p=\"urn:p\"><p:x/></r>"
        );

    [Test]
    public async Task Enabled_NamespaceContextThatIsNoElement_FailsTheEvaluation() =>
        await AssertEvaluationFails(
            Let("t", "<xsl:evaluate xpath=\"'1'\" namespace-context=\"1\"/>")
        );

    [Test]
    public async Task Enabled_ContextItemThatIsNoSingleItem_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1'\" context-item=\"(1, 2)\"/>"));

    [Test]
    public async Task Enabled_As_ChecksTheResultType() =>
        await AssertHolds(
            Let("t", "<xsl:evaluate xpath=\"'1 + 2'\" as=\"xs:integer\"/>"),
            "string($t) = '3'"
        );

    [Test]
    public async Task Enabled_AsThatTheResultMisses_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'''a'''\" as=\"xs:integer\"/>"));

    [Test]
    public async Task Enabled_EnclosingVariables_AreNotVisible() =>
        await AssertEvaluationFails(
            Let("g", "<xsl:value-of select=\"'secret'\"/>") + Let("t", "<xsl:evaluate xpath=\"'$g'\"/>")
        );

    [Test]
    public async Task Enabled_SyntaxErrorInTheExpression_FailsTheEvaluationNotTheBuild() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1 +'\"/>"));

    [Test]
    public async Task Enabled_XpathThatIsNoString_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"(1, 2)\"/>"));

    [Test]
    public async Task Enabled_ExpressionLongerThanTheLimit_FailsTheEvaluation() =>
        await AssertEvaluationFails(
            Let("t", "<xsl:evaluate xpath=\"'1 + 2 + 3'\"/>"),
            options: new SchematronCompileOptions(allowDynamicEvaluation: true, maxDynamicExpressionLength: 4)
        );

    [Test]
    public async Task Enabled_ExpressionAtTheLimit_Evaluates() =>
        await AssertHolds(
            Let("t", "<xsl:evaluate xpath=\"'1+2'\"/>"),
            "string($t) = '3'",
            options: new SchematronCompileOptions(allowDynamicEvaluation: true, maxDynamicExpressionLength: 3)
        );

    [Test]
    public async Task Enabled_SmallCache_StillEvaluatesEveryExpression() =>
        await AssertHolds(
            Let("a", "<xsl:evaluate xpath=\"'1'\"/>")
                + Let("b", "<xsl:evaluate xpath=\"'2'\"/>")
                + Let("c", "<xsl:evaluate xpath=\"'1'\"/>"),
            "string($a) = '1' and string($b) = '2' and string($c) = '1'",
            options: new SchematronCompileOptions(allowDynamicEvaluation: true, maxCompiledExpressionCache: 1)
        );

    [Test]
    public async Task Enabled_ForEachRepeatsOneExpression_UsesTheCache() =>
        await AssertHolds(
            Let(
                "t",
                "<xsl:for-each select=\"1 to 3\"><xsl:evaluate xpath=\"'$x * 2'\"><xsl:with-param name=\"x\" select=\".\"/></xsl:evaluate></xsl:for-each>"
            ),
            "string($t) = '246'"
        );

    [Test]
    public async Task Enabled_ChildOtherThanWithParam_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = Build(Schema(Let("t", "<xsl:evaluate xpath=\"'1'\"><xsl:value-of select=\"1\"/></xsl:evaluate>"), "true()"), Enabled)
        );

        await Assert.That(failure.Message).Contains("xsl:evaluate");
    }

    [Test]
    public async Task Enabled_MissingXpath_FailsTheBuild()
    {
        var failure = Capture(() => _ = Build(Schema(Let("t", "<xsl:evaluate/>"), "true()"), Enabled));

        await Assert.That(failure.Message).Contains("xpath");
    }

    [Test]
    public async Task Enabled_UnsupportedAttribute_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = Build(Schema(Let("t", "<xsl:evaluate xpath=\"'1'\" schema-aware=\"yes\"/>"), "true()"), Enabled)
        );

        await Assert.That(failure.Message).Contains("schema-aware");
    }

    [Test]
    public async Task Enabled_WithParamWithContent_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = Build(
                Schema(
                    Let("t", "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\">1</xsl:with-param></xsl:evaluate>"),
                    "true()"
                ),
                Enabled
            )
        );

        await Assert.That(failure.Message).Contains("with-param");
    }

    [Test]
    public async Task Enabled_DuplicateWithParam_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = Build(
                Schema(
                    Let(
                        "t",
                        "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\" select=\"1\"/><xsl:with-param name=\"x\" select=\"2\"/></xsl:evaluate>"
                    ),
                    "true()"
                ),
                Enabled
            )
        );

        await Assert.That(failure.Message).Contains("XTSE0670");
    }

    [Test]
    public async Task Enabled_ByteAndStreamEntryPoints_AcceptTheOptions()
    {
        var schema = Schema(Let("t", "<xsl:evaluate xpath=\"'1 + 2'\"/>"), "string($t) = '3'");
        var bytes = Utf8(schema);
        using var stream = new System.IO.MemoryStream(bytes);

        var validators = new[]
        {
            SchemaValidator.ForSchematron(stream, SystemId, Enabled).Build(),
            SchemaValidator.ForSchematron(bytes.AsSpan(), SystemId, Enabled).Build(),
            SchemaValidator.ForSchematron(Segments(bytes), SystemId, Enabled).Build(),
            SchemaValidator.ForSchematron(Segments(schema), SystemId, Enabled).Build(),
        };

        foreach (var validator in validators)
        {
            await Assert.That(Validate(validator, "<r/>").IsValid).IsTrue();
        }
    }
}
