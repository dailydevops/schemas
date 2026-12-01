namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Core;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Core.CoreFixture;

/// <summary><c>unparsed-entity-uri</c> and <c>unparsed-entity-public-id</c> live in the XPath package and are in scope under the XSLT bindings only (#44).</summary>
public class UnparsedEntityHostTests
{
    [Test]
    [Arguments("xslt", true)]
    [Arguments("xslt1", true)]
    [Arguments("xslt2", true)]
    [Arguments("xslt3", true)]
    [Arguments("xpath", false)]
    [Arguments("xpath2", false)]
    public async Task IsAvailable_ForTheTwoFunctions_FollowsTheBinding(string binding, bool expected)
    {
        var scope = Scope(binding);

        await Assert.That(scope.IsAvailable(XsltFunctionScope.Name("unparsed-entity-uri"), 1)).IsEqualTo(expected);
        await Assert
            .That(scope.IsAvailable(XsltFunctionScope.Name("unparsed-entity-public-id"), 1))
            .IsEqualTo(expected);
    }
}
