namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;

/// <summary>
/// Names of computed constructors given as a string in the lexical form <c>Q{uri}local</c> (XQuery 3.0, section 3.9.3.1) and the character references
/// of a braced URI literal (XQuery 3.0, section A.1.1).
/// </summary>
public class ComputedBracedNamesTests
{
    // The local name, then the namespace, of the constructed element or attribute.
    private static string Describe(string constructor) =>
        $"let $n := ({constructor}) return string-join((local-name($n), string(namespace-uri($n))), '|')";

    [Test]
    [Arguments("element {\"Q{http://example.com/x}x\"} {}", "x|http://example.com/x")]
    [Arguments("attribute {\"Q{http://example.com/x}y\"} {}", "y|http://example.com/x")]
    [Arguments("element {\"Q{}x\"} {}", "x|")]
    [Arguments("attribute {\"Q{}y\"} {}", "y|")]
    [Arguments("element {\" Q{urn:a}x \"} {}", "x|urn:a")]
    [Arguments("element {\" Q{ }x \"} {}", "x|")]
    [Arguments("attribute {\" Q{ }x \"} {}", "x|")]
    [Arguments("element {\" Q{ _   _ }x \"} {}", "x|_ _")]
    [Arguments("attribute {\" Q{ _   _ }x \"} {}", "x|_ _")]
    [Arguments("element {\"Q{z&#x20;z}x\"} {}", "x|z z")]
    [Arguments("element {\"Q{urn:a}\" || \"x\"} {}", "x|urn:a")]
    [Arguments("element {xs:untypedAtomic(\"Q{urn:a}x\")} {}", "x|urn:a")]
    public async Task Constructor_WithABracedName_AsAString_UsesTheNamespaceOfTheName(string query, string expected)
    {
        foreach (var version in new[] { XQueryVersion.V30, XQueryVersion.V31, XQueryVersion.V40 })
        {
            await Assert.That(Eval(Describe(query), WithPrefixes(), version)).IsEqualTo((expected, string.Empty));
        }
    }

    // The default element namespace does not apply to a name that is given with a namespace, not even with an empty one.
    [Test]
    public async Task Element_WithAnEmptyBracedUri_IgnoresTheDefaultElementNamespace()
    {
        var query = "declare default element namespace \"urn:d\"; string(namespace-uri(element {\"Q{}x\"} {}))";

        await Assert.That(Eval(query, null, XQueryVersion.V30)).IsEqualTo((string.Empty, string.Empty));
    }

    [Test]
    public async Task Attribute_WithABracedName_InAnotherNamespace_ReceivesAPrefix()
    {
        var query = "string-length(prefix-from-QName(node-name(attribute {\"Q{http://example.com/x}y\"} {}))) > 0";

        await Assert.That(Eval(query, null, XQueryVersion.V30)).IsEqualTo(("true", string.Empty));
    }

