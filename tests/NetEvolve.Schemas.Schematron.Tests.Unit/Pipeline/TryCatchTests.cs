namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:try</c> and <c>xsl:catch</c> (XSLT 3.0 section 8.3, #21): the real XPath evaluator and the public builder. A caught dynamic
/// error drops the output of the try body and runs the first matching catch with the <c>err:</c> variables; a limit violation and a
/// denied resource are not caught.
/// </summary>
public class TryCatchTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Err = "http://www.w3.org/2005/xqt-errors";
    private const string Xs = "http://www.w3.org/2001/XMLSchema";
    private const string Schema = "file:///schemas/rules.sch";

    private static ISchematronValidator Inline(
        string content,
        string test,
        FakeResources? files = null,
        ValidationLimits? limits = null
    )
    {
        var builder = SchemaValidator.ForSchematron(
            Wrap(
                $"<ns prefix=\"err\" uri=\"{Err}\"/><ns prefix=\"xs\" uri=\"{Xs}\"/>"
                    + $"<xsl:variable name=\"t\">{content}</xsl:variable>"
                    + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:err=\"{Err}\" xmlns:xs=\"{Xs}\""
            ),
            Schema
        );
        if (files is not null)
        {
            _ = builder.WithResolver(files);
        }

        if (limits is not null)
        {
            _ = builder.WithLimits(limits);
        }

        return builder.Build();
    }

    private static async Task AssertValueAsync(string content, string expected, FakeResources? files = null)
    {
        var result = Validate(Inline(content, $"string($t) = '{expected}'", files), "<a/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    private static string Try(string body, string catches, string attributes = "") =>
        $"<xsl:try{attributes}>{body}{catches}</xsl:try>";

    private static string Catch(string body, string attributes = "") => $"<xsl:catch{attributes}>{body}</xsl:catch>";

    private static string Value(string select) => $"<xsl:value-of select=\"{select}\"/>";

    [Test]
    public async Task Try_WithoutError_KeepsTheOutput() =>
        await AssertValueAsync(Try(Value("'a'"), Catch(Value("'c'"))), "a");

    [Test]
    public async Task Try_WithAnError_RollsBackAndRunsTheCatch() =>
        await AssertValueAsync(Try(Value("'a'") + Value("1 idiv 0") + Value("'b'"), Catch(Value("'c'"))), "c");

    [Test]
    public async Task Try_RollbackOutputNo_KeepsThePartialOutput() =>
        await AssertValueAsync(
            Try(Value("'a'") + Value("1 idiv 0"), Catch(Value("'c'")), " rollback-output=\"no\""),
            "ac"
        );

    [Test]
    public async Task Try_SelectAttribute_IsTheTryBody() =>
        await AssertValueAsync("<xsl:try select=\"1 idiv 0\"><xsl:catch select=\"'c'\"/></xsl:try>", "c");

    [Test]
    public async Task Try_ElementOutput_IsRolledBack() =>
        await AssertValueAsync(Try("<e xmlns=\"\">x</e>" + Value("1 idiv 0"), Catch(Value("'c'"))), "c");

    [Test]
    public async Task Try_ElementOutput_IsKeptWhenNothingFails()
    {
        var result = Validate(Inline(Try("<e xmlns=\"\">x</e>", Catch(Value("'c'"))), "$t/e = 'x'"), "<a/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Try_RollbackOutputNo_AttributeLandsOnTheEnclosingElement()
    {
        var content =
            "<e xmlns=\"\">"
            + Try("<xsl:attribute name=\"x\">1</xsl:attribute>", Catch(Value("'c'")), " rollback-output=\"no\"")
            + "</e>";

        var result = Validate(Inline(content, "$t/e/@x = '1'"), "<a/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Try_Rollback_AttributeInTheBody_IsTheUnsupportedConstructError()
    {
        var content =
            "<e xmlns=\"\">" + Try("<xsl:attribute name=\"x\">1</xsl:attribute>", Catch(Value("'c'"))) + "</e>";

        var result = Validate(Inline(content, "$t/e/@x = '1'"), "<a/>");

        await Assert.That(result.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }

    [Test]
    public async Task Catch_ErrCode_IsTheQNameOfTheError() =>
        await AssertValueAsync(
            Try(
                Value("1 idiv 0"),
                Catch(
                    Value(
                        $"if ($err:code eq xs:QName('err:FOAR0001') and namespace-uri-from-QName($err:code) = '{Err}') then 'ok' else 'bad'"
                    )
                )
            ),
            "ok"
        );

    [Test]
    public async Task Catch_ErrDescription_IsTheMessage() =>
        await AssertValueAsync(
            Try(Value("1 idiv 0"), Catch(Value("if (string-length($err:description) gt 0) then 'ok' else 'bad'"))),
            "ok"
        );

    [Test]
    public async Task Catch_ErrorRaisedByTheStylesheet_KeepsItsNamespaceAndDescription() =>
        await AssertValueAsync(
            Try(
                Value("error(QName('urn:x', 'E1'), 'it''s bad')"),
                Catch(Value("'no'"), " errors=\"err:E1\"")
                    + Catch(
                        Value(
                            "if (namespace-uri-from-QName($err:code) = 'urn:x' and local-name-from-QName($err:code) = 'E1' and contains($err:description, 'it''s bad')) then 'ok' else 'bad'"
                        ),
                        " errors=\"Q{urn:x}E1\""
                    )
            ),
            "ok"
        );

    [Test]
    public async Task Catch_ErrValueAndAdditional_AreEmpty() =>
        await AssertValueAsync(
            Try(
                Value("1 idiv 0"),
                Catch(Value("if (empty($err:value) and empty($err:additional)) then 'ok' else 'bad'"))
            ),
            "ok"
        );

    [Test]
    public async Task Catch_ErrModule_IsTheSystemIdOfTheError() =>
        await AssertValueAsync(
            Try(Value("1 idiv 0"), Catch(Value($"if ($err:module = '{Schema}') then 'ok' else 'bad'"))),
            "ok"
        );

    [Test]
    public async Task Catch_ErrLineAndColumn_AreIntegersWhenTheLocationIsKnown() =>
        await AssertValueAsync(
            Try(
                Value("1 idiv 0"),
                Catch(
                    Value(
                        "if (every $v in ($err:line-number, $err:column-number) satisfies ($v instance of xs:integer and $v ge 1)) then 'ok' else 'bad'"
                    )
                )
            ),
            "ok"
        );

    [Test]
    public async Task Catch_ErrorsAttribute_FirstMatchingCatchRuns() =>
        await AssertValueAsync(
            Try(
                Value("1 idiv 0"),
                Catch(Value("'a'"), " errors=\"err:FORG0001\"")
                    + Catch(Value("'b'"), " errors=\"err:FOAR0001 err:FOAR0002\"")
                    + Catch(Value("'c'"))
            ),
            "b"
        );

    [Test]
    [Arguments("*")]
    [Arguments("err:*")]
    [Arguments("*:FOAR0001")]
    [Arguments("Q{http://www.w3.org/2005/xqt-errors}FOAR0001")]
    public async Task Catch_ErrorsAttribute_NameTestsMatch(string errors) =>
        await AssertValueAsync(Try(Value("1 idiv 0"), Catch(Value("'c'"), $" errors=\"{errors}\"")), "c");

    [Test]
    public async Task Try_FallbackChild_IsIgnored() =>
        await AssertValueAsync(
            "<xsl:try><xsl:fallback>x</xsl:fallback>" + Value("'a'") + Catch(Value("'c'")) + "</xsl:try>",
            "a"
        );

    [Test]
    public async Task Try_CatchExcludedByUseWhen_IsDropped() =>
        await AssertValueAsync(
            "<xsl:try>"
                + Value("1 idiv 0")
                + Catch(Value("'x'"), " use-when=\"false()\"")
                + Catch(Value("'c'"))
                + "</xsl:try>",
            "c"
        );

    [Test]
    public async Task Catch_UndeclaredPrefixInErrors_FailsTheCompilation() =>
        await Assert
            .That(() => Inline(Try(Value("1"), Catch(Value("'c'"), " errors=\"nope:X\"")), "true()"))
            .Throws<SchemaCompilationException>()
            .WithMessageContaining("The prefix 'nope' in the errors attribute", StringComparison.Ordinal);

    [Test]
    public async Task Try_NoMatchingCatch_ReportsTheError()
    {
        var result = Validate(
            Inline(Try(Value("1 idiv 0"), Catch(Value("'c'"), " errors=\"err:FORG0001\"")), "string($t) = ''"),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Constraint == "FOAR0001")).IsTrue();
    }

    [Test]
    public async Task Try_Nested_RethrownErrorReachesTheOuterCatch() =>
        await AssertValueAsync(Try(Try(Value("1 idiv 0"), Catch(Value("2 idiv 0"))), Catch(Value("'outer'"))), "outer");

    [Test]
    public async Task Try_MissingDocument_IsCaught() =>
        await AssertValueAsync(
            Try(Value("string(doc('missing.xml'))"), Catch(Value("'c'"), " errors=\"err:FODC0002\"")),
            "c",
            new FakeResources().Add("file:///schemas/codes.xml", "<codes/>")
        );

    [Test]
    public async Task Try_DeniedResource_IsNotCaught()
    {
        var result = Validate(
            Inline(Try(Value("string(doc('codes.xml'))"), Catch(Value("'c'"))), "string($t) = ''"),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Constraint == "FODC0002")).IsTrue();
    }

    [Test]
    public async Task Try_ResourceLimit_IsNotCaught()
    {
        var large = "<codes>" + new string('x', 3000) + "</codes>";
        var result = Validate(
            Inline(
                Try(Value("string(doc('large.xml'))"), Catch(Value("'c'"))),
                "string($t) = ''",
                new FakeResources().Add("file:///schemas/large.xml", large),
                ValidationLimits.Default.WithMaxResourceSize(2000)
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceSizeLimitExceeded);
    }
}
