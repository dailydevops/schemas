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
