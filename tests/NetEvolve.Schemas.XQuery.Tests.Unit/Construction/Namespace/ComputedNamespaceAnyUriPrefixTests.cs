#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>XQuery 4.0 coerces the prefix expression of a computed namespace constructor, so an <c>xs:anyURI</c> is a prefix; XQuery 3.1 raises XPTY0004.</summary>
public class ComputedNamespaceAnyUriPrefixTests
{
    private const string Query =
        "string(namespace-uri-for-prefix('ns', <e>{ namespace { xs:anyURI('ns') } { 'urn:z' } }</e>))";

    [Test]
    public async Task Prefix_OfTypeAnyUri_UnderVersion40_IsTheName() =>
        await Assert.That(RunAt(Query, XQueryVersion.V40)).IsEqualTo(("urn:z", string.Empty));

    [Test]
    public async Task Prefix_OfTypeAnyUri_UnderVersion31_IsXpty0004() =>
        await Assert.That(RunAt(Query, XQueryVersion.V31)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task Prefix_OfTypeAnyUriThatIsNoNcName_UnderVersion40_IsXqdy0074() =>
        await Assert
            .That(RunAt("namespace { xs:anyURI('a:b') } { 'urn:z' }", XQueryVersion.V40))
            .IsEqualTo((string.Empty, "XQDY0074"));
}
