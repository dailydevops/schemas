namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.QNames;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:encode-for-uri</c>, <c>fn:iri-to-uri</c>, and <c>fn:escape-html-uri</c> raise XP0006 when the escaped text is longer than
/// <see cref="XPathLimits.MaxStringLength"/>, before any of it is written.
/// </summary>
public class UriEscapingLimitTests
{
    private static string Run(string function, string text, int maxStringLength)
    {
        _ = QNamesHarness.TryResolve(function, 1, out var resolved);
        using var context = new XPathEvaluationContext
        {
            Limits = XPathLimits.Default.WithMaxStringLength(maxStringLength),
        };
        try
        {
            return QNamesHarness.Show(resolved!.Call(context, [XdmSequence.Create(XdmItem.FromString(text))]));
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    [Test]
    [Arguments("encode-for-uri")]
    [Arguments("iri-to-uri")]
    [Arguments("escape-html-uri")]
    public async Task TheFunctions_AnEscapedTextAboveTheLimit_RaiseTheStringLengthError(
        string function,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Ten characters of three UTF-8 octets escape to ninety characters, against a limit of ten.
        var text = new string('ࠀ', 10);

        await Assert.That(Run(function, text, 10)).IsEqualTo($"error:{XPathLimitErrors.StringLengthExceeded}");
    }

    [Test]
    [Arguments("encode-for-uri")]
    [Arguments("iri-to-uri")]
    [Arguments("escape-html-uri")]
    public async Task TheFunctions_AnEscapedTextAtTheLimit_IsReturned(
        string function,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = new string('ࠀ', 10);

        await Assert
            .That(Run(function, text, 90))
            .IsEqualTo($"string:{string.Concat(System.Linq.Enumerable.Repeat("%E0%A0%80", 10))}");
    }
}
