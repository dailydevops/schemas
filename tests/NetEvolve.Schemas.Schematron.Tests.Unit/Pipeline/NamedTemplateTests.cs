namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Named templates and <c>xsl:call-template</c> (XSLT 2.0 section 10.1, #15): the real XPath evaluator, the real template table, and
/// the public builder. A rule reaches a template through a stylesheet function or a global variable with a sequence constructor,
/// because those are the places where the package builds sequence constructors that return a value.
/// </summary>
public class NamedTemplateTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static string Rule(string test) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(Principal(declarations + Rule(test)));

    // A function that runs the body and returns what the body constructs.
    private static string Run(string body, string name = "run") =>
        $"<xsl:function name=\"f:{name}\">{body}</xsl:function>";

    private static string Call(string name, string withParams = "") =>
        $"<xsl:call-template name=\"{name}\">{withParams}</xsl:call-template>";

    private static string Tpl(string name, string body, string parameters = "") =>
        $"<xsl:template name=\"{name}\">{parameters}{body}</xsl:template>";

    private static string Seq(string select) => $"<xsl:sequence select=\"{select}\"/>";

    private static string With(string name, string select) => $"<xsl:with-param name=\"{name}\" select=\"{select}\"/>";

    private static string Messages(ValidationResult result) =>
        string.Join("|", result.Issues.Select(issue => issue.Message));

    [Test]
    public async Task Call_OfATemplateWithAnAsAttribute_ReturnsTheConvertedResult()
    {
        var validator = Inline(
            "<xsl:template name=\"answer\" as=\"xs:double\">" + Seq("42") + "</xsl:template>" + Run(Call("answer")),
            "f:run() = 42"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_OfATemplateWhoseResultDoesNotMatchTheAsAttribute_IsNotValid()
    {
        var validator = Inline(
            "<xsl:template name=\"answer\" as=\"xs:integer\">"
                + Seq("'text'")
                + "</xsl:template>"
                + Run(Call("answer")),
            "f:run() = 42"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Call_WithoutParameters_ReturnsTheSequenceOfTheBody()
    {
        var validator = Inline(Tpl("answer", Seq("42")) + Run(Call("answer")), "f:run() = 42");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_WithAParameter_PassesTheValue()
    {
        var validator = Inline(
            Tpl("twice", Seq("$x * 2"), "<xsl:param name=\"x\"/>") + Run(Call("twice", With("x", "21"))),
            "f:run() = 42"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_BeforeTheDeclarationOfTheTemplate_Compiles()
    {
        var validator = Inline(Run(Call("answer")) + Tpl("answer", Seq("7")), "f:run() = 7");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("", 20)]
    [Arguments("<xsl:with-param name=\"x\" select=\"3\"/>", 6)]
    public async Task Parameter_WithASelectDefault_TakesTheDefaultOnlyWhenNothingIsSupplied(
        string supplied,
        int expected
    )
    {
        var validator = Inline(
            Tpl("twice", Seq("$x * 2"), "<xsl:param name=\"x\" select=\"10\"/>") + Run(Call("twice", supplied)),
            $"f:run() = {expected}"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_WithoutADefault_IsTheEmptyString()
    {
        var validator = Inline(
            Tpl("echo", Seq("$x"), "<xsl:param name=\"x\"/>") + Run(Call("echo")),
            "f:run() = '' and f:run() instance of xs:string"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_WithAnAsTypeAndNoDefault_IsTheEmptySequence()
    {
        var validator = Inline(
            Tpl("echo", Seq("count($x)"), "<xsl:param name=\"x\" as=\"xs:string*\"/>") + Run(Call("echo")),
            "f:run() = 0"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_WithASequenceConstructorDefault_IsTheConstructedSequence()
    {
        var validator = Inline(
            Tpl(
                "count",
                Seq("count($x)"),
                "<xsl:param name=\"x\" as=\"xs:integer*\"><xsl:sequence select=\"1, 2, 3\"/></xsl:param>"
            ) + Run(Call("count")),
            "f:run() = 3"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_Default_SeesTheEarlierParametersAndTheGlobals()
    {
        var validator = Inline(
            "<xsl:variable name=\"g\" select=\"5\"/>"
                + Tpl(
                    "sum",
                    Seq("$b"),
                    "<xsl:param name=\"a\" select=\"$g\"/><xsl:param name=\"b\" select=\"$a + 1\"/>"
                )
                + Run(Call("sum")),
            "f:run() = 6"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_Required_TakesTheSuppliedValue()
    {
        var validator = Inline(
            Tpl("echo", Seq("$x"), "<xsl:param name=\"x\" required=\"yes\"/>") + Run(Call("echo", With("x", "'v'"))),
            "f:run() = 'v'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task WithParam_WithASequenceConstructor_PassesTheConstructedValue()
    {
        var validator = Inline(
            Tpl("twice", Seq("$x * 2"), "<xsl:param name=\"x\"/>")
                + Run(Call("twice", $"<xsl:with-param name=\"x\" as=\"xs:integer\">{Seq("4")}</xsl:with-param>")),
            "f:run() = 8"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task WithParam_WithAnAsType_ConvertsTheSelectedValue()
    {
        var validator = Inline(
            Tpl("echo", Seq("$x"), "<xsl:param name=\"x\"/>")
                + Run(Call("echo", "<xsl:with-param name=\"x\" as=\"xs:double\" select=\"3\"/>")),
            "f:run() instance of xs:double"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task WithParam_ReadsTheLocalVariablesOfTheCaller()
    {
        var validator = Inline(
            Tpl("twice", Seq("$x * 2"), "<xsl:param name=\"x\"/>")
                + Run($"<xsl:variable name=\"n\" select=\"4\"/>{Call("twice", With("x", "$n + 1"))}"),
            "f:run() = 10"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_Recursively_ComputesTheFactorial()
    {
        var validator = Inline(
            Tpl(
                "factorial",
                "<xsl:choose><xsl:when test=\"$n le 1\">"
                    + Seq("1")
                    + "</xsl:when><xsl:otherwise><xsl:variable name=\"rest\">"
                    + Call("factorial", With("n", "$n - 1"))
                    + "</xsl:variable>"
                    + Seq("$n * xs:integer($rest)")
                    + "</xsl:otherwise></xsl:choose>",
                "<xsl:param name=\"n\" as=\"xs:integer\"/>"
            ) + Run(Call("factorial", With("n", "5"))),
            "f:run() = 120"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_FromAForEach_KeepsTheFocusOfTheCaller()
    {
        var validator = Inline(
            Tpl("square", Seq(". * .")) + Run($"<xsl:for-each select=\"1 to 3\">{Call("square")}</xsl:for-each>"),
            "sum(f:run()) = 14 and count(f:run()) = 3"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_DoesNotDisturbTheLocalVariablesOfTheCaller()
    {
        var validator = Inline(
            Tpl("t", $"<xsl:variable name=\"a\" select=\"99\"/>{Seq("$a")}")
                + Run($"<xsl:variable name=\"a\" select=\"1\"/>{Call("t")}{Seq("$a")}"),
            "string-join(for $v in f:run() return string($v), ',') = '99,1'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Body_ReadsAGlobalVariable()
    {
        var validator = Inline(
            $"<xsl:variable name=\"g\" select=\"'global'\"/>{Tpl("t", Seq("$g"))}{Run(Call("t"))}",
            "f:run() = 'global'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_InTheContentOfAGlobalVariable_Runs()
    {
        var validator = Inline(
            $"{Tpl("answer", Seq("42"))}<xsl:variable name=\"v\" as=\"xs:integer\">{Call("answer")}</xsl:variable>",
            "$v = 42"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_FromATemplate_RunsTheNestedTemplate()
    {
        var validator = Inline(
            Tpl("outer", Seq("$x + 1"), "<xsl:param name=\"x\"/>")
                + Tpl("start", Call("outer", With("x", "$y * 2")), "<xsl:param name=\"y\"/>")
                + Run(Call("start", With("y", "10"))),
            "f:run() = 21"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Template_WithAPrefixedName_IsCalledByThatName()
    {
        var validator = Inline(Tpl("f:answer", Seq("5")) + Run(Call("f:answer")), "f:run() = 5");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Tunnel_Parameter_PassesThroughAnIntermediateTemplate()
    {
        var validator = Inline(
            Tpl("inner", Seq("$level"), "<xsl:param name=\"level\" tunnel=\"yes\"/>")
                + Tpl("middle", Call("inner"))
                + Run(Call("middle", "<xsl:with-param name=\"level\" select=\"'deep'\" tunnel=\"yes\"/>")),
            "f:run() = 'deep'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Tunnel_Parameter_IsNotTheNonTunnelParameterOfTheSameName()
    {
        var validator = Inline(
            Tpl("inner", Seq("$level"), "<xsl:param name=\"level\" select=\"'plain'\"/>")
                + Run(Call("inner", "<xsl:with-param name=\"level\" select=\"'tunnel'\" tunnel=\"yes\"/>")),
            "f:run() = 'plain'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Tunnel_Parameter_IsReplacedByAnInnerCallAndRestoredAfterIt()
    {
        var validator = Inline(
            Tpl("read", Seq("$level"), "<xsl:param name=\"level\" tunnel=\"yes\"/>")
                + Tpl(
                    "middle",
                    Call("read")
                        + Call("read", "<xsl:with-param name=\"level\" select=\"'inner'\" tunnel=\"yes\"/>")
                        + Call("read")
                )
                + Run(Call("middle", "<xsl:with-param name=\"level\" select=\"'outer'\" tunnel=\"yes\"/>")),
            "string-join(for $v in f:run() return string($v), ',') = 'outer,inner,outer'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Tunnel_Parameter_WithADefault_UsesItWhenNoTunnelValueIsPassed()
    {
        var validator = Inline(
            Tpl("read", Seq("$level"), "<xsl:param name=\"level\" tunnel=\"yes\" select=\"'default'\"/>")
                + Run(Call("read")),
            "f:run() = 'default'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Tunnel_RequiredParameter_WithoutAValue_IsXTDE0700AtRunTime()
    {
        var validator = Inline(
            Tpl("read", Seq("$level"), "<xsl:param name=\"level\" tunnel=\"yes\" required=\"yes\"/>")
                + Run(Call("read")),
            "f:run() = 1"
        );

        var issue = Validate(validator, "<a/>").Issues.Single();

        await Assert.That(issue.Constraint).IsEqualTo("XTDE0700");
    }

    [Test]
    public async Task Argument_ThatDoesNotMatchTheTypeOfTheParameter_IsAProblemAtRunTime()
    {
        var validator = Inline(
            Tpl("number", Seq("$x"), "<xsl:param name=\"x\" as=\"xs:integer\"/>")
                + Run(Call("number", With("x", "'abc'"))),
            "f:run() = 1"
        );

        var issue = Validate(validator, "<a/>").Issues.Single();

        await Assert.That(issue.Message).Contains("XTTE0590");
    }

    [Test]
    public async Task Call_AtTheLimitOfNestedCalls_IsAProblemAndNotACrash()
    {
        var validator = Inline(Tpl("loop", Call("loop")) + Run(Call("loop")), "f:run() = 1");

        var issue = Validate(validator, "<a/>").Issues.Single();

        await Assert.That(issue.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Call_AfterAFailedCall_StartsFromDepthZeroAgain()
    {
        var validator = Inline(
            Tpl("loop", Call("loop")) + Run(Call("loop")) + Tpl("ok", Seq("1")) + Run(Call("ok"), "fine"),
            "f:fine() = 1"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Run_OfATemplateSchema_CanBeRepeatedOnOneValidator()
    {
        var validator = Inline(
            Tpl("twice", Seq("$x * 2"), "<xsl:param name=\"x\"/>")
                + "<xsl:function name=\"f:twice\"><xsl:param name=\"v\"/>"
                + Call("twice", With("x", "$v"))
                + "</xsl:function>",
            "f:twice(number(.)) = 10"
        );

        var first = Validate(validator, "<a>5</a>");
        var second = Validate(validator, "<a>4</a>");
        var third = Validate(validator, "<a>5</a>");

        await Assert.That(first.IsValid).IsTrue();
        await Assert.That(second.IsValid).IsFalse();
        await Assert.That(third.IsValid).IsTrue();
    }

    [Test]
    public async Task Template_OfTheSchema_WinsOverTheSameNameInAnImportedModule()
    {
        var module = $"<xsl:stylesheet version=\"2.0\" {Xsl}>{Tpl("t", Seq("'imported'"))}</xsl:stylesheet>";
        var validator = Builder(
                Principal(
                    $"<xsl:import href=\"lib.xsl\"/>{Tpl("t", Seq("'schema'"))}{Run(Call("t"))}{Rule("f:run() = 'schema'")}"
                )
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Template_OfAnImportedModule_IsCalledFromTheSchema()
    {
        var module = $"<xsl:stylesheet version=\"2.0\" {Xsl}>{Tpl("t", Seq("'imported'"))}</xsl:stylesheet>";
        var validator = Builder(
                Principal($"<xsl:import href=\"lib.xsl\"/>{Run(Call("t"))}{Rule("f:run() = 'imported'")}")
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Template_DeclaredTwiceAtOneImportPrecedence_IsXTSE0660()
    {
        var failure = Capture(() => _ = Inline(Tpl("t", Seq("1")) + Tpl("t", Seq("2")), "true()"));

        await Assert.That(failure.Issues.Single().Constraint).IsEqualTo("XTSE0660");
    }

    [Test]
    public async Task Template_WithAnAsAttributeThatIsNotAType_IsReported()
    {
        var failure = Capture(() =>
            _ = Inline(
                "<xsl:template name=\"t\" as=\"xs:integer+++\">" + Seq("1") + "</xsl:template>" + Run(Call("t")),
                "true()"
            )
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Call_OfATemplateWithAnAsAttributeWhoseBodyFails_IsNotValid()
    {
        var validator = Inline(
            "<xsl:template name=\"t\" as=\"xs:integer\">" + Seq("1 idiv 0") + "</xsl:template>" + Run(Call("t")),
            "f:run() = 1"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Template_WithABodyThatDoesNotCompile_IsReported()
    {
        var failure = Capture(() => _ = Inline(Tpl("t", Seq("1 +")) + Run(Call("t")), "true()"));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    [Arguments("call-unknown", "XTSE0650")]
    [Arguments("duplicate-with-param", "XTSE0670")]
    [Arguments("undeclared-with-param", "XTSE0680")]
    [Arguments("missing-required", "XTSE0690")]
    [Arguments("duplicate-param", "XTSE0580")]
    [Arguments("no-name-no-match", "XTSE0500")]
    [Arguments("mode-without-match", "XTSE0500")]
    [Arguments("invalid-name", "XTSE0020")]
    [Arguments("unbound-prefix", "XTSE0280")]
    [Arguments("invalid-call-name", "XTSE0020")]
    [Arguments("unbound-call-prefix", "XTSE0280")]
    [Arguments("required-with-default", "XTSE0010")]
    [Arguments("invalid-flag", "XTSE0020")]
    [Arguments("invalid-tunnel-flag", "XTSE0020")]
    [Arguments("with-param-outside-call", "XTSE0010")]
    [Arguments("element-child", "XTSE0010")]
    [Arguments("text-child", "XTSE0010")]
    [Arguments("select-and-content", "XTSE0620")]
    [Arguments("invalid-param-name", "XTSE0020")]
    [Arguments("invalid-with-param-name", "XTSE0020")]
    [Arguments("invalid-type", "XPST0003")]
    public async Task StaticError_IsReportedWithTheConstraintOfTheRule(string scenario, string constraint)
    {
        var declarations = scenario switch
        {
            "call-unknown" => Run(Call("nope")),
            "duplicate-with-param" => Tpl("t", Seq("1"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", With("x", "1") + With("x", "2"))),
            "undeclared-with-param" => Tpl("t", Seq("1")) + Run(Call("t", With("y", "1"))),
            "missing-required" => Tpl("t", Seq("1"), "<xsl:param name=\"x\" required=\"yes\"/>") + Run(Call("t")),
            "duplicate-param" => Tpl("t", Seq("1"), "<xsl:param name=\"x\"/><xsl:param name=\"x\"/>"),
            "no-name-no-match" => "<xsl:template><xsl:sequence select=\"1\"/></xsl:template>",
            "mode-without-match" => "<xsl:template name=\"t\" mode=\"m\"/>",
            "invalid-name" => "<xsl:template name=\"1 2\"/>",
            "unbound-prefix" => "<xsl:template name=\"q:t\"/>",
            "invalid-call-name" => Run("<xsl:call-template name=\"1 2\"/>"),
            "unbound-call-prefix" => Run("<xsl:call-template name=\"q:t\"/>"),
            "required-with-default" => Tpl("t", Seq("1"), "<xsl:param name=\"x\" required=\"yes\" select=\"1\"/>"),
            "invalid-flag" => Tpl("t", Seq("1"), "<xsl:param name=\"x\" required=\"maybe\"/>"),
            "invalid-tunnel-flag" => Tpl("t", Seq("1"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", "<xsl:with-param name=\"x\" tunnel=\"maybe\"/>")),
            "with-param-outside-call" => Run("<xsl:with-param name=\"x\" select=\"1\"/>"),
            "element-child" => Tpl("t", Seq("1")) + Run(Call("t", "<xsl:text>x</xsl:text>")),
            "text-child" => Tpl("t", Seq("1")) + Run(Call("t", "x")),
            "select-and-content" => Tpl("t", Seq("1"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", $"<xsl:with-param name=\"x\" select=\"1\">{Seq("2")}</xsl:with-param>")),
            "invalid-param-name" => Tpl("t", Seq("1"), "<xsl:param name=\"1 2\"/>"),
            "invalid-with-param-name" => Tpl("t", Seq("1"))
                + Run(Call("t", "<xsl:with-param name=\"1 2\" select=\"1\"/>")),
            _ => Tpl("t", Seq("1"), "<xsl:param name=\"x\" as=\"xs:\"/>"),
        };

        var failure = Capture(() => _ = Inline(declarations, "true()"));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains(constraint);
    }

    [Test]
    [Arguments("with-param-select-fails", "FOAR0001")]
    [Arguments("with-param-type-fails", "XTTE0590")]
    [Arguments("param-default-fails", "FOAR0001")]
    [Arguments("global-read-fails", "FOAR0001")]
    public async Task RuntimeFailure_OfAParameterOrTheBody_IsAProblemOfTheRun(string scenario, string expected)
    {
        var declarations = scenario switch
        {
            "with-param-select-fails" => Tpl("t", Seq("$x"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", With("x", "1 idiv 0"))),
            "with-param-type-fails" => Tpl("t", Seq("$x"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", "<xsl:with-param name=\"x\" as=\"xs:integer\" select=\"'abc'\"/>")),
            "param-default-fails" => Tpl("t", Seq("$x"), "<xsl:param name=\"x\" select=\"1 idiv 0\"/>")
                + Run(Call("t")),
            _ => $"<xsl:variable name=\"g\" select=\"1 idiv 0\"/>{Tpl("t", Seq("$g"))}{Run(Call("t"))}",
        };
        var validator = Inline(declarations, "f:run() = 1");

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(string.Join("|", result.Issues.Select(issue => issue.Message + issue.Constraint)))
            .Contains(expected);
    }

    [Test]
    public async Task Template_WithAPrefixOfTheSchemaNamespaces_IsCalledByThatName()
    {
        var validator = Build(
            Wrap(
                Ns
                    + "<ns prefix=\"g\" uri=\"urn:g\"/>"
                    + Tpl("g:answer", Seq("9"))
                    + Run(Call("g:answer"))
                    + Rule("f:run() = 9"),
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameter_Default_WithALocalVariableInItsContent_IsConstructed()
    {
        var validator = Inline(
            Tpl(
                "t",
                Seq("$x + $y"),
                "<xsl:param name=\"x\" as=\"xs:integer\"><xsl:variable name=\"v\" select=\"4\"/>"
                    + Seq("$v")
                    + "</xsl:param><xsl:param name=\"y\" select=\"1\"/>"
            ) + Run(Call("t")),
            "f:run() = 5"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("param-select-and-content", "XTSE0620")]
    [Arguments("param-select-syntax", "XPST0003")]
    [Arguments("with-param-select-syntax", "XPST0003")]
    [Arguments("param-content-syntax", "XPST0003")]
    public async Task StaticError_InTheValueOfAParameter_IsReported(string scenario, string constraint)
    {
        var declarations = scenario switch
        {
            "param-select-and-content" => Tpl(
                "t",
                Seq("1"),
                $"<xsl:param name=\"x\" select=\"1\">{Seq("2")}</xsl:param>"
            ),
            "param-select-syntax" => Tpl("t", Seq("1"), "<xsl:param name=\"x\" select=\"1 +\"/>"),
            "with-param-select-syntax" => Tpl("t", Seq("1"), "<xsl:param name=\"x\"/>")
                + Run(Call("t", With("x", "1 +"))),
            _ => Tpl("t", Seq("1"), $"<xsl:param name=\"x\">{Seq("1 +")}</xsl:param>"),
        };

        var failure = Capture(() => _ = Inline(declarations, "true()"));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains(constraint);
    }

    [Test]
    [Arguments("no")]
    [Arguments("false")]
    [Arguments("0")]
    [Arguments("true")]
    [Arguments("1")]
    public async Task Parameter_FlagSpellings_AreAccepted(string flag)
    {
        var validator = Inline(
            Tpl("t", Seq("1"), $"<xsl:param name=\"x\" tunnel=\"{flag}\" select=\"0\"/>") + Run(Call("t")),
            "f:run() = 1"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Call_WithoutAName_IsAnErrorOfTheMissingAttribute()
    {
        var failure = Capture(() => _ = Inline(Run("<xsl:call-template/>"), "true()"));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task WithParam_WithoutAName_IsAnErrorOfTheMissingAttribute()
    {
        var failure = Capture(() =>
            _ = Inline(Tpl("t", Seq("1")) + Run(Call("t", "<xsl:with-param select=\"1\"/>")), "true()")
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task Template_WithXsParamAfterTheFirstInstruction_IsMisplaced()
    {
        var failure = Capture(() =>
            _ = Inline(Tpl("t", $"{Seq("1")}<xsl:param name=\"x\"/>") + Run(Call("t")), "true()")
        );

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains("XTSE0010");
    }

    [Test]
    public async Task Messages_OfAStaticError_NameTheTemplate()
    {
        var failure = Capture(() => _ = Inline(Run(Call("nope")), "true()"));

        await Assert.That(failure.Issues.Single().Message).Contains("nope");
    }

    [Test]
    public async Task Call_OfATemplate_InAPassingRuleReportsNothing()
    {
        var validator = Inline(Tpl("answer", Seq("1")) + Run(Call("answer")), "f:run() = 1");

        await Assert.That(Messages(Validate(validator, "<a/>"))).IsEqualTo(string.Empty);
    }
}
