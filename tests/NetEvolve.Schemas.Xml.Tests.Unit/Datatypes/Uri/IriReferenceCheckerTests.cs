namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Uri;

using NetEvolve.Schemas.Xml.Datatypes.Uri;

public class IriReferenceCheckerTests
{
    [Test]
    [Arguments("")]
    [Arguments("http://example.org/a/b?q=1#f")]
    [Arguments("../a")]
    [Arguments("//host")]
    [Arguments("?q")]
    [Arguments("#f")]
    [Arguments("a:")]
    [Arguments("x:y:z")]
    [Arguments("./a:b")]
    [Arguments("urn:isbn:0451450523")]
    [Arguments("mailto:a@b.c")]
    [Arguments("http://")]
    [Arguments("http://host:/")]
    [Arguments("http://user:pw@host:80/")]
    [Arguments("http://a.b/%C3%A9")]
    [Arguments("http://example.org/é")]
    [Arguments("http://[::1]:8080/")]
    [Arguments("http://[::]")]
    [Arguments("http://[1:2:3:4:5:6:7:8]")]
    [Arguments("http://[2001:db8::7]/")]
    [Arguments("http://[::ffff:192.0.2.1]/")]
    [Arguments("http://[v1.fe80::a+en1]/")]
    [Arguments("a?/?:@")]
    [Arguments("a#/?:@")]
    [Arguments("a ")] // ucschar lower bound
    [Arguments("a𐀀")] // U+10000
    [Arguments("a🿽")] // U+1FFFD, upper bound of plane 1
    [Arguments("a󡀀")] // U+E1000
    [Arguments("a?")] // iprivate in a query
    [Arguments("a?󰀀")] // U+F0000 iprivate in a query
    [Arguments("a?􏿽")] // U+10FFFD iprivate in a query
    public async Task Valid_References_AreAccepted(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);

        await Assert.That(IriReferenceChecker.IndexOfInvalid(lexical)).IsEqualTo(-1);
    }

    [Test]
    [Arguments("http://[", 7)]
    [Arguments("http://[::1", 7)]
    [Arguments("http://[::1]x", 12)]
    [Arguments("http://[1.2.3.4]", 15)]
    [Arguments("http://[v]", 9)]
    [Arguments("http://host:80a/", 14)]
    [Arguments("http://a b", 8)]
    [Arguments("http://a/b c", 10)]
    [Arguments("a b", 1)]
    [Arguments("%zz", 0)]
    [Arguments("a%2", 1)]
    [Arguments("%", 0)]
    [Arguments("1a:b", 2)]
    [Arguments(":a", 0)]
    [Arguments("a#b#c", 3)]
    [Arguments("a\u009f", 1)] // just below ucschar
    [Arguments("a#", 2)] // iprivate only in a query
    [Arguments("a/", 2)]
    [Arguments("a󠀀", 1)] // U+E0000 is excluded
    [Arguments("a🿾", 1)] // U+1FFFE is a noncharacter
    [Arguments("a/󰀀", 2)] // U+F0000 outside a query
    [Arguments("a\ud800", 1)] // lone high surrogate
    [Arguments("a\udc00", 1)] // lone low surrogate
    [Arguments("a<b", 1)]
    [Arguments("a\b", 1)]
    public async Task Invalid_References_ReportTheFirstInvalidOffset(string lexical, int offset)
    {
        ArgumentNullException.ThrowIfNull(lexical);

        await Assert.That(IriReferenceChecker.IndexOfInvalid(lexical)).IsEqualTo(offset);
    }

    [Test]
    [Arguments("http://[1:2:3:4:5:6:7:8:9]")]
    [Arguments("http://[1::2::3]")]
    [Arguments("http://[::1.2.3.256]")]
    [Arguments("http://[::1.2.3]")]
    [Arguments("http://[12345::]")]
    [Arguments("http://[1:2]")]
    [Arguments("http://[:1::]")]
    [Arguments("http://[1::2:]")]
    [Arguments("http://[g::]")]
    public async Task Malformed_IpLiterals_AreRejected(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);

        await Assert.That(IriReferenceChecker.IndexOfInvalid(lexical)).IsGreaterThanOrEqualTo(8);
    }
}
