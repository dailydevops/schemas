namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Html;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

public class HtmlLimitTests
{
    private static string Run(string expression, long maxStringLength)
    {
        using var context = new XPathEvaluationContext
        {
            Limits = XPathLimits.Default.WithMaxStringLength(maxStringLength),
        };
        return DocumentsHarness.Run(expression, context, XPathVersion.V40);
    }

    [Test]
    public async Task ParseHtml_OctetsThatDecodeToMoreThanTheStringBudget_AreRefused(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hex = Convert.ToHexString(Encoding.UTF8.GetBytes("<p>" + new string('a', 100)));

        await Assert
            .That(Run($"parse-html(xs:hexBinary('{hex}')) ! string()", 50))
            .IsEqualTo("error:{urn:netevolve:schemas:xpath}XP0006");
        await Assert.That(Run($"parse-html(xs:hexBinary('{hex}')) ! string-length(.)", 200)).IsEqualTo("100");
    }

    [Test]
    public async Task ParseHtml_ABudgetEqualToTheDecodedLength_IsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hex = Convert.ToHexString(Encoding.UTF8.GetBytes("<p>aaaa"));

        await Assert.That(Run($"parse-html(xs:hexBinary('{hex}')) ! string()", 7)).IsEqualTo("aaaa");
        await Assert
            .That(Run($"parse-html(xs:hexBinary('{hex}')) ! string()", 6))
            .IsEqualTo("error:{urn:netevolve:schemas:xpath}XP0006");
    }
}
