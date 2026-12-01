namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.DefaultLanguage;

using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary><c>fn:default-language</c> (Functions and Operators 3.1, 16.5.3): the default language of the dynamic context as <c>xs:language</c>.</summary>
public class DefaultLanguageTests
{
    private static string Run(string expression, string? language, bool set)
    {
        var compiled = TryCompile(expression, out var diagnostic)
            ?? throw new InvalidOperationException(diagnostic.Code);
        using var context = new XPathEvaluationContext();
        if (set)
        {
            context.DefaultLanguage = language;
        }

        return NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic.ArithmeticFixture.Describe(
            compiled.Evaluate(context)
        );
    }

    [Test]
    public async Task DefaultLanguage_WithoutSetting_IsEnglish(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("string(default-language())", null, false)).IsEqualTo("string:en");
        using var context = new XPathEvaluationContext();

        await Assert.That(context.DefaultLanguage).IsNull();
    }

    [Test]
    public async Task DefaultLanguage_IgnoresTheProcessCulture(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            await Assert.That(Run("string(default-language())", null, false)).IsEqualTo("string:en");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Test]
    [Arguments("de")]
    [Arguments("fr-CA")]
    public async Task DefaultLanguage_CallerSet_IsReturned(string language, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(language);

        await Assert.That(Run("string(default-language())", language, true)).IsEqualTo($"string:{language}");
    }

    [Test]
    public async Task DefaultLanguage_NullAfterSet_FallsBackToEnglish(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("string(default-language())", null, true)).IsEqualTo("string:en");
    }

    [Test]
    [Arguments("default-language() instance of xs:language")]
    [Arguments("default-language() instance of xs:token")]
    [Arguments("default-language() instance of xs:string")]
    public async Task DefaultLanguage_Result_IsXsLanguage(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, null, false)).IsEqualTo("boolean:True");
    }

    [Test]
    public async Task DefaultLanguage_InXPath20_IsNotAvailable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code("default-language()", XPathVersion.V20)).IsEqualTo("XPST0017");
    }
}
