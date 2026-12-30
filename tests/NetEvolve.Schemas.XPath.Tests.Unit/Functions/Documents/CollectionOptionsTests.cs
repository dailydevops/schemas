namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>The options parameter of <c>fn:collection</c> and <c>fn:uri-collection</c> (XPath 4.0 only).</summary>
public class CollectionOptionsTests
{
    private const string A = "http://example.com/dir/a.xml";
    private const string B = "http://example.com/dir/b.XML";
    private const string Broken = "http://example.com/dir/broken.xml";
    private const string C = "http://example.com/c";
    private const string Doc = "<r> <x/> </r>";

    private static XPathEvaluationContext Context(params string[] members)
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(A, Doc).Add(B, "<q/>").Add(Broken, "<unclosed>");
        var context = new XPathEvaluationContext { ResourceResolver = resolver };
        context.AvailableCollections[C] = members.Length == 0 ? [A, B] : members;
        return context;
    }

    private static string Run(string expression, params string[] members)
    {
        using var context = Context(members);
        return DocumentsHarness.Run(expression, context, XPathVersion.V40);
    }

    [Test]
    [Arguments("collection('" + C + "', {})", 2)]
    [Arguments("collection('" + C + "', ())", 2)]
    [Arguments("collection(source := '" + C + "', options := {})", 2)]
    [Arguments("collection('" + C + "', { 'stable': false() })", 2)]
    [Arguments("collection('" + C + "', { 'stable': true() })", 2)]
    [Arguments("collection('" + C + "', { 'form': 'directory', 'recursive': true() })", 2)]
    [Arguments("collection('" + C + "', { 'form': (), 'match': () })", 2)]
    [Arguments("collection('" + C + "', { 'file-extensions': { 'json': 'text/plain' } })", 2)]
    [Arguments(
        "collection('" + C + "', { 'json-options': {}, 'text-options': {}, 'html-options': {}, 'csv-options': {} })",
        2
    )]
    [Arguments("collection('" + C + "', { 'match': 'a\\.xml$' })", 1)]
    [Arguments("collection('" + C + "', { 'match': 'b\\.XML$' })", 1)]
    [Arguments("collection('" + C + "', { 'match': 'b\\.xml$' })", 0)]
    [Arguments("collection('" + C + "', { 'match': 'b\\.xml$', 'match-flags': 'i' })", 1)]
    public async Task Collection_WithOptions_AppliesThemInsideTheEngine(string expression, int count) =>
        await Assert
            .That(Run($"count({expression})"))
            .IsEqualTo(count.ToString(System.Globalization.CultureInfo.InvariantCulture));

    [Test]
    public async Task Collection_WithMatchFlags_ReturnsTheMatchingMember() =>
        await Assert
            .That(Run($"collection('{C}', {{ 'match': 'b\\.xml$', 'match-flags': 'i' }}) ! local-name(*)"))
            .IsEqualTo("q");

    [Test]
    public async Task Collection_WithDefaultCollectionAndOptions_UsesTheDefaultCollection()
    {
        using var context = Context();
        context.DefaultCollection = C;

        await Assert.That(DocumentsHarness.Run("count(collection((), {}))", context, XPathVersion.V40)).IsEqualTo("2");
    }

    [Test]
    [Arguments("{ 'stable': 'maybe' }")]
    [Arguments("{ 'recursive': 'yes' }")]
    [Arguments("{ 'ignore-errors': 'yes' }")]
    [Arguments("{ 'form': 1 }")]
    [Arguments("{ 'file-extensions': { 'json': 1 } }")]
    [Arguments("{ 'file-extensions': 'json' }")]
    [Arguments("{ 'xml-options': 'options' }")]
    [Arguments("{ 'json-options': 'options' }")]
    [Arguments("{ 'text-options': 'options' }")]
    [Arguments("{ 'html-options': 'options' }")]
    [Arguments("{ 'csv-options': 'options' }")]
    [Arguments("{ 'match': 1 }")]
    [Arguments("{ 'match': 'x', 'match-flags': 1 }")]
    [Arguments("{ 'unknown': true() }")]
    [Arguments("'options'")]
    public async Task Collection_WithAnInvalidOption_RaisesXPTY0004(string options) =>
        await Assert.That(Run($"collection('{C}', {options})")).IsEqualTo("error:XPTY0004");

    [Test]
    public async Task Collection_WithAnInvalidPattern_RaisesFORX0002AndWithInvalidFlagsFORX0001()
    {
        await Assert.That(Run($"collection('{C}', {{ 'match': '[' }})")).IsEqualTo("error:FORX0002");
        await Assert
            .That(Run($"collection('{C}', {{ 'match': 'x', 'match-flags': 'z' }})"))
            .IsEqualTo("error:FORX0001");
    }

    [Test]
    public async Task Collection_WithAMemberThatCannotBeLoaded_RaisesFODC0002UnlessErrorsAreIgnored()
    {
        await Assert.That(Run($"collection('{C}', {{}})", A, Broken)).IsEqualTo("error:FODC0002");
        await Assert
            .That(Run($"collection('{C}', {{ 'ignore-errors': false() }})", A, Broken))
            .IsEqualTo("error:FODC0002");
        await Assert.That(Run($"count(collection('{C}', {{ 'ignore-errors': true() }}))", A, Broken)).IsEqualTo("1");
    }

    [Test]
    public async Task Collection_WithAMatchThatExcludesTheBrokenMember_DoesNotLoadIt() =>
        await Assert.That(Run($"count(collection('{C}', {{ 'match': 'a\\.xml$' }}))", A, Broken)).IsEqualTo("1");

    [Test]
    public async Task Collection_XmlOptions_ReachEveryMemberLoad()
    {
        await Assert.That(Run($"count(collection('{C}', {{}})[1]/r/text())", A)).IsEqualTo("2");
        await Assert
            .That(Run($"count(collection('{C}', {{ 'xml-options': {{ 'strip-space': 'all' }} }})[1]/r/text())", A))
            .IsEqualTo("0");
    }

    [Test]
    public async Task Collection_XmlOptionsWithAnInvalidKeyOrValue_RaiseXPTY0004()
    {
        await Assert.That(Run($"collection('{C}', {{ 'xml-options': {{ 'nope': 1 }} }})")).IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"collection('{C}', {{ 'xml-options': {{ 'strip-space': 'some' }} }})"))
            .IsEqualTo("error:XPTY0004");
    }

    [Test]
    [Arguments("uri-collection('" + C + "', {})", 2)]
    [Arguments("uri-collection('" + C + "', ())", 2)]
    [Arguments("uri-collection(source := '" + C + "', options := {})", 2)]
    [Arguments("uri-collection('" + C + "', { 'stable': false(), 'form': (), 'recursive': false() })", 2)]
    [Arguments("uri-collection('" + C + "', { 'match': 'a\\.xml$' })", 1)]
    [Arguments("uri-collection('" + C + "', { 'match': 'b\\.xml$' })", 0)]
    [Arguments("uri-collection('" + C + "', { 'match': 'b\\.xml$', 'match-flags': 'i' })", 1)]
    [Arguments("uri-collection('" + C + "', { 'match': () })", 2)]
    public async Task UriCollection_WithOptions_FiltersTheMemberUris(string expression, int count) =>
        await Assert
            .That(Run($"count({expression})"))
            .IsEqualTo(count.ToString(System.Globalization.CultureInfo.InvariantCulture));

    [Test]
    public async Task UriCollection_Filtered_ReturnsTheUrisAsAnyUri() =>
        await Assert
            .That(Run($"uri-collection('{C}', {{ 'match': 'a\\.xml$' }}) ! (. instance of xs:anyURI, string(.))"))
            .IsEqualTo($"true|{A}");

    [Test]
    [Arguments("{ 'stable': 'yes' }")]
    [Arguments("{ 'recursive': 'yes' }")]
    [Arguments("{ 'form': 1 }")]
    [Arguments("{ 'match': 'x', 'match-flags': 1 }")]
    [Arguments("{ 'ignore-errors': true() }")]
    [Arguments("{ 'xml-options': {} }")]
    [Arguments("'options'")]
    public async Task UriCollection_WithAnInvalidOption_RaisesXPTY0004(string options) =>
        await Assert.That(Run($"uri-collection('{C}', {options})")).IsEqualTo("error:XPTY0004");

    [Test]
    public async Task UriCollection_WithAnInvalidPattern_RaisesFORX0002() =>
        await Assert.That(Run($"uri-collection('{C}', {{ 'match': '[' }})")).IsEqualTo("error:FORX0002");

    [Test]
    public async Task UriCollection_WithoutDefaultCollection_RaisesFODC0002() =>
        await Assert.That(Run("uri-collection((), {})")).IsEqualTo("error:FODC0002");

    [Test]
    [Arguments("collection")]
    [Arguments("uri-collection")]
    public async Task TheOptionsForm_ExistsInXPath40Only(string local)
    {
        await Assert.That(DocumentsHarness.TryResolve(local, 2, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve(local, 1, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve(local, 2, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve(local, 2, out _, XPathVersion.V30)).IsFalse();
    }
}
