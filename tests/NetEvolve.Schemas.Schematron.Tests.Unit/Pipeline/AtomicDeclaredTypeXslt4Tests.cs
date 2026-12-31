namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XPath 4.0 coercion rules for a variable or parameter whose <see langword="as"/> is <c>xs:string</c>, <c>xs:boolean</c>,
/// <c>xs:double</c>, or <c>xs:integer</c> and that has a <see langword="select"/>, under the <c>xslt4</c> binding. Other bindings do not coerce.
/// </summary>
public class AtomicDeclaredTypeXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Xs = "http://www.w3.org/2001/XMLSchema";

    private static string Principal(string body, string test, string binding = "xslt4") =>
        Wrap(
            $"<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xsd\" uri=\"{Xs}\"/>"
                + body
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xsd=\"{Xs}\""
        );

    private static string Function(string body) => $"<xsl:function name=\"f:v\">{body}</xsl:function>";

    private static async Task AssertValid(string principal)
    {
        var result = Validate(Build(principal), "<a n=\"7\"/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertInvalid(string principal) =>
        await Assert.That(Validate(Build(principal), "<a n=\"7\"/>").IsValid).IsFalse();

    [Test]
    public async Task LocalVariable_WholeDecimal_BecomesInteger() =>
        await AssertValid(
            Principal(
                Function(
                    "<xsl:variable name=\"x\" as=\"xsd:integer\" select=\"10.\"/><xsl:sequence select=\"$x instance of xsd:integer\"/>"
                ),
                "f:v()"
            )
        );

    [Test]
    public async Task LocalVariable_Integer_BecomesDouble() =>
        await AssertValid(
            Principal(
                Function(
                    "<xsl:variable name=\"x\" as=\"xsd:double\" select=\"1\"/><xsl:sequence select=\"$x instance of xsd:double\"/>"
                ),
                "f:v()"
            )
        );

    [Test]
    [Arguments("xsl:variable")]
    [Arguments("xsl:param")]
    public async Task Global_WholeDecimal_BecomesInteger(string element) =>
        await AssertValid(
            Principal($"<{element} name=\"x\" as=\"xsd:integer\" select=\"10.\"/>", "$x instance of xsd:integer")
        );

    [Test]
    public async Task StaticVariable_WholeDecimal_BecomesInteger() =>
        await AssertValid(
            Principal(
                "<xsl:variable name=\"x\" static=\"yes\" as=\"xsd:integer\" select=\"10.\"/>",
                "$x instance of xsd:integer"
            )
        );

    [Test]
    public async Task IterateParameter_WholeDecimal_BecomesInteger() =>
        await AssertValid(
            Principal(
                Function(
                    "<xsl:iterate select=\"1 to 2\"><xsl:param name=\"x\" as=\"xsd:integer\" select=\"10.\"/>"
                        + "<xsl:on-completion><xsl:sequence select=\"$x instance of xsd:integer\"/></xsl:on-completion></xsl:iterate>"
                ),
                "f:v()"
            )
        );

    [Test]
    [Arguments("value=\"10.\"")]
    [Arguments("value=\"xsd:decimal('10')\"")]
    [Arguments("value=\"5. + 5\"")]
    public async Task Let_WholeDecimal_BecomesInteger(string value) =>
        await AssertValid(Principal($"<let name=\"x\" as=\"xsd:integer\" {value}/>", "$x instance of xsd:integer"));

    [Test]
    public async Task UntypedAttribute_IsCastToTheType() =>
        await AssertValid(
            Principal(
                "<pattern id=\"q\"><rule context=\"a\"><let name=\"x\" as=\"xsd:integer\" value=\"@n\"/>"
                    + "<assert test=\"$x = 7 and $x instance of xsd:integer\">Failed.</assert></rule></pattern>",
                "true()"
            )
        );

    [Test]
    [Arguments("10.5")]
    [Arguments("()")]
    [Arguments("'10'")]
    public async Task LocalVariable_ValueThatCannotBeCoerced_FailsTheRun(string select) =>
        await AssertInvalid(
            Principal(
                Function(
                    $"<xsl:variable name=\"x\" as=\"xsd:integer\" select=\"{select}\"/><xsl:sequence select=\"true()\"/>"
                ),
                "f:v()"
            )
        );

    [Test]
    public async Task Let_FractionalConstant_FailsTheRun() =>
        await AssertInvalid(Principal("<let name=\"x\" as=\"xsd:integer\" value=\"10.5\"/>", "exists($x)"));

    [Test]
    public async Task LocalVariable_UnderXslt3_DoesNotCoerce() =>
        await AssertInvalid(
            Principal(
                Function(
                    "<xsl:variable name=\"x\" as=\"xsd:integer\" select=\"10.\"/><xsl:sequence select=\"true()\"/>"
                ),
                "f:v()",
                "xslt3"
            )
        );

    [Test]
    public async Task Let_DecimalConstant_UnderXslt3_IsABuildError()
    {
        var failure = BuildFailure(
            Principal("<let name=\"x\" as=\"xsd:integer\" value=\"10.\"/>", "exists($x)", "xslt3")
        );

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XPTY0004")).IsTrue();
    }

    [Test]
    [Arguments("1e1 + 0")]
    [Arguments("xsd:float('10') + 0")]
    public async Task Let_WholeDoubleOrFloat_FailsTheRun(string value) =>
        await AssertInvalid(Principal($"<let name=\"x\" as=\"xsd:integer\" value=\"{value}\"/>", "exists($x)"));

    [Test]
    [Arguments("1e1")]
    [Arguments("xsd:float('10')")]
    public async Task Let_DoubleOrFloatConstant_IsABuildError(string value)
    {
        var failure = BuildFailure(Principal($"<let name=\"x\" as=\"xsd:integer\" value=\"{value}\"/>", "exists($x)"));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task Let_WholeDecimal_AsLong_IsAccepted() =>
        await AssertValid(Principal("<let name=\"x\" as=\"xsd:long\" value=\"10.\"/>", "$x instance of xsd:long"));

    [Test]
    public async Task Global_XsBoundToAForeignNamespace_StillCoerces() =>
        await AssertValid(
            Principal(
                "<ns prefix=\"xs\" uri=\"urn:other\"/><xsl:variable name=\"x\" as=\"xsd:integer\" select=\"10.\"/>",
                "$x instance of xsd:integer"
            )
        );
}
