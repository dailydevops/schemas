namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:evaluate</c> (XSLT 3.0 section 10.4, DEF-10, issue #22): off by default, and with
/// <see cref="SchematronCompileOptions.AllowDynamicEvaluation"/> the expression text is compiled at run time with a restricted static
/// context and a bounded cache.
/// </summary>
public class EvaluateTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";
    internal const string SystemId = "file:///schemas/rules.sch";
    internal static readonly SchematronCompileOptions Enabled = new(allowDynamicEvaluation: true);

    internal static string Schema(string lets, string test) =>
        Wrap(
            "<ns prefix=\"p\" uri=\"urn:p\"/><ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + lets
                + "<pattern id=\"p\"><rule context=\"r\">"
                + $"<assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}"
        );

    internal static string Let(string name, string content) =>
        $"<xsl:variable name=\"{name}\">{content}</xsl:variable>";

    internal static string Fn(string content) =>
        $"<xsl:function name=\"f:e\"><xsl:param name=\"c\"/>{content}</xsl:function>";

    internal static ISchematronValidator Build(string schema, SchematronCompileOptions options) =>
        SchemaValidator.ForSchematron(schema.AsSpan(), SystemId, options).Build();

    internal static async Task AssertHolds(
        string lets,
        string test,
        string instance = "<r/>",
        SchematronCompileOptions? options = null
    )
    {
        var result = Validate(Build(Schema(lets, test), options ?? Enabled), instance);

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    internal static async Task AssertEvaluationFails(
        string lets,
        string code = "NES3301",
        string instance = "<r/>",
        SchematronCompileOptions? options = null
    )
    {
        var result = Validate(Build(Schema(lets, "string($t) = 'x'"), options ?? Enabled), instance);

        await Assert.That(Describe(result)).Contains(code);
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
    public async Task Enabled_Expression_IsEvaluatedFromTheStringValue() =>
        await AssertHolds(Let("t", "<xsl:evaluate xpath=\"'1 + 2'\"/>"), "string($t) = '3'");

    [Test]
    public async Task Enabled_ExpressionBuiltAtRunTime_UsesTheInstanceText() =>
        await AssertHolds(
            Fn("<xsl:evaluate xpath=\"concat('count(', $c/@e, ')')\" context-item=\"$c\"/>"),
            "string(f:e(.)) = '2'",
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
            Fn("<xsl:evaluate xpath=\"'string(@k)'\" context-item=\"$c\"/>"),
            "string(f:e(.)) = 'v'",
            "<r k=\"v\"/>"
        );

    [Test]
    public async Task Enabled_WithoutContextItem_TheExpressionSeesNoFocus() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'@k'\"/>"), "XPDY0002", "<r k=\"v\"/>");

    [Test]
    public async Task Enabled_NamespaceContext_BindsThePrefixesOfTheNode() =>
        await AssertHolds(
            Fn("<xsl:evaluate xpath=\"'count(q:x)'\" context-item=\"$c\" namespace-context=\"$c\"/>"),
            "string(f:e(.)) = '1'",
            "<r xmlns:q=\"urn:q\"><q:x/></r>"
        );

    [Test]
    public async Task Enabled_WithoutNamespaceContext_UsesTheNamespacesOfTheSchema() =>
        await AssertHolds(
            Fn("<xsl:evaluate xpath=\"'count(p:x)'\" context-item=\"$c\"/>"),
            "string(f:e(.)) = '1'",
            "<r xmlns:p=\"urn:p\"><p:x/></r>"
        );

    [Test]
    public async Task Enabled_NamespaceContextThatIsNoElement_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1'\" namespace-context=\"1\"/>"));

    [Test]
    public async Task Enabled_ContextItemThatIsNoSingleItem_FailsTheEvaluation() =>
        await AssertEvaluationFails(Let("t", "<xsl:evaluate xpath=\"'1'\" context-item=\"(1, 2)\"/>"));

    [Test]
    public async Task Enabled_As_ChecksTheResultType() =>
        await AssertHolds(Let("t", "<xsl:evaluate xpath=\"'1 + 2'\" as=\"xs:integer\"/>"), "string($t) = '3'");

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
            "string($t) = '2 4 6'"
        );

    [Test]
    public async Task Enabled_ChildOtherThanWithParam_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = Build(
                Schema(Let("t", "<xsl:evaluate xpath=\"'1'\"><xsl:value-of select=\"1\"/></xsl:evaluate>"), "true()"),
                Enabled
            )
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
                    Let(
                        "t",
                        "<xsl:evaluate xpath=\"'$x'\"><xsl:with-param name=\"x\">1</xsl:with-param></xsl:evaluate>"
                    ),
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

        await Assert.That(failure.Message).Contains("two parameters named");
    }

    [Test]
    public async Task Enabled_ByteAndStreamEntryPoints_AcceptTheOptions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var schema = Schema(Let("t", "<xsl:evaluate xpath=\"'1 + 2'\"/>"), "string($t) = '3'");
        var bytes = Utf8(schema);
        using var stream = new System.IO.MemoryStream(bytes);

        var validators = new[]
        {
            await SchemaValidator.ForSchematron(stream, SystemId, Enabled).BuildAsync(cancellationToken),
            await SchemaValidator.ForSchematron(bytes.AsSpan(), SystemId, Enabled).BuildAsync(cancellationToken),
            await SchemaValidator.ForSchematron(Segments(bytes), SystemId, Enabled).BuildAsync(cancellationToken),
            await SchemaValidator.ForSchematron(Segments(schema), SystemId, Enabled).BuildAsync(cancellationToken),
        };

        foreach (var validator in validators)
        {
            await Assert.That(Validate(validator, "<r/>").IsValid).IsTrue();
        }
    }
}
