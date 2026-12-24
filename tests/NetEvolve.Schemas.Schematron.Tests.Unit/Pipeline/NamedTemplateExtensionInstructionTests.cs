namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Invoking a named template with an extension instruction under <c>xslt4</c> (#2910, XSLT 4.0 draft section "Invoking Named
/// Templates using Extension Instructions"): an element in a designated extension namespace whose name is the name of a template
/// calls it, and its attributes are the parameters.
/// </summary>
public class NamedTemplateExtensionInstructionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"t\" uri=\"urn:t\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static string Principal(string body, string binding = "xslt4") =>
        Wrap(
            Ns + body,
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:t=\"urn:t\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    // A function that runs the instruction and returns what it constructs.
    private static string Schema(string template, string instruction, string test, string binding = "xslt4") =>
        Principal(
            template
                + "<xsl:function name=\"t:run\" extension-element-prefixes=\"t\">"
                + instruction
                + "</xsl:function>"
                + $"<pattern><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            binding
        );

    private static string Tpl(string parameters, string body, string name = "t:go") =>
        $"<xsl:template name=\"{name}\">{parameters}<xsl:sequence select=\"{body}\"/></xsl:template>";

    private static bool Valid(string schema) => Validate(Build(schema), "<a/>").IsValid;

    [Test]
    public async Task Instruction_WithAnXPathAttribute_PassesTheValue()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\"/>", "$x * 2"), "<t:go x=\"21\"/>", "t:run() = 42");

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithoutAttributes_CallsTheTemplate()
    {
        var schema = Schema(Tpl(string.Empty, "7"), "<t:go/>", "t:run() = 7");

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    [Arguments("yes", "true()")]
    [Arguments("true", "true()")]
    [Arguments("1", "true()")]
    [Arguments(" no ", "false()")]
    [Arguments("false", "false()")]
    [Arguments("0", "false()")]
    [Arguments("{1 = 1}", "true()")]
    public async Task Instruction_WithABooleanParameter_ReadsTheAttributeAsAnAttributeValueTemplate(
        string written,
        string expected
    )
    {
        // "{1 = 1}" is the string "true".
        var schema = Schema(
            Tpl("<xsl:param name=\"b\" as=\"xs:boolean\"/>", "$b"),
            $"<t:go b=\"{written}\"/>",
            $"t:run() = {expected}"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithABooleanParameterAndAnInvalidValue_FailsTheRun()
    {
        var schema = Schema(Tpl("<xsl:param name=\"b\" as=\"xs:boolean\"/>", "$b"), "<t:go b=\"maybe\"/>", "t:run()");

        await Assert.That(Valid(schema)).IsFalse();
    }

    [Test]
    public async Task Instruction_WithAnAtomicParameter_CastsTheAttributeValueTemplate()
    {
        // "2{1}" is the string "21"; the untyped value is cast to xs:integer.
        var schema = Schema(
            Tpl("<xsl:param name=\"n\" as=\"xs:integer\"/>", "$n + 1"),
            "<t:go n=\"2{1}\"/>",
            "t:run() = 22"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithAnAtomicParameterAndANonCastableValue_FailsTheRun()
    {
        var schema = Schema(Tpl("<xsl:param name=\"n\" as=\"xs:integer\"/>", "$n"), "<t:go n=\"abc\"/>", "t:run() = 1");

        await Assert.That(Valid(schema)).IsFalse();
    }

    [Test]
    public async Task Instruction_WithASequenceParameter_ReadsTheAttributeAsXPath()
    {
        var schema = Schema(
            Tpl("<xsl:param name=\"s\" as=\"xs:integer*\"/>", "sum($s)"),
            "<t:go s=\"(1, 2, 3)\"/>",
            "t:run() = 6"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithANonAtomicParameter_ReadsTheAttributeAsXPath()
    {
        var schema = Schema(Tpl("<xsl:param name=\"i\" as=\"item()\"/>", "$i"), "<t:go i=\"5 + 5\"/>", "t:run() = 10");

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithAnUnknownAttribute_IsXtse0680()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\"/>", "$x"), "<t:go y=\"1\"/>", "t:run() = 1");

        var failure = BuildFailure(schema);

        await Assert
            .That(failure.Issues.Select(i => i.Message))
            .Contains(m => m.Contains("'y'", System.StringComparison.Ordinal));
    }

    [Test]
    public async Task Instruction_WithoutARequiredParameter_IsRejected()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\" required=\"yes\"/>", "$x"), "<t:go/>", "t:run() = 1");

        var failure = BuildFailure(schema);

        await Assert
            .That(failure.Issues.Select(i => i.Message))
            .Contains(m => m.Contains("'x'", System.StringComparison.Ordinal));
    }

    [Test]
    public async Task Instruction_WithAStandardAttribute_IsNotAParameter()
    {
        var schema = Schema(
            Tpl("<xsl:param name=\"x\"/>", "$x"),
            "<t:go xsl:default-collation=\"http://www.w3.org/2005/xpath-functions/collation/codepoint\" x=\"3\"/>",
            "t:run() = 3"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithoutADesignatedNamespace_IsALiteralResultElement()
    {
        var schema = Principal(
            Tpl("<xsl:param name=\"x\" required=\"yes\"/>", "$x")
                + "<xsl:function name=\"t:run\"><t:go/></xsl:function>"
                + "<pattern><rule context=\"a\"><assert test=\"exists(t:run())\">Failed.</assert></rule></pattern>"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithoutATemplateOfThatName_IsNes3204()
    {
        var schema = Schema(Tpl(string.Empty, "1", "t:other"), "<t:go/>", "t:run() = 1");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues.Select(i => i.Code.ToString())).Contains("NES3204");
    }

    [Test]
    public async Task Instruction_UnderXslt3_IsNes3204()
    {
        var schema = Schema(Tpl(string.Empty, "7"), "<t:go/>", "t:run() = 7", "xslt3");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues.Select(i => i.Code.ToString())).Contains("NES3204");
    }

    [Test]
    public async Task Instruction_RegisteredByTheHost_TakesPrecedenceOverTheTemplate(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var schema = Schema(Tpl(string.Empty, "7"), "<t:go/>", "t:run() = 'host'");

        var builder = Builder(schema).WithExtensions(registry => registry.Add("urn:t", "go", _ => "host"));

        await Assert.That(Validate(await builder.BuildAsync(cancellationToken), "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Instruction_WithoutATemplateButWithAFallback_RunsTheFallback()
    {
        var schema = Schema(
            Tpl(string.Empty, "1", "t:other"),
            "<t:go><xsl:fallback><xsl:sequence select=\"5\"/></xsl:fallback></t:go>",
            "t:run() = 5"
        );

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    [Arguments("xs:boolean", "{")]
    [Arguments("xs:integer", "{")]
    [Arguments("xs:integer", "}")]
    public async Task Instruction_WithAMalformedAttributeValueTemplate_IsRejected(string type, string value)
    {
        var schema = Schema(
            Tpl($"<xsl:param name=\"p\" as=\"{type}\"/>", "$p"),
            $"<t:go p=\"{value}\"/>",
            "exists(t:run())"
        );

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Instruction_WithAnInvalidExpression_IsRejected()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\"/>", "$x"), "<t:go x=\"1 +\"/>", "exists(t:run())");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Instruction_WithAnAttributeInANamespace_SuppliesAParameterOfThatName()
    {
        var schema = Schema(Tpl("<xsl:param name=\"t:x\"/>", "$t:x + 1"), "<t:go t:x=\"4\"/>", "t:run() = 5");

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithAnOptionalItemParameter_ReadsTheAttributeAsXPath()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\" as=\"item()?\"/>", "$x"), "<t:go x=\"1 + 1\"/>", "t:run() = 2");

        await Assert.That(Valid(schema)).IsTrue();
    }

    [Test]
    public async Task Instruction_WithATunnelParameter_CannotSupplyIt()
    {
        var schema = Schema(Tpl("<xsl:param name=\"x\" tunnel=\"yes\"/>", "1"), "<t:go x=\"1\"/>", "t:run() = 1");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues).IsNotEmpty();
    }
}
