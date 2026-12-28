namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using System.Threading.Tasks;
using NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

/// <summary>The string literal of <c>processing-instruction("...")</c> (XQuery 1.0, section 2.5.4.3).</summary>
public sealed class KindTestTargetTests
{
    private const string Node = "processing-instruction a-pi {'x'}";

    [Test]
    [Arguments("'a-pi'")]
    [Arguments("'a&#x2d;pi'")]
    [Arguments("\"a&#45;pi\"")]
    [Arguments("' a-pi '")]
    public async Task StringTarget_IsDecodedAndTrimmed(string literal) =>
        await Assert
            .That(QueryFixture.Run($"({Node}) instance of processing-instruction({literal})"))
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments("processing-instruction('123ncname')")]
    [Arguments("processing-instruction('prefix:b')")]
    [Arguments("processing-instruction('a b')")]
    [Arguments("processing-instruction('')")]
    public async Task StringTarget_ThatIsNoNCName_RaisesXpty0004(string test)
    {
        await Assert.That(QueryFixture.Run($"1 instance of {test}").Code).IsEqualTo("XPTY0004");
        await Assert.That(QueryFixture.RunXPath($"1 instance of {test}").Code).IsEqualTo("XPTY0004");
    }
}
