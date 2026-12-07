namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Dynamic module (#68): the functions run through the opt-in switch of <c>xsl:evaluate</c>.</summary>
public class ExsltDynamicTests
{
    private const string SystemId = "file:///schemas/rules.sch";
    private const string Dyn = "<ns prefix=\"dyn\" uri=\"http://exslt.org/dynamic\"/>";
    private const string Instance = "<a><b>3</b><b>1</b><b>2</b></a>";
    private static readonly SchematronCompileOptions Enabled = new(allowDynamicEvaluation: true);

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Dyn}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    private static ValidationResult Run(string test, string instance, SchematronCompileOptions? options)
    {
        var validator = SchemaValidator
            .ForSchematron(Schema("exslt", test).AsSpan(), SystemId, options ?? new SchematronCompileOptions())
            .Build();
        return Validate(validator, instance);
    }

    [Test]
    [Arguments("dyn:evaluate('count(b)') = 3")]
    [Arguments("dyn:evaluate('b[2]') = '1'")]
    [Arguments("dyn:evaluate('1 + 2') = 3")]
    [Arguments("string-join(dyn:map(b, 'string(. * 2)'), ',') = '6,2,4'")]
    [Arguments("count(dyn:map(b, '..')) = 3")]
    [Arguments("count(dyn:map((), '.')) = 0")]
    [Arguments("dyn:sum(b, '.') = 6")]
    [Arguments("dyn:sum(b, '. * 2') = 12")]
    [Arguments("dyn:sum((), '.') = 0")]
    [Arguments("dyn:min(b, '.') = 1")]
    [Arguments("dyn:max(b, '.') = 3")]
    [Arguments("string(dyn:min((), '.')) = 'NaN'")]
    [Arguments("string(dyn:max((), '.')) = 'NaN'")]
    [Arguments("string(dyn:max(b, 'if (. = 1) then &quot;x&quot; else .')) = 'NaN'")]
    [Arguments("dyn:sum(b, '. = 1') = 1")]
    [Arguments("dyn:sum(b, 'count(*)') = 0")]
    [Arguments("dyn:sum(b, '. * 1e0') = 6")]
    [Arguments("dyn:sum(b, '1.5') = 4.5")]
    [Arguments("dyn:sum(b, '&quot;4&quot;') = 12")]
    [Arguments("string(dyn:sum(b, '()')) = 'NaN'")]
    [Arguments("string(dyn:min(b, '()')) = 'NaN'")]
    [Arguments("string(dyn:sum(b, '&quot;x&quot;')) = 'NaN'")]
    [Arguments("string(dyn:min(b, 'if (. = 1) then &quot;x&quot; else .')) = 'NaN'")]
    [Arguments("dyn:min(b, '-.') = -3")]
    [Arguments("dyn:max(b, '-.') = -1")]
    [Arguments("count(dyn:closure((), 'b')) = 0")]
    [Arguments("count(dyn:closure(., 'b')) = 3")]
    public async Task Dynamic_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var result = Run(test, Instance, Enabled);

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Closure_FollowsTheExpressionToTheFixedPoint()
    {
        var result = Run("count(dyn:closure(b, 'b')) = 2", "<a><b><b><b/></b></b></a>", Enabled);

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Closure_OfACycle_ReturnsEachNodeOnce()
    {
        var result = Run("count(dyn:closure(b, '(., ..)')) = 3", "<a><b/></a>", Enabled);

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("dyn:evaluate('1')")]
    [Arguments("count(dyn:map(b, '.'))")]
    [Arguments("dyn:sum(b, '.')")]
    [Arguments("dyn:min(b, '.')")]
    [Arguments("dyn:max(b, '.')")]
    [Arguments("count(dyn:closure(b, '.'))")]
    public async Task Dynamic_Function_WithTheSwitchOff_RaisesTheDisabledError(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 1", Instance, null);

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains("dynamic evaluation is disabled");
    }

    [Test]
    public async Task Dynamic_Function_BeyondTheLengthLimit_RaisesAnError()
    {
        var result = Run("dyn:evaluate('count(b) + 0') = 3", Instance, new(true, maxDynamicExpressionLength: 5));

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains("limit");
    }

    [Test]
    public async Task Dynamic_Function_WithAnInvalidExpression_RaisesAnError()
    {
        var result = Run("dyn:evaluate('count(') = 3", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES3301");
    }

    [Test]
    [Arguments("count(dyn:closure(b, '1'))")]
    [Arguments("count(dyn:closure(b, '(b, 1)'))")]
    public async Task Closure_OfNonNodes_RaisesAnError(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 0", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains("nodes only");
    }

    [Test]
    [Arguments("count(dyn:map(b, '&quot;a&quot; + 1'))")]
    [Arguments("dyn:sum(b, '&quot;a&quot; + 1')")]
    [Arguments("dyn:min(b, '&quot;a&quot; + 1')")]
    [Arguments("dyn:max(b, '&quot;a&quot; + 1')")]
    [Arguments("count(dyn:closure(b, '&quot;a&quot; + 1'))")]
    [Arguments("dyn:evaluate('&quot;a&quot; + 1')")]
    public async Task Dynamic_Function_WithARuntimeErrorInTheText_PropagatesTheProblem(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 0", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES");
    }

    [Test]
    [Arguments("count(dyn:map(b, 'count('))")]
    [Arguments("dyn:sum(b, 'count(')")]
    [Arguments("dyn:min(b, 'count(')")]
    [Arguments("count(dyn:closure(b, 'count('))")]
    public async Task Dynamic_Function_WithAnInvalidExpressionPerNode_RaisesAnError(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 0", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES3301");
    }

    [Test]
    [Arguments("count(dyn:map(b, 'count(b)'))")]
    [Arguments("dyn:sum(b, 'count(b)')")]
    [Arguments("count(dyn:closure(b, 'b | b'))")]
    public async Task Dynamic_Function_BeyondTheLengthLimit_RaisesAnErrorForEveryFunction(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 0", Instance, new(true, maxDynamicExpressionLength: 3));

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains("limit");
    }

    [Test]
    [Arguments("dyn:evaluate('dyn:sum(b, &quot;.&quot;)') = 6")]
    [Arguments("dyn:sum(b, 'dyn:evaluate(&quot;1&quot;)') = 3")]
    [Arguments("count(dyn:map(b, 'dyn:closure(., &quot;..&quot;)')) = 6")]
    public async Task Dynamic_Function_InsideDynamicText_RunsInTheNestedEvaluation(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var result = Run(test, Instance, Enabled);

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("count(dyn:map(b, '1 to 70000'))", "more than 65536 items")]
    [Arguments("count(dyn:evaluate('1 to 70000'))", "more than 65536 items")]
    [Arguments("count(dyn:closure(b, '1 to 70000'))", "more than 65536 nodes")]
    public async Task Dynamic_Function_BeyondTheItemLimit_RaisesAnError(string call, string expected)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(expected);

        var result = Run($"{call} = 0", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains(expected);
    }

    [Test]
    public async Task Closure_OfMoreThanTheLimitAcrossNodes_RaisesAnError()
    {
        var half = string.Concat(Enumerable.Repeat("<b/>", 40_000));
        var instance = $"<a><p>{half}</p><p>{half}</p></a>";

        var result = Run("count(dyn:closure(*, '*')) = 0", instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES3301").And.Contains("more than 65536 nodes");
    }

    [Test]
    [Arguments("count(dyn:map(b, '1 idiv 0'))")]
    [Arguments("dyn:sum(b, '1 idiv 0')")]
    [Arguments("dyn:min(b, '1 idiv 0')")]
    [Arguments("count(dyn:closure(b, '1 idiv 0'))")]
    [Arguments("dyn:evaluate('1 idiv 0')")]
    public async Task Dynamic_Function_WithADynamicRuntimeError_PropagatesTheProblem(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var result = Run($"{call} = 0", Instance, Enabled);

        await Assert.That(Describe(result)).Contains("NES");
    }

    private const string Declared =
        "<xsl:function xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:my=\"urn:my\" name=\"my:one\"><xsl:sequence select=\"1\"/></xsl:function>";

    private static ValidationResult RunWithFunction(string test, SchematronCompileOptions options)
    {
        var schema = Wrap(
            $"{Dyn}<ns prefix=\"my\" uri=\"urn:my\"/>{Declared}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            " queryBinding=\"exslt\""
        );
        var validator = SchemaValidator.ForSchematron(schema.AsSpan(), SystemId, options).Build();
        return Validate(validator, Instance);
    }

    [Test]
    [Arguments("dyn:evaluate('count(b)') = my:one() + 2")]
    [Arguments("dyn:sum(b, '.') = 6")]
    [Arguments("count(dyn:map(b, '.')) = 3")]
    [Arguments("count(dyn:closure(b, '..')) = 2")]
    [Arguments("dyn:evaluate('1') = 1")]
    public async Task Dynamic_Function_NextToAStylesheetFunction_Works(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var result = RunWithFunction(test, Enabled);

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("count(dyn:map(b, '1 idiv 0')) = 0")]
    [Arguments("count(dyn:closure(b, '1 idiv 0')) = 0")]
    public async Task Dynamic_Function_NextToAStylesheetFunction_PropagatesRuntimeErrors(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var result = RunWithFunction(test, Enabled);

        await Assert.That(Describe(result)).Contains("NES");
    }

    [Test]
    public async Task Dynamic_Function_NextToAStylesheetFunction_WithTheSwitchOff_RaisesTheDisabledError()
    {
        var result = RunWithFunction("dyn:evaluate('1') = 1", new SchematronCompileOptions());

        await Assert.That(Describe(result)).Contains("NES3301");
    }

    [Test]
    public async Task Dynamic_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "dyn:evaluate('1') = 1"));

        await Assert.That(failure.Message).Contains("dyn:evaluate");
    }
}
