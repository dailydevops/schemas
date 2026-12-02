namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Uri;

using NetEvolve.Schemas.Xml.Datatypes.Uri;

public class UriReferenceCheckerTests
{
    [Test]
    [Arguments("")]
    [Arguments("http://example.org/a/b;p=1?q=1&r=[2]#f")]
    [Arguments("../a")]
    [Arguments("//host")]
    [Arguments("?q")]
    [Arguments("#f")]
    [Arguments("a/b:c")]
    [Arguments("./a:b")]
    [Arguments("urn:isbn:0451450523")]
    [Arguments("mailto:a@b.c?subject=x")]
    [Arguments("file:///etc/hosts")]
    [Arguments("http://user:pw@host:80/")]
    [Arguments("http://host:/")]
    [Arguments("http://a.b/%C3%A9")]
    [Arguments("http://example.org/é")]
    [Arguments("http://a/b c")]
    [Arguments("http://a/{x}|\^`<>\"")]
    [Arguments("http://[::1]:8080/")]
    [Arguments("http://[::]")]
    [Arguments("http://[1:2:3:4:5:6:7:8]")]
    [Arguments("http://u@[2001:db8::7]/")]
    [Arguments("http://[::ffff:192.0.2.1]/")]
    [Arguments("a'()*!~_-.b")]
    public async Task ValidReferences_AreAccepted(string reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        await Assert.That(UriReferenceChecker.IndexOfInvalid(reference)).IsEqualTo(-1);
    }

    [Test]
    [Arguments("http://[", 7)]
    [Arguments("http://[::1", 7)]
    [Arguments("http://[::1]x", 12)]
    [Arguments("http://[::g]", 9)]
    [Arguments("http://[1:2:3]", 14)]
    [Arguments("http://h:8x/", 9)]
    [Arguments("http://h]/", 8)]
    [Arguments("http://a/b[c]", 10)]
    [Arguments("a%zz", 1)]
    [Arguments("a%1", 1)]
    [Arguments("http://a/b%", 10)]
    [Arguments("a#b#c", 3)]
    [Arguments("a:", 2)]
    [Arguments("http:", 5)]
    [Arguments(":a", 0)]
    [Arguments("1a:b", 1)]
    [Arguments("a:b/c:d@e?f#g#h", 13)]
    [Arguments("a?b%x", 3)]
    [Arguments("#%", 1)]
    public async Task InvalidReferences_ReportTheFirstOffset(string reference, int offset)
    {
        ArgumentNullException.ThrowIfNull(reference);

        await Assert.That(UriReferenceChecker.IndexOfInvalid(reference)).IsEqualTo(offset);
    }
}
