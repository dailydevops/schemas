namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Numbers;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>format-number</c> is not a function of XPath 2.0: it is visible in a 2.0 static context only under the XSLT 2.0 host flag, and in
/// XPath 3.0 and 3.1 without a flag. Where it is not visible, the call is XPST0017 (no function matches the name and number of arguments).
/// </summary>
public class RegistrationTests
{
    [Test]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.None, false)]
    [Arguments(3, XPathVersion.V20, XPathHostRequirements.None, false)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.CurrentItem, false)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.DecimalFormats, false)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.Xslt20Host, true)]
    [Arguments(3, XPathVersion.V20, XPathHostRequirements.Xslt20Host, true)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.Xslt20Host | XPathHostRequirements.DecimalFormats, true)]
    [Arguments(1, XPathVersion.V20, XPathHostRequirements.Xslt20Host, false)]
    [Arguments(4, XPathVersion.V20, XPathHostRequirements.Xslt20Host, false)]
    [Arguments(2, XPathVersion.V30, XPathHostRequirements.None, true)]
    [Arguments(3, XPathVersion.V30, XPathHostRequirements.None, true)]
    [Arguments(2, XPathVersion.V31, XPathHostRequirements.None, true)]
    [Arguments(3, XPathVersion.V31, XPathHostRequirements.None, true)]
    [Arguments(2, XPathVersion.V30, XPathHostRequirements.Xslt20Host, true)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.Xslt30Host, true)]
    [Arguments(3, XPathVersion.V20, XPathHostRequirements.Xslt30Host, true)]
    [Arguments(2, XPathVersion.V20, XPathHostRequirements.Xslt20Host | XPathHostRequirements.Xslt30Host, true)]
    [Arguments(1, XPathVersion.V20, XPathHostRequirements.Xslt30Host, false)]
    [Arguments(1, XPathVersion.V31, XPathHostRequirements.None, false)]
    [Arguments(4, XPathVersion.V31, XPathHostRequirements.None, false)]
    public async Task FormatNumber_IsFoundOnlyForTheXslt20HostAndForXPath30AndLater(
        int arity,
        XPathVersion version,
        XPathHostRequirements host,
        bool expected
    )
    {
        var found = FormatNumberHarness.TryResolve(arity, out var function, version, host);

        await Assert.That(found).IsEqualTo(expected);
        if (found)
        {
            await Assert
                .That(function!.Name)
                .IsEqualTo(new XPathQName(FormatNumberHarness.FunctionNamespace, "format-number"));
        }
    }

    // Plain XPath 2.0 without the host flag: the call is not bound, which the compiler reports as XPST0017.
    [Test]
    public async Task FormatNumber_InPlainXPath20_IsNotBound_SoTheCallIsXPST0017()
    {
        await Assert
            .That(FormatNumberHarness.Run(XPathVersion.V20, XPathHostRequirements.None, "integer:5", "0", null, null))
            .IsEqualTo("error:not-registered");

        // The same call binds the moment the host sets the flag, so the check above is about the flag and not about the harness.
        await Assert.That(FormatNumberHarness.Xslt20("integer:5", "0")).IsEqualTo("5");
    }

    [Test]
    public async Task FormatNumber_RegistersOneFunctionPerRuleSet_WithDisjointVersions()
    {
        _ = FormatNumberHarness.TryResolve(2, out var xslt, XPathVersion.V20, XPathHostRequirements.Xslt20Host);
        _ = FormatNumberHarness.TryResolve(2, out var xpath, XPathVersion.V31);

        await Assert.That(xslt!.Versions).IsEqualTo(XPathVersionMask.V20);
        await Assert.That(xslt.HostRequirements).IsEqualTo(XPathHostRequirements.Xslt20Host);
        await Assert.That(xpath!.Versions).IsEqualTo(XPathVersionMask.V30 | XPathVersionMask.V31);
        await Assert.That(xpath.HostRequirements).IsEqualTo(XPathHostRequirements.None);
        await Assert.That(xslt.MinArity).IsEqualTo(2);
        await Assert.That(xslt.MaxArity).IsEqualTo(3);
        await Assert.That(xpath.MinArity).IsEqualTo(2);
        await Assert.That(xpath.MaxArity).IsEqualTo(3);
    }

    // The XSLT 3.0 host flag selects the function with the 3.1 rules (FODF codes) in a 2.0 static context, and it wins over the XSLT 2.0 one.
    [Test]
    public async Task FormatNumber_UnderTheXslt30Host_IsTheFunctionWithTheVersion31Rules()
    {
        const XPathHostRequirements host = XPathHostRequirements.Xslt20Host | XPathHostRequirements.Xslt30Host;
        _ = FormatNumberHarness.TryResolve(2, out var both, XPathVersion.V20, host);
        _ = FormatNumberHarness.TryResolve(2, out var only30, XPathVersion.V20, XPathHostRequirements.Xslt30Host);

        await Assert.That(both).IsSameReferenceAs(only30);
        await Assert.That(both!.Versions).IsEqualTo(XPathVersionMask.V20);
        await Assert.That(both.HostRequirements).IsEqualTo(XPathHostRequirements.Xslt30Host);
    }

    [Test]
    public async Task FormatNumber_UnderTheXslt30Host_ReadsTheExponentSeparator()
    {
        var formats = new FormatNumberHarness.Formats().Add(
            "fortran",
            new XPathDecimalFormat { ExponentSeparator = 'E' }
        );
        const XPathHostRequirements host = XPathHostRequirements.Xslt20Host | XPathHostRequirements.Xslt30Host;

        await Assert
            .That(FormatNumberHarness.Run(XPathVersion.V20, host, "decimal:1234.5678", "00.000E0", "fortran", formats))
            .IsEqualTo("12.346E2");
        await Assert
            .That(FormatNumberHarness.Run(XPathVersion.V20, host, "decimal:1.5", "0.0E0", "fortran", formats))
            .IsEqualTo("1.5E0");

        // The XSLT 2.0 function keeps ignoring it: the picture has no exponent there, so the E is a passive character and the picture is invalid.
        await Assert
            .That(
                FormatNumberHarness.Run(
                    XPathVersion.V20,
                    XPathHostRequirements.Xslt20Host,
                    "decimal:1.5",
                    "0.0E0",
                    "fortran",
                    formats
                )
            )
            .IsNotEqualTo("1.5E0");
    }

    [Test]
    public async Task Xslt30Host_IsASingleFlagOfItsOwn()
    {
        var others = XPathHostRequirements.None;
        foreach (var flag in Enum.GetValues<XPathHostRequirements>())
        {
            if (flag != XPathHostRequirements.Xslt30Host)
            {
                others |= flag;
            }
        }

        await Assert.That(others & XPathHostRequirements.Xslt30Host).IsEqualTo(XPathHostRequirements.None);
        await Assert.That(Enum.GetValues<XPathHostRequirements>().Length).IsEqualTo(8);
    }
}
