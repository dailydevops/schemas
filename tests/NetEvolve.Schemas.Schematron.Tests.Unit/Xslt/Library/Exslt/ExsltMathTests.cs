namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The binding <c>exslt</c> and the EXSLT Math module (#68): every function through a real schema.</summary>
public class ExsltMathTests
{
    private const string Math = "<ns prefix=\"math\" uri=\"http://exslt.org/math\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Math}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Arguments("math:constant('SQRRT2', 3) = 1.414")]
    [Arguments("math:constant('LOG2E', 3) = 1.443")]
    [Arguments("math:constant('LN10', 3) = 2.303")]
    [Arguments("math:constant('SQRT1_2', 3) = 0.707")]
    [Arguments("math:constant('PI', -1) = 3.141592653589793")]
    [Arguments("math:constant('PI', 16) = 3.141592653589793")]
    [Arguments("math:constant('PI', number('x')) = 3.141592653589793")]
    [Arguments("math:min((1, 2)) = 1")]
    [Arguments("math:max((1, 2)) = 2")]
    [Arguments("math:min(('4', '2')) = 2")]
    [Arguments("string(math:max(('4', 'x'))) = 'NaN'")]
    [Arguments("string(math:min((1, number('x')))) = 'NaN'")]
    [Arguments("string(math:max(true())) = 'NaN'")]
    [Test]
    [Arguments("math:abs(-2.5) = 2.5")]
    [Arguments("math:sqrt(9) = 3")]
    [Arguments("math:power(2, 10) = 1024")]
    [Arguments("string(math:constant('PI', 10)) = '3.1415926536'")]
    [Arguments("string(math:constant('E', 3)) = '2.718'")]
    [Arguments("string(math:constant('LN2', 4)) = '0.6931'")]
    [Arguments("math:min(b) = 1")]
    [Arguments("math:max(b) = 3")]
    [Arguments("string(math:min(c)) = 'NaN'")]
    [Arguments("string(math:max(c)) = 'NaN'")]
    [Arguments("string(math:sqrt(-1)) = 'NaN'")]
    [Arguments("string(math:constant('NOPE', 3)) = 'NaN'")]
    public async Task Math_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a><b>3</b><b>1</b><b>2</b><c>x</c></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Math_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "math:abs(-1) = 1"));

        await Assert.That(failure).IsNotNull();
    }
}