    [Test]
    [Arguments("element {\"Q{urn:a}\"} {}")]
    [Arguments("element {\"Q{urn:a}1x\"} {}")]
    [Arguments("element {\"Q{urn:a}p:x\"} {}")]
    [Arguments("element {\"Q{urn:a\"} {}")]
    [Arguments("element {\"Q{a{b}x\"} {}")]
    [Arguments("element {\"Q{urn:a}x}\"} {}")]
    [Arguments("element {\"Q{urn:a} x\"} {}")]
    [Arguments("element {\"q{urn:a}x\"} {}")]
    [Arguments("attribute {\"Q{urn:a}\"} {}")]
    [Arguments("attribute {\"Q{urn:a}x y\"} {}")]
    public async Task Constructor_WithAMalformedBracedName_IsXQDY0074(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V30).Code).IsEqualTo("XQDY0074");

    // XQuery 1.0 has no braced URI literal, so the string is no lexical QName.
    [Test]
    [Arguments("element {\"Q{urn:a}x\"} {}")]
    [Arguments("attribute {\"Q{urn:a}x\"} {}")]
    public async Task Constructor_WithABracedName_AsAString_InXQuery10_IsXQDY0074(string query) =>
        await Assert.That(Eval(query, WithPrefixes()).Code).IsEqualTo("XQDY0074");

    [Test]
    [Arguments("attribute {\"Q{http://www.w3.org/2000/xmlns/}x\"} {}")]
    public async Task Attribute_WithABracedName_InTheXmlnsNamespace_IsRejected(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V30).Code).IsEqualTo("XQDY0044");

    [Test]
    [Arguments("attribute Q{z&#x20;z}x {}", "x|z z")]
    [Arguments("element Q{z&#x20;z}x {}", "x|z z")]
    [Arguments("attribute Q{&#x22;&#x26;}x {}", "x|\"&")]
    [Arguments("element Q{&#x22;&#x26;}x {}", "x|\"&")]
    [Arguments("attribute Q{&#x7b;&#x7d;}x {}", "x|{}")]
    [Arguments("element Q{&#x7b;&#x7d;}x {}", "x|{}")]
    [Arguments("attribute Q{&#x20;}x {}", "x|")]
    [Arguments("element Q{&#x20;}x {}", "x|")]
    [Arguments("element Q{&#32;&#x20;}x {}", "x|")]
    [Arguments("element Q{a&amp;b&lt;&gt;&quot;&apos;}x {}", "x|a&b<>\"'")]
    [Arguments("element Q{ a&#x20;&#x20;b }x {}", "x|a b")]
    [Arguments("element Q{\"}x {}", "x|\"")]
    public async Task Constructor_WithAReferenceInTheBracedUri_ExpandsTheReference(string query, string expected)
    {
        foreach (var version in new[] { XQueryVersion.V30, XQueryVersion.V31, XQueryVersion.V40 })
        {
            await Assert.That(Eval(Describe(query), WithPrefixes(), version)).IsEqualTo((expected, string.Empty));
        }
    }

    [Test]
    [Arguments("element Q{a&#x20z}x {}", "XPST0003")]
    [Arguments("element Q{a&b;}x {}", "XPST0003")]
    [Arguments("element Q{a&b}x {}", "XPST0003")]
    [Arguments("element Q{a&#;}x {}", "XPST0003")]
    [Arguments("element Q{&#0;}x {}", "XQST0090")]
    [Arguments("element Q{&#xD800;}x {}", "XQST0090")]
    public async Task Constructor_WithAnInvalidReferenceInTheBracedUri_IsRejected(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V30).Code).IsEqualTo(code);

    [Test]
    [Arguments("count(<a xmlns:p=\"z z\"><p:b/></a>/Q{z&#x20;z}b)", "1")]
    [Arguments("count(<a xmlns=\"http://www.example.com/ns\"><b/></a>/Q{http://www&#x2e;example&#x2E;com/ns}b)", "1")]
    [Arguments("count(<a xmlns=\"z z\"><b/></a>/*[. instance of element(Q{z&#x20;z}b)])", "1")]
    [Arguments("count(<a xmlns=\"z z\"><b/></a>/Q{z&#x20;z}*)", "1")]
    [Arguments("count(<a xmlns=\"z z\"><b/></a>/*:b[namespace-uri() = 'z z'])", "1")]
    public async Task Path_WithAReferenceInTheBracedUri_MatchesTheExpandedName(string query, string expected)
    {
        var (value, code) = Eval(query, WithPrefixes(), XQueryVersion.V30);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Q{http:&#x2F;&#x2F;www.w3.org&#x2F;2005&#x2F;xpath-functions&#x2F;math}pi() > 3", "true")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions/math}pi() > 3", "true")]
    [Arguments("declare function Q{urn:f&#x2d;g}f() { 1 }; Q{urn:f-g}f()", "1")]
    [Arguments("Q{&#x7D;http://www.w3.org/2005/xpath-functions/math}pi()", "XPST0017")]
    public async Task Name_WithAReferenceInTheBracedUri_IsResolvedWithTheExpandedUri(string query, string expected)
    {
        var (value, code) = Eval(query, WithPrefixes(), XQueryVersion.V30);

        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }
}
