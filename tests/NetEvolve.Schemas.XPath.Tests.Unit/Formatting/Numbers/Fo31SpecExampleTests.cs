namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;

/// <summary>The examples and the picture rules of Functions and Operators 3.1, 4.7.3 and 4.7.4, with the default decimal format.</summary>
public class Fo31SpecExampleTests
{
    [Test]
    [Arguments("decimal:12345.6", "#,###.00", "12,345.60")]
    [Arguments("decimal:12345678.9", "9,999.99", "12,345,678.90")]
    [Arguments("decimal:123.9", "9999", "0124")]
    [Arguments("decimal:0.14", "01%", "14%")]
    [Arguments("decimal:0.14", "01‰", "140‰")]
    [Arguments("integer:-6", "000", "-006")]
    [Arguments("decimal:1234.5678", "00.000e0", "12.346e2")]
    [Arguments("decimal:0.234", "0.0e0", "2.3e-1")]
    [Arguments("decimal:1234.5678", "0.0000e00", "1.2346e03")]
    [Arguments("decimal:2.5", "0", "2")]
    [Arguments("decimal:3.5", "0", "4")]
    [Arguments("decimal:-2.5", "0", "-2")]
    [Arguments("decimal:0.125", "0.00", "0.12")]
    [Arguments("decimal:0.135", "0.00", "0.14")]
    [Arguments("integer:5", "#;#0", "5")]
    [Arguments("integer:-5", "0;00", "05")]
    [Arguments("double:NaN", "0%", "NaN")]
    [Arguments("double:INF", "0;(0)", "Infinity")]
    [Arguments("double:-INF", "0;(0)", "(Infinity)")]
    [Arguments("double:-INF", "0", "-Infinity")]
    [Arguments("float:-0", "0;(0)", "(0)")]
    [Arguments("double:0.5", "0", "0")]
    [Arguments("double:1.5", "0", "2")]
    [Arguments("double:0.5e0", "#,##0.#", "0.5")]
    public async Task Example_FormatsAsSpecified(string value, string picture, string expected) =>
        await Assert.That(FormatNumberHarness.Xpath31(value, picture)).IsEqualTo(expected);

    [Test]
    [Arguments("0%‰")]
    [Arguments("0%0%")]
    [Arguments("0‰0‰")]
    [Arguments("0.0.0")]
    [Arguments("0;0;0")]
    [Arguments("%")]
    [Arguments("")]
    [Arguments(";0")]
    [Arguments("0;")]
    [Arguments("abc")]
    [Arguments("0x0")]
    [Arguments("0,,0")]
    [Arguments("0,")]
    [Arguments("0,.0")]
    [Arguments("0.,0")]
    [Arguments("0.0e0.0")]
    [Arguments("0e0e0")]
    [Arguments("#%0%")]
    [Arguments("0e0%")]
    [Arguments("0e-0")]
    [Arguments("0e#")]
    [Arguments("0.0e0,0")]
    public async Task InvalidPicture_IsFODF1310(string picture) =>
        await Assert.That(FormatNumberHarness.Xpath31("decimal:12345.678", picture)).IsEqualTo("error:FODF1310");
}
