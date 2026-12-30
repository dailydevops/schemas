namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.DecimalFormat;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Properties of more than one character (XQuery 4.0 draft, "Decimal Formats").</summary>
public class DecimalFormatRendition40Tests
{
    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    [Test]
    [Arguments("minus-sign='neg '", "format-number(-5, '0')", "neg 5")]
    [Arguments("percent='%:pc'", "format-number(0.1, '#0%')", "10pc")]
    [Arguments("per-mille='m:per mille'", "format-number(0.5, '#0m')", "500per mille")]
    [Arguments("exponent-separator='e:x10^'", "format-number(1234, '0.0e0')", "1.2x10^3")]
    [Arguments("decimal-separator='.: point '", "format-number(1.5, '0.0')", "1 point 5")]
    [Arguments("grouping-separator=',:&#x20;'", "format-number(1000, '#,##0')", "1 000")]
    public async Task Rendition_IsWrittenByFormatNumber(string property, string expression, string expected) =>
        await Assert
            .That(RunAt($"declare default decimal-format {property}; {expression}", XQueryVersion.V40))
            .IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("percent='%:pc'", XQueryVersion.V31, "XQST0097")]
    [Arguments("minus-sign='neg'", XQueryVersion.V31, "XQST0097")]
    [Arguments("percent='pc'", XQueryVersion.V40, "XQST0097")]
    [Arguments("percent='%:'", XQueryVersion.V40, "XQST0097")]
    [Arguments("minus-sign=''", XQueryVersion.V40, "XQST0097")]
    [Arguments("digit='#:x'", XQueryVersion.V40, "XQST0097")]
    [Arguments("pattern-separator=';:x'", XQueryVersion.V40, "XQST0097")]
    [Arguments("zero-digit='0:x'", XQueryVersion.V40, "XQST0097")]
    [Arguments("percent='!:a' per-mille='!:b'", XQueryVersion.V40, "XQST0098")]
    public async Task Rendition_IsRejected(string property, XQueryVersion level, string code) =>
        await Assert.That(RunAt($"declare default decimal-format {property}; 1", level).Code).IsEqualTo(code);
}
