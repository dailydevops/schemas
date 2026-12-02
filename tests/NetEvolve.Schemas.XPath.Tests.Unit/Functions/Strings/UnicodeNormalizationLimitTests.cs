namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// <see cref="UnicodeNormalization"/> checks <see cref="XPathLimits.MaxStringLength"/> while it decomposes, before the work area grows.
/// </summary>
public class UnicodeNormalizationLimitTests
{
    [Test]
    public async Task Normalize_DecompositionAboveTheLimit_RaisesTheStringLengthError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // U+FDFA decomposes to eighteen code points under NFKD; ten of them are 180 code points against a limit of 50.
        var limits = XPathLimits.Default.WithMaxStringLength(50);

        var raised = default(string);
        try
        {
            _ = UnicodeNormalization.Normalize(new string('ﷺ', 10), UnicodeNormalizationForm.Nfkd, limits);
        }
        catch (XPathException exception)
        {
            raised = exception.Diagnostic.Code;
        }

        await Assert.That(raised).IsEqualTo(XPathLimitErrors.StringLengthExceeded.ToString());
    }

    [Test]
    public async Task Normalize_ComposedResultWithinTheLimit_ButDecompositionAbove_RaisesTheStringLengthError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Twenty Hangul syllables compose to twenty code points, but their work area holds sixty before the composition runs.
        var limits = XPathLimits.Default.WithMaxStringLength(25);

        var raised = default(string);
        try
        {
            _ = UnicodeNormalization.Normalize(new string('\uD55C', 20), UnicodeNormalizationForm.Nfc, limits);
        }
        catch (XPathException exception)
        {
            raised = exception.Diagnostic.Code;
        }

        await Assert.That(raised).IsEqualTo(XPathLimitErrors.StringLengthExceeded.ToString());
    }

    [Test]
    public async Task Normalize_DecompositionWithinTheLimit_Succeeds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var limits = XPathLimits.Default.WithMaxStringLength(36);

        var normalized = UnicodeNormalization.Normalize("ﷺﷺ", UnicodeNormalizationForm.Nfkd, limits);

        await Assert.That(normalized.Length).IsEqualTo(36);
    }
}
