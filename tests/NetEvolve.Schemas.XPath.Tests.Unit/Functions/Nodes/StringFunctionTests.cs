namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Nodes;

using System.Threading;
using System.Threading.Tasks;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary><c>fn:string</c> (Functions and Operators 3.1, 2.3): a function item, which includes maps and arrays, has no string value.</summary>
public class StringFunctionTests
{
    [Test]
    [Arguments("string(map{})")]
    [Arguments("string([1, 2])")]
    [Arguments("string(abs#1)")]
    [Arguments("string(function($a) { $a })")]
    public async Task String_OfAFunctionItem_RaisesFOTY0014(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("FOTY0014");
    }
}
