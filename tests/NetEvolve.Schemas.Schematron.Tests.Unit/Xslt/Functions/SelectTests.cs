namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:select</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "The xsl:select Instruction", #2883, design #51). The
/// expression is the text content of the element; under <c>xslt3</c> the element stays unsupported.
/// </summary>
public class SelectTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static string Schema(string binding, string body, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:param name=\"n\"/>"
                + body
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string body, string test) =>
        Validate(Build(Schema("xslt4", body, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_Select_ReturnsTheValueOfTheExpression() =>
        await Assert.That(IsValid("<xsl:select>$n + 1</xsl:select>", "f:run(41) = 42")).IsTrue();

    [Test]
    public async Task Xslt4_Select_ReturnsASequence() =>
        await Assert.That(IsValid("<xsl:select>(1, 2, 3)</xsl:select>", "count(f:run(0)) = 3")).IsTrue();

    [Test]
    public async Task Xslt4_Select_KeepsBothKindsOfQuotesAndTheSpecialCharactersUnescaped() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:select><![CDATA[if ($n < 2) then \"it's\" else 'no']]></xsl:select>",
                    "f:run(1) = &quot;it's&quot;"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Select_AcceptsAnExpressionOnSeveralLines() =>
        await Assert.That(IsValid("<xsl:select>\n   $n\n     * 2\n</xsl:select>", "f:run(4) = 8")).IsTrue();

    [Test]
    public async Task Xslt4_Select_IsNotASequenceConstructor_CurlyBracesNeedNoEscaping() =>
        await Assert.That(IsValid("<xsl:select>map { 'a': $n }?a</xsl:select>", "f:run(5) = 5")).IsTrue();

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Xslt4_Select_WithoutExpression_ReturnsTheEmptySequence(string content) =>
        await Assert.That(IsValid($"<xsl:select>{content}</xsl:select>", "empty(f:run(1))")).IsTrue();

    [Test]
    public async Task Xslt4_Select_IgnoresTheFallbackChildren() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:select> <xsl:fallback><xsl:sequence select=\"'fallback'\"/></xsl:fallback></xsl:select>",
                    "empty(f:run(1))"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Select_TheExpressionFollowsTheFallbackChild() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:select><xsl:fallback><xsl:sequence select=\"'fallback'\"/></xsl:fallback>$n</xsl:select>",
                    "f:run(7) = 7"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Select_WithAsConvertsTheValueByTheCoercionRules() =>
        await Assert
            .That(IsValid("<xsl:select as=\"xs:double\">$n</xsl:select>", "f:run(3) instance of xs:double"))
            .IsTrue();

    [Test]
    public async Task Xslt4_Select_ValueThatDoesNotMatchAs_IsNotValid()
    {
        var validator = Build(Schema("xslt4", "<xsl:select as=\"xs:integer\">'text'</xsl:select>", "f:run(1) = 1"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Xslt4_Select_WithATypeThatIsNotValid_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Schema("xslt4", "<xsl:select as=\"xs:integer+ +\">1</xsl:select>", "true()").AsSpan(),
                    SchemaSystemId
                )
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Xslt4_Select_WithAnExpressionThatIsNotValid_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(Schema("xslt4", "<xsl:select>1 +</xsl:select>", "true()").AsSpan(), SchemaSystemId)
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Xslt4_Select_WithAnElementThatIsNotFallback_FailsTheBuild()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(
                    Schema("xslt4", "<xsl:select>1<xsl:sequence select=\"2\"/></xsl:select>", "true()").AsSpan(),
                    SchemaSystemId
                )
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
    }

    [Test]
    public async Task Xslt3_Select_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = Capture(() =>
            _ = SchemaValidator
                .ForSchematron(Schema("xslt3", "<xsl:select>1</xsl:select>", "true()").AsSpan(), SchemaSystemId)
                .Build()
        );

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues[0].Message).IsEqualTo("The XSLT element 'xsl:select' is not supported.");
    }
}
