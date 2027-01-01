namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>The prefix <c>err</c> is a statically known namespace of XPath 4.0 (XQuery and XPath 4.0, 2.1.1); XPath 3.1 does not declare it.</summary>
public class XPath40ErrPrefixTests
{
    [Test]
    public async Task ErrorWithAQNameLiteralOfTheErrPrefix_RaisesThatCode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code("error( #err:XPTY0004 )", XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task QNameOfTheErrPrefix_InVersion40_ResolvesToTheErrorNamespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("string(namespace-uri-from-QName(xs:QName('err:XPTY0004')))", XPathVersion.V40))
            .IsEqualTo("string:http://www.w3.org/2005/xqt-errors");
    }

    [Test]
    public async Task QNameOfTheErrPrefix_InVersion31_RaisesFONS0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code("xs:QName('err:XPTY0004')")).IsEqualTo("FONS0004");
    }
}
