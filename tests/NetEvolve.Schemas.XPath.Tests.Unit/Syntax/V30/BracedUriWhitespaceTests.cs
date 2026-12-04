namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30;

using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

// XPath 3.0/3.1 section 2: the namespace URI of a URIQualifiedName is whitespace normalized
// according to xs:anyURI (whiteSpace=collapse): trimmed, inner runs of #x20 #x9 #xA #xD become one space.
public class BracedUriWhitespaceTests
{
    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Parse_BracedUriWithOuterWhitespace_TrimsTheUri(XPathVersion version)
    {
        await Assert
            .That(Tree("Q{ urn:x }local", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=QualifiedName,LocalName=local,NamespaceUri=urn:x>)");
        await Assert.That(Tree("Q{\t\r\nurn:x \n}local", version)).IsEqualTo(Tree("Q{urn:x}local", version));
    }

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Parse_BracedUriWithInnerWhitespace_CollapsesRuns(XPathVersion version) =>
        await Assert
            .That(Tree("Q{  urn:a \t\n b   c  }local", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=QualifiedName,LocalName=local,NamespaceUri=urn:a b c>)");

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Parse_BracedUriWithSingleInnerSpace_KeepsIt(XPathVersion version) =>
        await Assert
            .That(Tree("Q{ urn:a b }local", version))
            .IsEqualTo("AxisStep<Axis=Child>(NameTest<Kind=QualifiedName,LocalName=local,NamespaceUri=urn:a b>)");

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Parse_BracedUriOnlyWhitespace_YieldsTheEmptyUri(XPathVersion version) =>
        await Assert.That(Tree("Q{ \t }local", version)).IsEqualTo(Tree("Q{}local", version));

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Parse_BracedNameInNonStepPositions_TrimsTheUri(XPathVersion version)
    {
        await Assert.That(Tree("$Q{ urn:x }v", version)).IsEqualTo(Tree("$Q{urn:x}v", version));
        await Assert.That(Tree("Q{ urn:x }f#2", version)).IsEqualTo(Tree("Q{urn:x}f#2", version));
        await Assert.That(Tree("Q{ urn:x }f(1)", version)).IsEqualTo(Tree("Q{urn:x}f(1)", version));
        await Assert.That(Tree("1 cast as Q{ urn:x }t", version)).IsEqualTo(Tree("1 cast as Q{urn:x}t", version));
    }
}
