namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Sets module (#68): every function through a real schema.</summary>
public class ExsltSetsTests
{
    private const string Sets = "<ns prefix=\"set\" uri=\"http://exslt.org/sets\"/>";

    private static string Schema(string binding, string test) =>
        Wrap(
            $"{Sets}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    // The children are b1=3, b2=1, b3=2, b4=1 in document order.
    [Test]
    [Arguments("string-join(for $n in set:difference(b, b[. = '1']) return string($n), ',') = '3,2'")]
    [Arguments("string-join(for $n in set:difference((b[3], b[1], b[2]), b[4]) return string($n), ',') = '3,1,2'")]
    [Arguments("string-join(for $n in set:difference(b, b) return string($n), ',') = ''")]
    [Arguments("count(set:difference((b[1], b[1]), ())) = 1")]
    [Arguments("count(set:difference((), b)) = 0")]
    [Arguments("count(set:difference(b, ())) = 4")]
    [Arguments("string-join(for $n in set:intersection(b, b[. = '1']) return string($n), ',') = '1,1'")]
    [Arguments(
        "string-join(for $n in set:intersection((b[4], b[1], b[2]), (b[2], b[1])) return string($n), ',') = '3,1'"
    )]
    [Arguments("count(set:intersection(b, ())) = 0")]
    [Arguments("count(set:intersection((), b)) = 0")]
    [Arguments("count(set:intersection(b[1], b[2])) = 0")]
    [Arguments("count(set:intersection((b[2], b[2]), b)) = 1")]
    [Arguments("string-join(for $n in set:distinct(b) return string($n), ',') = '3,1,2'")]
    [Arguments("string-join(for $n in set:distinct((b[4], b[3], b[2], b[1])) return string($n), ',') = '3,1,2'")]
    [Arguments("set:distinct(b)[2] is b[2]")]
    [Arguments("count(set:distinct(())) = 0")]
    [Arguments("count(set:distinct(b[1])) = 1")]
    [Arguments("set:has-same-node(b, b[2])")]
    [Arguments("not(set:has-same-node(b[1], b[2]))")]
    [Arguments("not(set:has-same-node((), b))")]
    [Arguments("not(set:has-same-node(b, ()))")]
    [Arguments("set:has-same-node((b[1], b[3]), (b[3], b[4]))")]
    [Arguments("string-join(for $n in set:leading(b, b[3]) return string($n), ',') = '3,1'")]
    [Arguments("string-join(for $n in set:leading(b, b[2]) return string($n), ',') = '3'")]
    [Arguments("string-join(for $n in set:leading(b, (b[3], b[2])) return string($n), ',') = '3'")]
    [Arguments("count(set:leading(b, b[1])) = 0")]
    [Arguments("count(set:leading(b, ())) = 4")]
    [Arguments("count(set:leading((), b[2])) = 0")]
    [Arguments("string-join(for $n in set:trailing(b, b[2]) return string($n), ',') = '2,1'")]
    [Arguments("string-join(for $n in set:trailing(b, (b[3], b[2])) return string($n), ',') = '2,1'")]
    [Arguments("count(set:trailing(b, b[4])) = 0")]
    [Arguments("count(set:trailing(b, ())) = 4")]
    [Arguments("count(set:trailing((), b[2])) = 0")]
    [Arguments("string-join(for $n in set:trailing((b[4], b[2]), b[1]) return string($n), ',') = '1,1'")]
    public async Task Sets_Function_ReturnsTheExsltResult(string test)
    {
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", test));

        var result = Validate(validator, "<a><b>3</b><b>1</b><b>2</b><b>1</b></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Sets_Function_UnderOtherBinding_IsUnavailable()
    {
        var failure = BuildFailure(Schema("xslt", "set:has-same-node(b, b)"));

        await Assert.That(failure).IsNotNull();
    }
}
