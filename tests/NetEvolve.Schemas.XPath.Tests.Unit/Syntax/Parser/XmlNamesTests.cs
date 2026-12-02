namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Parser;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>The name rules of XML, not the Unicode data of the runtime, decide what an NCName is.</summary>
public class XmlNamesTests
{
    [Test]
    [Arguments("a", true)]
    [Arguments("_a-1.b", true)]
    [Arguments("\u1C90\u1C91", true)]
    [Arguments("\u00C0\u00B7", true)]
    [Arguments("\ud800\udc00x", true)]
    [Arguments("", false)]
    [Arguments("a:b", false)]
    [Arguments("1a", false)]
    [Arguments("-a", false)]
    [Arguments("\u00AA", false)]
    [Arguments("a\u00B5", false)]
    [Arguments("a b", false)]
    [Arguments("a\ud800", false)]
    public async Task IsNCName_FollowsTheNameProductionsWithoutAColon(
        string text,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(XmlNames.IsNCName(text)).IsEqualTo(expected);
    }

    [Test]
    [Arguments('a', true, true)]
    [Arguments('_', true, true)]
    [Arguments('1', false, true)]
    [Arguments('-', false, true)]
    [Arguments('.', false, true)]
    [Arguments(':', false, false)]
    [Arguments('\u00AA', false, false)]
    [Arguments('\u1C90', true, true)]
    [Arguments('\ud800', false, false)]
    public async Task CharacterClasses_ExcludeTheColon(
        char c,
        bool start,
        bool part,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(XmlNames.IsNCNameStart(c)).IsEqualTo(start);
        await Assert.That(XmlNames.IsNCNameChar(c)).IsEqualTo(part);
    }
}
