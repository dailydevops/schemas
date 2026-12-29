namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary><c>format-number</c> keeps a parsed picture per rule set: a rule set never sees the picture of another one.</summary>
public class FormatNumberPictureCacheTests
{
    private static string Run(XPathVersion version, string expression)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();
        _ = XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out _
        );
        using var context = new XPathEvaluationContext();
        try
        {
            return compiled!.Evaluate(context)[0].TryGetString(out var text) ? text! : "?";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    // The exponent separator exists in 3.1, not in 3.0, where the same picture is an error.
    [Test]
    public async Task FormatNumber_SamePictureUnderTwoRuleSets_IsReadUnderEach()
    {
        const string Expression = "format-number(1234.5, '0.0e0')";

        var first = Run(XPathVersion.V31, Expression);
        var older = Run(XPathVersion.V30, Expression);
        var again = Run(XPathVersion.V31, Expression);

        await Assert.That(first).IsEqualTo("1.2e3");
        await Assert.That(older).IsEqualTo("FODF1310");
        await Assert.That(again).IsEqualTo("1.2e3");
    }

    [Test]
    public async Task FormatNumber_InvalidPictureTwice_FailsBothTimes()
    {
        const string Expression = "format-number(1, '0;0;0')";

        await Assert.That(Run(XPathVersion.V31, Expression)).IsEqualTo("FODF1310");
        await Assert.That(Run(XPathVersion.V31, Expression)).IsEqualTo("FODF1310");
    }
}
