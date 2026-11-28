namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using System.Text;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Api.ApiFixture;

/// <summary>
/// A general comparison of a node with a literal or another node (#1246): the outcome, including the error code and the order in which
/// the pairs are tried, is the one of the atomizing route, and no string is allocated for a compared node.
/// </summary>
public class GeneralComparisonNodeOperandTests
{
    private const string Document =
        "<r><a>1</a><a>2</a><b> x </b><c>abc</c><d>1.5</d><n>NaN</n><e/><!--k--><?p v?><f g=\"EUR\">q</f></r>";

    [Test]
    [Arguments("/r/a = 2", "true")]
    [Arguments("/r/a = 3", "false")]
    [Arguments("/r/a != 1", "true")]
    [Arguments("/r/a < 1", "false")]
    [Arguments("/r/a <= 1", "true")]
    [Arguments("/r/a > 1", "true")]
    [Arguments("/r/a >= 3", "false")]
    [Arguments("/r/a = 2.0", "true")]
    [Arguments("/r/a = 1e0", "true")]
    [Arguments("/r/a = xs:float('2')", "true")]
    [Arguments("/r/d = 1.5", "true")]
    [Arguments("/r/d > 1", "true")]
    [Arguments("/r/d = (1, 1.5)", "true")]
    [Arguments("/r/a = '2'", "true")]
    [Arguments("/r/a > '1'", "true")]
    [Arguments("/r/a < '1'", "false")]
    [Arguments("/r/a = /r/d", "false")]
    [Arguments("/r/a != /r/d", "true")]
    [Arguments("/r/a = /r/a", "true")]
    [Arguments("/r/a < /r/c", "true")]
    [Arguments("/r/a = xs:untypedAtomic('2')", "true")]
    [Arguments("/r/c = 'abc'", "true")]
    [Arguments("/r/c = 'ab'", "false")]
    [Arguments("/r/b = ' x '", "true")]
    [Arguments("/r/b = 'x'", "false")]
    [Arguments("/r/n = 1", "false")]
    [Arguments("/r/n != 1", "true")]
    [Arguments("/r/n = xs:double('NaN')", "false")]
    [Arguments("/r/f/@g = 'EUR'", "true")]
    [Arguments("/r/f/@g = 'USD'", "false")]
    [Arguments("/r/f/@g != 'EUR'", "false")]
    [Arguments("/r/f/text() = 'q'", "true")]
    [Arguments("/r/e = ''", "true")]
    [Arguments("/r/e != ''", "false")]
    [Arguments("/r/comment() = 'k'", "true")]
    [Arguments("/r/processing-instruction() = 'v'", "true")]
    [Arguments("/ = '12 x abc1.5NaNq'", "true")]
    [Arguments("/r = '12 x abc1.5NaNq'", "true")]
    [Arguments("/r/a = true()", "true")]
    [Arguments("/r/zzz = 1", "false")]
    [Arguments("('x', 1) = /r/a", "true")]
    [Arguments("/r/c = ('abc', 1)", "true")]
    [Arguments("/r/c = 1", "error:FORG0001")]
    [Arguments("/r/c = (1, 'abc')", "error:FORG0001")]
    [Arguments("/r/b = 1", "error:FORG0001")]
    [Arguments("/r/e = 0", "error:FORG0001")]
    [Arguments("/r/c = true()", "error:FORG0001")]
    [Arguments("/r/a = xs:date('2020-01-01')", "error:FORG0001")]
    [Arguments("/r/comment() = 1", "error:XPTY0004")]
    [Arguments("/r/processing-instruction() = 1", "error:XPTY0004")]
    public async Task Comparison_NodeOperand_GivesTheOutcomeOfTheAtomizingRoute(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(expected);

        await Assert.That(Run(expression, Document)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("/r/a = 'zzz'")]
    public async Task Comparison_ManyLongNodes_AllocatesNoStringPerNode(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var xml = new StringBuilder("<r>");
        for (var i = 0; i < 50; i++)
        {
            _ = xml.Append("<a>").Append('x', 1000).Append("</a>");
        }

        var compiled = Compile(expression);
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(Load(xml.Append("</r>").ToString())));
        var result = false;

        // Fifty strings of 1,000 characters are 100,000 bytes; the path result and its buffers stay far below that.
        AllocationAssert.AtMost(8 * 1024, () => result = compiled.EvaluateBoolean(context));

        await Assert.That(result).IsFalse();
    }
}
