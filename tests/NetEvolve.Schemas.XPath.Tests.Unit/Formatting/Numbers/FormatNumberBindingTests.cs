namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// What a compiled call of <c>format-number</c> takes from its static context: the namespaces that resolve a prefix of the decimal format
/// name, the language version that picks the picture rules, and 1.0 compatibility mode that converts the number.
/// </summary>
public class FormatNumberBindingTests
{
    private static string Evaluate(
        string query,
        XPathVersion version,
        FormatNumberHarness.Formats? formats = null,
        bool compatibility = false,
        string? defaultNamespace = null
    )
    {
        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("p", "urn:x")
            .WithXPath10Compatibility(compatibility);
        if (defaultNamespace is not null)
        {
            _ = builder.WithDefaultElementNamespace(defaultNamespace);
        }

        var compiled = XPathExpression.TryCompile(query, builder.Build(), XPathEngine.AllSlots);
        if (!compiled.Success)
        {
            return $"compile:{compiled.Diagnostic.Code}";
        }

        using var context = new XPathEvaluationContext();
        context.Host.DecimalFormats = formats;
        var result = compiled.Expression!.TryEvaluate(context);
        return result.Status == XPathEvaluationStatus.Ok
            ? result.Value[0].TryGetString(out var text)
                ? text!
                : "not-a-string"
            : $"error:{result.Diagnostic.Code}";
    }

    private static FormatNumberHarness.Formats Formats() =>
        new FormatNumberHarness.Formats().Add(
            new XPathQName("urn:x", "fmt"),
            new XPathDecimalFormat { GroupingSeparator = ".", DecimalSeparator = "," }
        );

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task PrefixedName_IsResolvedByTheStaticNamespaces(XPathVersion version) =>
        await Assert
            .That(Evaluate("format-number(1234.5, '#.##0,0', ' p:fmt ')", version, Formats()))
            .IsEqualTo("1.234,5");

    [Test]
    public async Task UnboundPrefix_IsUnknownFormat() =>
        await Assert
            .That(Evaluate("format-number(1234.5, '#.##0,0', 'q:fmt')", XPathVersion.V31, Formats()))
            .IsEqualTo("error:FODF1280");

    [Test]
    public async Task UnprefixedName_IgnoresTheDefaultElementNamespace()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "fmt",
            new XPathDecimalFormat { GroupingSeparator = ".", DecimalSeparator = "," }
        );

        await Assert
            .That(
                Evaluate(
                    "format-number(1234.5, '#.##0,0', 'fmt')",
                    XPathVersion.V31,
                    formats,
                    defaultNamespace: "urn:x"
                )
            )
            .IsEqualTo("1.234,5");
    }

    [Test]
    public async Task ExponentSeparator_IsRejectedInXPath30AndFormatsInXPath31()
    {
        await Assert
            .That(Evaluate("format-number(12345.678, '9.9999e999')", XPathVersion.V30))
            .IsEqualTo("error:FODF1310");
        await Assert.That(Evaluate("format-number(12345.678, '9.9999e999')", XPathVersion.V31)).IsEqualTo("1.2346e004");
    }

    [Test]
    public async Task StringNumber_InCompatibilityMode_IsNaN() =>
        await Assert
            .That(Evaluate("format-number('foo', '#')", XPathVersion.V30, compatibility: true))
            .IsEqualTo("NaN");

    [Test]
    public async Task StringNumber_WithoutCompatibilityMode_IsATypeError() =>
        await Assert.That(Evaluate("format-number('foo', '#')", XPathVersion.V30)).IsEqualTo("error:XPTY0004");
}
