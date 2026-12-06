namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The coverage gate of the static signatures: the built-in functions that still report the pessimistic default <c>item()*</c>.
/// Every built-in function declares a result type, so the list is empty; a new function without a declaration fails the test.
/// </summary>
public class BuiltInSignatureCoverageTests
{
    private static readonly string[] ExpectedOnTheDefault = [];

    [Test]
    public async Task TheBuiltInFunctionsOnTheDefault_AreExactlyTheListed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = BuiltInSignatureCoverage.OnTheDefault();

        await Assert.That(string.Join('\n', actual)).IsEqualTo(string.Join('\n', ExpectedOnTheDefault));
    }
}
