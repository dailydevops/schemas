namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Common module (#68): every function through a real schema.</summary>
public class ExsltCommonTests
{
    private const string Common = "<ns prefix=\"exsl\" uri=\"http://exslt.org/common\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Common}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Test]
    [Arguments("count(exsl:node-set(b)) = 3")]
    [Arguments("exsl:node-set(b)[2] = 1")]
    [Arguments("exsl:node-set(b)[1] is b[1]")]
    [Arguments("count(exsl:node-set(/a/d)) = 0")]
    [Arguments("exsl:node-set('x') = 'x'")]
    [Arguments("exsl:node-set(2) = 2")]
    [Arguments("exsl:node-set(true())")]
    [Arguments("exsl:object-type(b) = 'node-set'")]
    [Arguments("exsl:object-type(/a/d) = 'node-set'")]
    [Arguments("exsl:object-type(/) = 'node-set'")]
    [Arguments("exsl:object-type('x') = 'string'")]
    [Arguments("exsl:object-type(string(b[1])) = 'string'")]
    [Arguments("exsl:object-type(1) = 'number'")]
    [Arguments("exsl:object-type(1.5) = 'number'")]
    [Arguments("exsl:object-type(1e0) = 'number'")]
    [Arguments("exsl:object-type(count(b)) = 'number'")]
    [Arguments("exsl:object-type(true()) = 'boolean'")]
    [Arguments("exsl:object-type(b = 3) = 'boolean'")]
    [Arguments("exsl:object-type(current-date()) = 'external'")]
    [Arguments("exsl:object-type((1, 2)) = 'external'")]
    [Arguments("exsl:object-type(()) = 'node-set'")]
    public async Task Common_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a><b>3</b><b>1</b><b>2</b></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Common_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "exsl:object-type(1) = 'number'"));

        await Assert.That(failure).IsNotNull();
    }
}
