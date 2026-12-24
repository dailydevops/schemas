namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XSLT 4.0 additions to <c>xsl:function</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, sections "Function Name and Arity" and
/// "Parameters", #2898, design #51): optional parameters, arity ranges, no-namespace names of private functions, and the <c>cache</c>
/// attribute. Under <c>xslt3</c> nothing changes.
/// </summary>
public class FunctionXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static string Principal(string body, string test, string binding = "xslt4") =>
        Wrap(
            Ns
                + body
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

    private static async Task AssertBuildError(string principal, string constraint)
    {
        var failure = BuildFailure(principal);
        var text = string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}"));

        await Assert
            .That(failure.Issues.Any(issue => (issue.Constraint ?? string.Empty) == constraint))
            .IsTrue()
            .Because(text);
    }

    private const string Add =
        "<xsl:function name=\"f:add\" as=\"xs:integer\"><xsl:param name=\"a\" as=\"xs:integer\"/>"
        + "<xsl:param name=\"b\" as=\"xs:integer\" required=\"no\" select=\"10\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>";

    // ---- optional parameters

    [Test]
    public async Task Optional_OmittedArgument_TakesTheSelectDefault() =>
        await AssertValid(Principal(Add, "f:add(1) = 11 and f:add(1, 2) = 3"));

    [Test]
    public async Task Optional_OmittedArgument_TakesTheContentDefault() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:add\"><xsl:param name=\"a\" as=\"xs:integer\"/><xsl:param name=\"b\" as=\"xs:integer\" required=\"no\"><xsl:sequence select=\"20\"/></xsl:param>"
                    + "<xsl:sequence select=\"$a + $b\"/></xsl:function>",
                "f:add(1) = 21"
            )
        );

    [Test]
    public async Task Optional_WithoutDefault_IsTheEmptySequence() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:n\"><xsl:param name=\"a\" required=\"no\"/><xsl:sequence select=\"count($a)\"/></xsl:function>",
                "f:n() = 0 and f:n(1) = 1"
            )
        );

    [Test]
    public async Task Optional_EmptyDefault_AgainstAType_FailsTheRun() =>
        await AssertInvalid(
            Principal(
                "<xsl:function name=\"f:n\"><xsl:param name=\"a\" as=\"xs:integer\" required=\"no\"/><xsl:sequence select=\"1\"/></xsl:function>",
                "exists(f:n()) or empty(f:n())"
            )
        );

    [Test]
    public async Task Optional_Default_ReadsTheFocusOfTheCaller() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:name\"><xsl:param name=\"n\" required=\"no\" select=\"name(.)\"/><xsl:sequence select=\"$n\"/></xsl:function>",
                "f:name() = 'a' and (b[f:name() = 'b'])"
            )
        );

    [Test]
    public async Task Optional_Default_ReadsTheFocusOfTheCallerInAPredicate() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:pos\"><xsl:param name=\"p\" required=\"no\" select=\"position()\"/><xsl:sequence select=\"$p\"/></xsl:function>",
                "count(*[f:pos() = 2]) = 1 and count(*[f:pos() = 1]) = 1"
            ),
            "<a><b/><b/></a>"
        );

    [Test]
    public async Task Optional_Default_ReadsAGlobalVariable() =>
        await AssertValid(
            Principal(
                "<xsl:variable name=\"base\" select=\"100\"/><xsl:function name=\"f:g\"><xsl:param name=\"x\" required=\"no\" select=\"$base\"/><xsl:sequence select=\"$x\"/></xsl:function>",
                "f:g() = 100"
            )
        );

    [Test]
    public async Task Optional_Default_ReadingAnEarlierParameter_IsRejected() =>
        await Assert
            .That(
                BuildFailure(
                    Principal(
                        "<xsl:function name=\"f:g\"><xsl:param name=\"a\"/><xsl:param name=\"b\" required=\"no\" select=\"$a\"/><xsl:sequence select=\"$b\"/></xsl:function>",
                        "f:g(1) = 1"
                    )
                ).Issues.Count
            )
            .IsGreaterThan(0);

    [Test]
    public async Task Optional_Default_WithoutRequiredNo_IsXtse0760() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"f:g\"><xsl:param name=\"a\" select=\"1\"/><xsl:sequence select=\"$a\"/></xsl:function>",
                "f:g(1) = 1"
            ),
            "XTSE0760"
        );

    [Test]
    public async Task Optional_RequiredValueIsNotYesOrNo_IsRejected() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"f:g\"><xsl:param name=\"a\" required=\"maybe\"/><xsl:sequence select=\"1\"/></xsl:function>",
                "f:g(1) = 1"
            ),
            "XTSE0020"
        );

    [Test]
    public async Task Optional_BeforeARequiredParameter_NeedsAllArgumentsUpToIt() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:g\"><xsl:param name=\"a\" required=\"no\" select=\"1\"/><xsl:param name=\"b\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>",
                "f:g(2, 3) = 5"
            )
        );

    [Test]
    public async Task Optional_BeforeARequiredParameter_CallWithOneArgument_IsNotAvailable() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"f:g\"><xsl:param name=\"a\" required=\"no\" select=\"1\"/><xsl:param name=\"b\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>",
                "f:g(2) = 2"
            ),
            "XPST0017"
        );

    [Test]
    public async Task Optional_CallWithTooManyArguments_IsNotAvailable() =>
        await AssertBuildError(Principal(Add, "f:add(1, 2, 3) = 6"), "XPST0017");

    [Test]
    public async Task Optional_FunctionReference_ResolvesEveryArityOfTheRange() =>
        await AssertValid(Principal(Add, "(f:add#1)(1) = 11 and (f:add#2)(1, 2) = 3"));

    [Test]
    public async Task Optional_PartialApplication_UsesTheDefault() =>
        await AssertValid(Principal(Add, "f:add(?)(1) = 11"));

    [Test]
    public async Task Optional_UnderXslt3_IsRejectedAsBefore() =>
        await AssertBuildError(Principal(Add, "f:add(1) = 11", "xslt3"), "XTSE0760");

    // ---- arity ranges

    [Test]
    public async Task Ranges_ThatDoNotOverlap_Coexist() =>
        await AssertValid(
            Principal(
                Add
                    + "<xsl:function name=\"f:add\" as=\"xs:integer\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/><xsl:param name=\"c\"/><xsl:sequence select=\"$a + $b + $c\"/></xsl:function>",
                "f:add(1, 2, 3) = 6 and f:add(1) = 11"
            )
        );

    [Test]
    public async Task Ranges_ThatOverlapAtTheSamePrecedence_AreXtse0770() =>
        await AssertBuildError(
            Principal(
                Add
                    + "<xsl:function name=\"f:add\" as=\"xs:integer\"><xsl:param name=\"a\"/><xsl:sequence select=\"1\"/></xsl:function>",
                "f:add(1) = 1"
            ),
            "XTSE0770"
        );

    // ---- no-namespace names

    [Test]
    public async Task NoNamespace_PrivateFunction_IsCalledWithoutPrefix() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"twice\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>",
                "twice(4) = 8"
            )
        );

    [Test]
    public async Task NoNamespace_ExplicitPrivate_IsAccepted() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"twice\" visibility=\"private\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>",
                "twice(4) = 8"
            )
        );

    [Test]
    public async Task NoNamespace_PublicFunction_IsXtse0740() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"twice\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>",
                "twice(4) = 8"
            ),
            "XTSE0740"
        );

    [Test]
    public async Task NoNamespace_Function_PrecedesTheFnFunctionOfTheSameArity() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"round\"><xsl:param name=\"v\"/><xsl:param name=\"p\" required=\"no\" select=\"0\"/><xsl:sequence select=\"-1\"/></xsl:function>",
                "round(2.5) = -1 and round(2.5, 0) = -1"
            )
        );

    [Test]
    public async Task NoNamespace_Function_OfAnotherArity_FallsThroughToFn() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"abs\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/><xsl:sequence select=\"0\"/></xsl:function>",
                "abs(-3) = 3 and abs(1, 2) = 0"
            )
        );

    [Test]
    public async Task NoNamespace_UnderXslt3_IsXtse0740() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"twice\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>",
                "true()",
                "xslt3"
            ),
            "XTSE0740"
        );

    // ---- cache

    [Test]
    public async Task Cache_YesAndNo_AreAcceptedAndDoNotChangeTheResult() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:c\" cache=\"yes\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>"
                    + "<xsl:function name=\"f:d\" cache=\"no\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>",
                "f:c(1) = 1 and f:c(1) = 1 and f:d(2) = 2"
            )
        );

    [Test]
    public async Task Cache_OtherValue_IsRejected() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"f:c\" cache=\"maybe\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>",
                "f:c(1) = 1"
            ),
            "XTSE0020"
        );

    [Test]
    public async Task Cache_UnderXslt3_IsNotReadAsBefore() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:c\" cache=\"maybe\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>",
                "f:c(1) = 1",
                "xslt3"
            )
        );

    // ---- overriding and overlapping ranges

    private static string Module(string body) =>
        $"<xsl:stylesheet version=\"4.0\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">{body}</xsl:stylesheet>";

    private static ISchematronValidator Schema(string principal, params (string Uri, string Body)[] modules)
    {
        var resolver = new InMemoryResourceResolver();
        foreach (var (uri, body) in modules)
        {
            _ = resolver.Add("file:///" + uri, Encoding.UTF8.GetBytes(Module(body)));
        }

        return Builder(principal).WithResolver(resolver).BuildNow();
    }

    private static SchemaCompilationException SchemaFailure(
        string principal,
        params (string Uri, string Body)[] modules
    ) => Capture(() => _ = Schema(principal, modules));

    private const string AddRange12 =
        "<xsl:function name=\"f:add\"><xsl:param name=\"a\"/><xsl:param name=\"b\" required=\"no\" select=\"10\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>";
    private const string AddRange1 =
        "<xsl:function name=\"f:add\"><xsl:param name=\"a\"/><xsl:sequence select=\"$a + 100\"/></xsl:function>";
    private const string AddRange2 =
        "<xsl:function name=\"f:add\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/><xsl:sequence select=\"$a + $b + 1000\"/></xsl:function>";

    [Test]
    public async Task Import_HigherPrecedenceWithTheWholeRange_EclipsesTheImportedFunction()
    {
        var result = Validate(
            Schema(
                Principal("<xsl:import href=\"lib.xsl\"/>" + AddRange12, "f:add(1) = 11 and f:add(1, 2) = 3"),
                ("lib.xsl", AddRange1)
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Import_HigherPrecedenceWithPartOfTheRange_IsXtse0769()
    {
        var failure = SchemaFailure(
            Principal("<xsl:import href=\"lib.xsl\"/>" + AddRange1, "true()"),
            ("lib.xsl", AddRange12)
        );

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0769")).IsTrue();
    }

    [Test]
    public async Task Ranges_ThatOverlapAnEarlierFunctionAtTheSamePrecedence_AreXtse0770WhateverTheOrder() =>
        await AssertBuildError(Principal(AddRange1 + AddRange2 + AddRange12, "true()"), "XTSE0770");

    [Test]
    public async Task Import_OneFunctionEclipsesTwoImportedOnes()
    {
        var result = Validate(
            Schema(
                Principal("<xsl:import href=\"lib.xsl\"/>" + AddRange12, "f:add(1) = 11"),
                ("lib.xsl", AddRange1 + AddRange2)
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // ---- focus

    [Test]
    public async Task Optional_Default_OfAFunctionReference_ReadsTheFocusOfTheDynamicCall() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"f:name\"><xsl:param name=\"n\" required=\"no\" select=\"name(.)\"/><xsl:sequence select=\"$n\"/></xsl:function>",
                "(let $f := f:name#0 return b ! $f()) = 'a'"
            )
        );

    [Test]
    public async Task Predicate_WithANoNamespaceOverrideOfABooleanFunction_StillSeesThePosition() =>
        await AssertValid(
            Principal(
                "<xsl:function name=\"contains\"><xsl:param name=\"a\"/><xsl:param name=\"p\" required=\"no\" select=\"last() - position() + 1\"/><xsl:sequence select=\"$p\"/></xsl:function>",
                "count(*[contains('x')]) = 1"
            ),
            "<a><b/><b/><b/></a>"
        );

    // ---- variadic

    [Test]
    public async Task Variadic_IsNotInThePinnedDraft_AndIsRejected() =>
        await Assert
            .That(
                BuildFailure(
                    Principal(
                        "<xsl:function name=\"f:v\" variadic=\"yes\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>",
                        "true()"
                    )
                ).Issues.Count
            )
            .IsGreaterThan(0);
}
