namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Uris;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// <c>fn:decode-from-uri</c>, <c>fn:parse-uri</c>, and <c>fn:build-uri</c> (Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): they exist in XPath 4.0 only.
/// </summary>
public class UriFunctionTests
{
    private const string Replacement = "\uFFFD";

    private static string Show(string expression)
    {
        var compiled = ArrayFixture.TryCompile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    private static string Error(string expression) => ArrayFixture.Code(expression, XPathVersion.V40);

    [Test]
    [Arguments("decode-from-uri", 1, true)]
    [Arguments("decode-from-uri", 0, false)]
    [Arguments("decode-from-uri", 2, false)]
    [Arguments("parse-uri", 1, true)]
    [Arguments("parse-uri", 2, true)]
    [Arguments("parse-uri", 0, false)]
    [Arguments("parse-uri", 3, false)]
    [Arguments("build-uri", 1, true)]
    [Arguments("build-uri", 2, true)]
    [Arguments("build-uri", 0, false)]
    [Arguments("build-uri", 3, false)]
    public async Task Registry_ResolvesInXPath40Only(
        string name,
        int arity,
        bool registered,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V40)).IsEqualTo(registered);
    }

    [Test]
    [Arguments("decode-from-uri(())", "")]
    [Arguments("decode-from-uri('')", "")]
    [Arguments("decode-from-uri('A')", "A")]
    [Arguments("decode-from-uri('%41')", "A")]
    [Arguments("decode-from-uri('%4a%4A')", "JJ")]
    [Arguments("decode-from-uri('A%42%20C')", "AB C")]
    [Arguments("decode-from-uri('http://example.com/')", "http://example.com/")]
    [Arguments("decode-from-uri('~b%C3%A9b%C3%A9?a=b+c')", "~b\u00E9b\u00E9?a=b+c")]
    [Arguments("decode-from-uri('%F0%9F%92%A1')", "\U0001F4A1")]
    [Arguments("decode-from-uri('\U0001F4A1')", "\U0001F4A1")]
    [Arguments("decode-from-uri('%25')", "%")]
    [Arguments("decode-from-uri('%09')", "\t")]
    [Arguments("decode-from-uri('%01')", "\u0001")]
    public async Task DecodeFromUri_DecodesPercentEscapes(string expression, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("%", Replacement)]
    [Arguments("%X", Replacement)]
    [Arguments("%XX", Replacement)]
    [Arguments("%XX!", Replacement + "!")]
    [Arguments("%4", Replacement)]
    [Arguments("%4X", Replacement)]
    [Arguments("%1X!", Replacement + "!")]
    [Arguments("%\u00FC", Replacement)]
    [Arguments("%\u00FC!", Replacement + "!")]
    [Arguments("%\u00FC\u00FC", Replacement + "\u00FC")]
    [Arguments("%F0%9F%92%41", Replacement + "A")]
    [Arguments("%F0%F0%9F%92%A1", Replacement + "\U0001F4A1")]
    [Arguments("%00", Replacement)]
    [Arguments("%EF%BF%BE", Replacement)]
    [Arguments("%EF%BF%BF", Replacement)]
    [Arguments("%ED%A0%80", Replacement + Replacement + Replacement)]
    [Arguments("%C0%80", Replacement + Replacement)]
    [Arguments("%F0", Replacement)]
    [Arguments("%F0%F0", Replacement + Replacement)]
    [Arguments("%F0%F0%F0", Replacement + Replacement + Replacement)]
    [Arguments("%F0%F0%F0%F0", Replacement + Replacement + Replacement + Replacement)]
    [Arguments(
        "%00-%XX-%F0%9F%92%41-%F0%F0%9F%92%A1",
        Replacement + "-" + Replacement + "-" + Replacement + "A-" + Replacement + "\U0001F4A1"
    )]
    public async Task DecodeFromUri_ReplacesInvalidInput(string input, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("decode-from-uri('" + input + "')")).IsEqualTo(expected);
    }

    [Test]
    public async Task DecodeFromUri_WithATrailingIncompleteEscapeAfterASurrogatePair_ReturnsAString(
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        // The escape consumes the octets that follow it, so the rest of the emoji is no valid UTF-8 any more.
        var result = Show("decode-from-uri('%\U0001F4A1')");
        await Assert.That(result.Length).IsGreaterThan(0);
        await Assert.That(result.Contains('%', StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task ParseUri_WithAnEmptyValue_IsEmpty(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("parse-uri(())")).IsEqualTo(string.Empty);
        await Assert.That(Show("parse-uri((), map { 'unc-path': true() })")).IsEqualTo(string.Empty);
        await Assert.That(Show("parse-uri('', ())?path")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ParseUri_ReturnsEveryFieldOfTheRecordInOrder(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(Show("count(Q{http://www.w3.org/2005/xpath-functions/map}keys(parse-uri('http://a/')))"))
            .IsEqualTo("14");
        await Assert
            .That(Show("string-join(Q{http://www.w3.org/2005/xpath-functions/map}keys(parse-uri('http://a/')), ' ')"))
            .IsEqualTo(
                "uri scheme absolute hierarchical authority userinfo host port path query fragment path-segments query-parameters filepath"
            );
    }

    [Test]
    [Arguments(
        "fn:parse-uri('http://qt4cg.org/specifications/xpath-functions-40/Overview.html#parse-uri')",
        "map { 'uri': 'http://qt4cg.org/specifications/xpath-functions-40/Overview.html#parse-uri', 'scheme': 'http', 'absolute': (), 'hierarchical': true(), 'authority': 'qt4cg.org', 'userinfo': (), 'host': 'qt4cg.org', 'port': (), 'path': '/specifications/xpath-functions-40/Overview.html', 'query': (), 'fragment': 'parse-uri', 'path-segments': ('', 'specifications', 'xpath-functions-40', 'Overview.html'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://example.com:8080/path?s=%22hello world%22&sort=relevance')",
        "map { 'uri': 'https://example.com:8080/path?s=%22hello world%22&sort=relevance', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com:8080', 'userinfo': (), 'host': 'example.com', 'port': 8080, 'path': '/path', 'query': 's=%22hello world%22&sort=relevance', 'fragment': (), 'path-segments': ('', 'path'), 'query-parameters': map { 's': '\"hello world\"', 'sort': 'relevance' }, 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://example.com\\path\\to\\file')",
        "map { 'uri': 'https://example.com\\path\\to\\file', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com', 'userinfo': (), 'host': 'example.com', 'port': (), 'path': '/path/to/file', 'query': (), 'fragment': (), 'path-segments': ('', 'path', 'to', 'file'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://user:password@example.com:443/path')",
        "map { 'uri': 'https://user:password@example.com:443/path', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'user:password@example.com:443', 'userinfo': (), 'host': 'example.com', 'port': 443, 'path': '/path', 'query': (), 'fragment': (), 'path-segments': ('', 'path'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://user:password@example.com:443/path', map { 'allow-deprecated-features': true(), 'omit-default-ports': true() })",
        "map { 'uri': 'https://user:password@example.com:443/path', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'user:password@example.com:443', 'userinfo': 'user:password', 'host': 'example.com', 'port': (), 'path': '/path', 'query': (), 'fragment': (), 'path-segments': ('', 'path'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://user@example.com/path/a%2fb/a+b')",
        "map { 'uri': 'https://user@example.com/path/a%2fb/a+b', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'user@example.com', 'userinfo': 'user', 'host': 'example.com', 'port': (), 'path': '/path/a%2fb/a+b', 'query': (), 'fragment': (), 'path-segments': ('', 'path', 'a/b', 'a+b'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('http://foo')",
        "map { 'uri': 'http://foo', 'scheme': 'http', 'absolute': true(), 'hierarchical': true(), 'authority': 'foo', 'userinfo': (), 'host': 'foo', 'port': (), 'path': (), 'query': (), 'fragment': (), 'path-segments': (), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('ldap://[2001:db8::7]/c=GB?objectClass?one')",
        "map { 'uri': 'ldap://[2001:db8::7]/c=GB?objectClass?one', 'scheme': 'ldap', 'absolute': true(), 'hierarchical': true(), 'authority': '[2001:db8::7]', 'userinfo': (), 'host': '[2001:db8::7]', 'port': (), 'path': '/c=GB', 'query': 'objectClass?one', 'fragment': (), 'path-segments': ('', 'c=GB'), 'query-parameters': map { '': 'objectClass?one' }, 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('http://[::1]:8080/')",
        "map { 'uri': 'http://[::1]:8080/', 'scheme': 'http', 'absolute': true(), 'hierarchical': true(), 'authority': '[::1]:8080', 'userinfo': (), 'host': '[::1]', 'port': 8080, 'path': '/', 'query': (), 'fragment': (), 'path-segments': ('', ''), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('telnet://192.0.2.16:80/')",
        "map { 'uri': 'telnet://192.0.2.16:80/', 'scheme': 'telnet', 'absolute': true(), 'hierarchical': true(), 'authority': '192.0.2.16:80', 'userinfo': (), 'host': '192.0.2.16', 'port': 80, 'path': '/', 'query': (), 'fragment': (), 'path-segments': ('', ''), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('http://x:80')",
        "map { 'uri': 'http://x:80', 'scheme': 'http', 'absolute': true(), 'hierarchical': true(), 'authority': 'x:80', 'userinfo': (), 'host': 'x', 'port': 80, 'path': (), 'query': (), 'fragment': (), 'path-segments': (), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('HTTP://Example.COM:80/', map { 'omit-default-ports': true() })",
        "map { 'uri': 'HTTP://Example.COM:80/', 'scheme': 'HTTP', 'absolute': true(), 'hierarchical': true(), 'authority': 'Example.COM:80', 'userinfo': (), 'host': 'Example.COM', 'port': (), 'path': '/', 'query': (), 'fragment': (), 'path-segments': ('', ''), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://example.com/?')",
        "map { 'uri': 'https://example.com/?', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com', 'userinfo': (), 'host': 'example.com', 'port': (), 'path': '/', 'query': (), 'fragment': (), 'path-segments': ('', ''), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('https://example.com/p#')",
        "map { 'uri': 'https://example.com/p#', 'scheme': 'https', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com', 'userinfo': (), 'host': 'example.com', 'port': (), 'path': '/p', 'query': (), 'fragment': (), 'path-segments': ('', 'p'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('http://example.com/path?a=1&b=2%264&a=3')",
        "map { 'uri': 'http://example.com/path?a=1&b=2%264&a=3', 'scheme': 'http', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com', 'userinfo': (), 'host': 'example.com', 'port': (), 'path': '/path', 'query': 'a=1&b=2%264&a=3', 'fragment': (), 'path-segments': ('', 'path'), 'query-parameters': map { 'a': ('1', '3'), 'b': '2&4' }, 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('http://example.com/?a=b+c&d')",
        "map { 'uri': 'http://example.com/?a=b+c&d', 'scheme': 'http', 'absolute': true(), 'hierarchical': true(), 'authority': 'example.com', 'userinfo': (), 'host': 'example.com', 'port': (), 'path': '/', 'query': 'a=b+c&d', 'fragment': (), 'path-segments': ('', ''), 'query-parameters': map { 'a': 'b c', '': 'd' }, 'filepath': () }"
    )]
    public async Task ParseUri_ParsesTheComponents(string expression, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show($"deep-equal({expression}, {expected})")).IsEqualTo("true");
    }

    [Test]
    [Arguments(
        "fn:parse-uri('mailto:John.Doe@example.com')",
        "map { 'uri': 'mailto:John.Doe@example.com', 'scheme': 'mailto', 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': 'John.Doe@example.com', 'query': (), 'fragment': (), 'path-segments': 'John.Doe@example.com', 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('tel:+1-816-555-1212')",
        "map { 'uri': 'tel:+1-816-555-1212', 'scheme': 'tel', 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': '+1-816-555-1212', 'query': (), 'fragment': (), 'path-segments': '+1-816-555-1212', 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('urn:oasis:names:specification:docbook:dtd:xml:4.1.2')",
        "map { 'uri': 'urn:oasis:names:specification:docbook:dtd:xml:4.1.2', 'scheme': 'urn', 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': 'oasis:names:specification:docbook:dtd:xml:4.1.2', 'query': (), 'fragment': (), 'path-segments': 'oasis:names:specification:docbook:dtd:xml:4.1.2', 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('jar:file:/C:/Program%20Files/test.jar!/foo/bar')",
        "map { 'uri': 'jar:file:/C:/Program%20Files/test.jar!/foo/bar', 'scheme': 'jar', 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': 'file:/C:/Program%20Files/test.jar!/foo/bar', 'query': (), 'fragment': (), 'path-segments': ('file:', 'C:', 'Program Files', 'test.jar!', 'foo', 'bar'), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('querty:abc')",
        "map { 'uri': 'querty:abc', 'scheme': 'querty', 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': 'abc', 'query': (), 'fragment': (), 'path-segments': 'abc', 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('querty:///abc')",
        "map { 'uri': 'querty:///abc', 'scheme': 'querty', 'absolute': true(), 'hierarchical': true(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': '/abc', 'query': (), 'fragment': (), 'path-segments': ('', 'abc'), 'query-parameters': (), 'filepath': () }"
    )]
    public async Task ParseUri_RecognizesNonHierarchicalSchemes(
        string expression,
        string expected,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show($"deep-equal({expression}, {expected})")).IsEqualTo("true");
    }

    [Test]
    [Arguments(
        "fn:parse-uri('/path/to/file')",
        "map { 'uri': '/path/to/file', 'scheme': (), 'absolute': (), 'hierarchical': true(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': '/path/to/file', 'query': (), 'fragment': (), 'path-segments': ('', 'path', 'to', 'file'), 'query-parameters': (), 'filepath': '/path/to/file' }"
    )]
    [Arguments(
        "fn:parse-uri('#testing')",
        "map { 'uri': '#testing', 'scheme': (), 'absolute': (), 'hierarchical': (), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': (), 'query': (), 'fragment': 'testing', 'path-segments': (), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('?q=1')",
        "map { 'uri': '?q=1', 'scheme': (), 'absolute': (), 'hierarchical': (), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': (), 'query': 'q=1', 'fragment': (), 'path-segments': (), 'query-parameters': map { 'q': '1' }, 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('%FF00')",
        "map { 'uri': '%FF00', 'scheme': (), 'absolute': (), 'hierarchical': false(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': '%FF00', 'query': (), 'fragment': (), 'path-segments': '\uFFFD00', 'query-parameters': (), 'filepath': '\uFFFD00' }"
    )]
    [Arguments(
        "fn:parse-uri('//somehost')",
        "map { 'uri': '//somehost', 'scheme': (), 'absolute': (), 'hierarchical': true(), 'authority': 'somehost', 'userinfo': (), 'host': 'somehost', 'port': (), 'path': (), 'query': (), 'fragment': (), 'path-segments': (), 'query-parameters': (), 'filepath': () }"
    )]
    [Arguments(
        "fn:parse-uri('//somehost/path')",
        "map { 'uri': '//somehost/path', 'scheme': (), 'absolute': (), 'hierarchical': true(), 'authority': 'somehost', 'userinfo': (), 'host': 'somehost', 'port': (), 'path': '/path', 'query': (), 'fragment': (), 'path-segments': ('', 'path'), 'query-parameters': (), 'filepath': '/path' }"
    )]
    [Arguments(
        "fn:parse-uri('////somehost/path')",
        "map { 'uri': '////somehost/path', 'scheme': (), 'absolute': (), 'hierarchical': true(), 'authority': (), 'userinfo': (), 'host': (), 'port': (), 'path': '//somehost/path', 'query': (), 'fragment': (), 'path-segments': ('', '', 'somehost', 'path'), 'query-parameters': (), 'filepath': '//somehost/path' }"
    )]
    public async Task ParseUri_ParsesRelativeReferences(string expression, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show($"deep-equal({expression}, {expected})")).IsEqualTo("true");
    }

    [Test]
    [Arguments("file:///c:/path/to/file", "file", "true", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments(
        "file:/C:/Program%20Files/test.jar",
        "file",
        "true",
        "/C:/Program%20Files/test.jar",
        "C:/Program Files/test.jar"
    )]
    [Arguments("file:\\\\c:\\path\\to\\file", "file", "true", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments("file:\\c:\\path\\to\\file", "file", "true", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments("c:\\path\\to\\file", "file", "", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments("c|/path/to/file", "file", "", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments("file://c|/path/to/file", "file", "true", "/c:/path/to/file", "c:/path/to/file")]
    [Arguments("/a|/path/to/file", "file", "", "/a:/path/to/file", "a:/path/to/file")]
    [Arguments("//a|/path/to/file", "file", "", "/a:/path/to/file", "a:/path/to/file")]
    [Arguments("////a|/path/to/file", "file", "", "/a:/path/to/file", "a:/path/to/file")]
    [Arguments("file:/a|/path/to/file", "file", "true", "/a:/path/to/file", "a:/path/to/file")]
    [Arguments("file:////uncname/path/to/file", "file", "true", "/uncname/path/to/file", "/uncname/path/to/file")]
    [Arguments("file://uncname/path/to/file", "file", "true", "/uncname/path/to/file", "/uncname/path/to/file")]
    public async Task ParseUri_RecognizesFileNames(
        string value,
        string scheme,
        string absolute,
        string path,
        string filepath,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        var call = $"parse-uri('{value}')";
        await Assert.That(Show(call + "?scheme")).IsEqualTo(scheme);
        await Assert.That(Show(call + "?absolute")).IsEqualTo(absolute);
        await Assert.That(Show(call + "?path")).IsEqualTo(path);
        await Assert.That(Show(call + "?filepath")).IsEqualTo(filepath);
        await Assert.That(Show(call + "?authority")).IsEqualTo(string.Empty);
        await Assert.That(Show(call + "?hierarchical")).IsEqualTo("true");
    }

    [Test]
    [Arguments("file:////uncname/path/to/file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("//uncname/path/to/file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("\\\\uncname\\path\\to\\file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("\\\\\\\\\\uncname\\path\\to\\file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("file://uncname/path/to/file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("file://///uncname/path/to/file", "true", "file", "//uncname/path/to/file", "//uncname/path/to/file")]
    [Arguments("\\\\uncname\\path\\to\\file", "false", "", "/path/to/file", "/path/to/file")]
    [Arguments("\\\\\\\\\\uncname\\path\\to\\file", "false", "", "///uncname/path/to/file", "///uncname/path/to/file")]
    public async Task ParseUri_UncPathOption(
        string value,
        string option,
        string scheme,
        string path,
        string filepath,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(scheme);

        var call = $"parse-uri('{value}', map {{ 'unc-path': {option}() }})";
        await Assert.That(Show(call + "?path")).IsEqualTo(path);
        await Assert.That(Show(call + "?filepath")).IsEqualTo(filepath);
        if (scheme.Length > 0)
        {
            await Assert.That(Show(call + "?scheme")).IsEqualTo(scheme);
        }
    }

    [Test]
    [Arguments(
        "http://example.com/%20!%22%23$%25&'()*%2B,-.%2F0123456789:;%3C=%3E%3F?a=%20!%22%23$%25%26'()*%2B,-&b=./0123456789:;%3C%3D%3E?#%20!%22%23$%25&'()*%2B,-./0123456789:;%3C=%3E?"
    )]
    public async Task ParseUri_DecodesPathSegmentsQueryParametersAndFragment(string value, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(value);

        var call = $"parse-uri('{value.Replace("'", "''", StringComparison.Ordinal)}')";
        await Assert.That(Show(call + "?path-segments[2]")).IsEqualTo(" !\"#$%&'()*+,-./0123456789:;<=>?");
        await Assert.That(Show(call + "?query-parameters?a")).IsEqualTo(" !\"#$%&'()*+,-");
        await Assert.That(Show(call + "?query-parameters?b")).IsEqualTo("./0123456789:;<=>?");
        await Assert.That(Show(call + "?fragment")).IsEqualTo(" !\"#$%&'()*+,-./0123456789:;<=>?");
    }

    [Test]
    [Arguments("https://example.com/path%2Fto/a%3Db", "|path/to|a=b")]
    [Arguments("https://example.com/path%2Fto/a=b", "|path/to|a=b")]
    public async Task ParseUri_KeepsEncodedDelimitersInsideOneSegment(
        string value,
        string segments,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show($"parse-uri('{value}')?path-segments")).IsEqualTo(segments);
    }

    [Test]
    [Arguments("http://[::1/path")]
    [Arguments("http://user@[2001:db8::7")]
    public async Task ParseUri_WithAnUnmatchedSquareBracket_RaisesFOUR0001(string value, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Error($"parse-uri('{value}')")).IsEqualTo("FOUR0001");
    }

    [Test]
    [Arguments("parse-uri('http://a.b', map { 'unknown': true() })")]
    [Arguments("parse-uri('http://a.b', map { 'omit-default-ports': 'yes' })")]
    [Arguments("parse-uri('http://a.b', map { 'unc-path': 1 })")]
    [Arguments("parse-uri('http://a.b', 1)")]
    [Arguments("parse-uri(1)")]
    [Arguments("decode-from-uri(1)")]
    [Arguments("build-uri('http://a.b')")]
    [Arguments("build-uri(())")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b', 'port': '80' })")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b', 'query-parameters': 1 })")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b', 'unknown': 1 })")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b' }, map { 'omit-default-ports': 'yes' })")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b' }, map { 'unknown': 1 })")]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a.b', 'path-segments': (1, 2) })")]
    [Arguments("build-uri(map { 'scheme': ('a', 'b') })")]
    public async Task InvalidArguments_RaiseXPTY0004(string expression, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path': '/path/to/file' }, map { })",
        "https://example.com/path/to/file"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'qt4cg.org', 'port': (), 'path': '/specifications/index.html' })",
        "https://qt4cg.org/specifications/index.html"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'path', 'to', 'file'), 'path': '/wont/be/used' }, map { })",
        "https://example.com/path/to/file"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'path to', 'a/b', 'file'), 'fragment': 'frag id' })",
        "https://example.com/path%20to/a%2Fb/file#frag%20id"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'path'), 'query-parameters': map { 'key1': 'value1', 'key2': 'value2' }, 'fragment': 'fragid' })",
        "https://example.com/path?key1=value1&key2=value2#fragid"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'http', 'hierarchical': true(), 'authority': 'example.com', 'host': 'example.com', 'path-segments': ('', 'path'), 'query-parameters': map { 'a': ('1', '3'), 'b': '2&4' } })",
        "http://example.com/path?a=1&a=3&b=2%264"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'p'), 'query-parameters': map { 'ke=y1': 'val&ue1' } })",
        "https://example.com/p?ke%3Dy1=val%26ue1"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'p'), 'query-parameters': map { '': 'a+b' } })",
        "https://example.com/p?a%2Bb"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path-segments': ('', 'a%b[c]#d?e') })",
        "https://example.com/a%25b%5Bc%5D%23d%3Fe"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path': '/p', 'query': 'q=1' })",
        "https://example.com/p?q=1"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path': '/p', 'query': 'q=1', 'query-parameters': map { 'z': '2' } })",
        "https://example.com/p?z=2"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path': '/p', 'query': 'q=1', 'query-parameters': map { } })",
        "https://example.com/p"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'path': '/p', 'fragment': 'a#b[c]%' })",
        "https://example.com/p#a%23b%5Bc%5D%25"
    )]
    [Arguments("build-uri(map { 'scheme': 'querty', 'path-segments': ('', 'abc'), 'path': 'abc' })", "querty:///abc")]
    [Arguments(
        "build-uri(map { 'scheme': 'querty', 'hierarchical': false(), 'path-segments': ('abc'), 'path': 'abc' })",
        "querty:abc"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'mailto', 'path-segments': 'John.Doe@example.com' })",
        "mailto:John.Doe@example.com"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'jar', 'path-segments': ('file:', 'C:', 'Program Files', 'test.jar!', 'foo', 'bar') })",
        "jar:file:/C:/Program Files/test.jar!/foo/bar"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'authority': 'user:password@example.com:443', 'host': 'example.com', 'port': 443, 'path': '/path' })",
        "https://example.com:443/path"
    )]
    [Arguments("build-uri(map { 'scheme': 'https', 'authority': 'a.b:8', 'path': '/p' })", "https://a.b:8/p")]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'userinfo': 'user:password', 'host': 'example.com', 'port': 443, 'path': '/path' }, map { 'allow-deprecated-features': true() })",
        "https://user:password@example.com:443/path"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'userinfo': 'user', 'host': 'example.com', 'path': '/path' })",
        "https://user@example.com/path"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'userinfo': 'user:password', 'host': 'example.com', 'path': '/path' })",
        "https://example.com/path"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'port': 443, 'path': '/path' }, map { 'omit-default-ports': true() })",
        "https://example.com/path"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'HTTP', 'host': 'example.com', 'port': 80, 'path': '/path' }, map { 'omit-default-ports': true() })",
        "HTTP://example.com/path"
    )]
    [Arguments(
        "build-uri(map { 'scheme': 'https', 'host': 'example.com', 'port': 8443, 'path': '/path' }, map { 'omit-default-ports': true() })",
        "https://example.com:8443/path"
    )]
    [Arguments("build-uri(map { 'uri': 'ignored', 'fragment': 'testing' })", "#testing")]
    [Arguments("build-uri(map { 'query': 'q=1' })", "?q=1")]
    [Arguments(
        "build-uri(map { 'path': '/path/to/file', 'path-segments': ('', 'path', 'to', 'file') })",
        "/path/to/file"
    )]
    [Arguments("build-uri(map { 'scheme': 'https', 'host': 'example.com' }, ())", "https://example.com")]
    [Arguments("build-uri(map { })", "")]
    public async Task BuildUri_ComposesTheUri(string expression, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("https://example.com/path/a%2fb/a+b?x=1&y=2#frag")]
    [Arguments("https://example.com:8080/path?s=%22hello world%22&sort=relevance")]
    [Arguments("mailto:John.Doe@example.com")]
    [Arguments("file:///c:/path/to/file")]
    [Arguments("ldap://[2001:db8::7]/c=GB?objectClass?one")]
    [Arguments("a+b/c")]
    public async Task BuildUri_OfParseUri_RoundTripsTheNormalizedForm(string value, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var parsed = Show($"parse-uri('{value}') => build-uri() => parse-uri() => build-uri()");
        var once = Show($"parse-uri('{value}') => build-uri()");
        await Assert.That(parsed).IsEqualTo(once);
    }

    [Test]
    public async Task BuildUri_OfParseUri_KeepsAPlusSignInAPath(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("parse-uri('a+b/c') => build-uri()")).IsEqualTo("a+b/c");
    }

    [Test]
    public async Task ParseUri_WithABareDoubleSolidus_KeepsItAsThePath(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("parse-uri('http://')?path")).IsEqualTo("//");
        await Assert.That(Show("exists(parse-uri('http://')?authority)")).IsEqualTo("false");
        await Assert.That(Show("parse-uri('http://')?path-segments")).IsEqualTo("||");
    }

    [Test]
    public async Task ParseUri_WithUncPathAndNoScheme_IsAFileAtAnyDepth(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var call = "parse-uri('/path/to/file', map { 'unc-path': true() })";
        await Assert.That(Show(call + "?scheme")).IsEqualTo("file");
        await Assert.That(Show(call + "?path")).IsEqualTo("/path/to/file");
        await Assert.That(Show(call + "?filepath")).IsEqualTo("/path/to/file");
    }

    [Test]
    public async Task ParseUri_WithAZeroLengthUserinfo_KeepsIt(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show("exists(parse-uri('http://@host/')?userinfo)")).IsEqualTo("true");
        await Assert.That(Show("parse-uri('http://@host/')?host")).IsEqualTo("host");
    }

    [Test]
    public async Task ParseUri_WithAPortOfTooManyDigits_RaisesFOCA0003(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Error("parse-uri('http://a:' || string-join((1 to 5000) ! '1'))")).IsEqualTo("FOCA0003");
    }

    [Test]
    [Arguments("parse-uri('http://a/', map { xs:untypedAtomic('omit-default-ports'): true() })?host", "a")]
    [Arguments("parse-uri('http://a/', map { xs:anyURI('omit-default-ports'): true() })?host", "a")]
    [Arguments("parse-uri('http://a/', map { QName('urn:x', 'x:y'): 1 })?host", "a")]
    public async Task Options_AcceptKeysThatEqualTheName(string expression, string expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("parse-uri('http://a/', map { QName('', 'y'): 1 })")]
    [Arguments("parse-uri('http://a/', map { 1: true() })")]
    public async Task Options_WithAKeyThatIsNoName_RaiseXPTY0004(string expression, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a', 'port': xs:untypedAtomic('8080') })", "http://a:8080")]
    [Arguments("build-uri(map { 'scheme': 'x', 'hierarchical': xs:untypedAtomic('false'), 'path': 'p' })", "x:p")]
    [Arguments("build-uri(map { 'scheme': xs:untypedAtomic('x'), 'host': xs:anyURI('h') })", "x://h")]
    public async Task BuildUri_ConvertsUntypedValuesToTheFieldTypes(
        string expression,
        string expected,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Show(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("build-uri(map { 'scheme': 'http', 'host': 'a', 'port': xs:untypedAtomic('x') })")]
    [Arguments("build-uri(map { 'scheme': 'x', 'hierarchical': xs:untypedAtomic('maybe') })")]
    public async Task BuildUri_WithAnUntypedValueThatIsNoInstanceOfTheFieldType_RaisesFORG0001(
        string expression,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task BuildUri_WithAnEmptyQueryParametersMap_BuildsNoQuery(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        await Assert
            .That(
                Show("build-uri(map { 'scheme': 'https', 'host': 'h', 'query': 'q=1', 'query-parameters': map { } })")
            )
            .IsEqualTo("https://h");
    }

    [Test]
    [Arguments("file:////uncname/path")]
    [Arguments("file:///c:/path")]
    public async Task BuildUri_AcceptsTheUncPathOptionAndRoundTripsFileUris(string file, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var expression = $"let $o := map {{ 'unc-path': true() }} return build-uri(parse-uri('{file}', $o), $o)";
        await Assert.That(Show(expression)).IsEqualTo(file);
    }
}
