namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// XPath 4.0 <c>fn:serialize</c> raises SEPM0009 when the XML declaration is omitted (which is the default of the function) and the
/// <c>standalone</c> parameter asks for it, or the version is not 1.0 and a <c>doctype-system</c> is given. XPath 3.1 keeps accepting the
/// combinations.
/// </summary>
public class SerializeDeclarationConflictTests
{
    [Test]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': true(), 'standalone': true()})"
    )]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': true(), 'standalone': false()})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'xml', 'standalone': false()})")]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'version': '1.1', 'omit-xml-declaration': true(), 'doctype-system': 'http://example.com/dtd'})"
    )]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'version': '1.1', 'doctype-system': 'http://example.com/dtd'})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'xhtml', 'standalone': true()})")]
    public async Task Serialize_OmittedDeclarationWithStandaloneOrVersionAndDoctype_UnderVersion40_IsSepm0009(
        string expression
    ) => await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo("SEPM0009");

    [Test]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': false(), 'standalone': true()})"
    )]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': false(), 'standalone': 'omit'})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'xml', 'standalone': 'omit'})")]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'version': '1.0', 'doctype-system': 'http://example.com/dtd'})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'xml', 'version': '1.1'})")]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': false(), 'version': '1.1', 'doctype-system': 'http://example.com/dtd'})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'text', 'standalone': true()})")]
    public async Task Serialize_ConsistentParameters_UnderVersion40_AreAccepted(string expression) =>
        await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo(string.Empty);

    [Test]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'omit-xml-declaration': true(), 'standalone': true()})"
    )]
    [Arguments("serialize(parse-xml('<a/>'), map {'method': 'xml', 'standalone': false()})")]
    [Arguments(
        "serialize(parse-xml('<a/>'), map {'method': 'xml', 'version': '1.1', 'doctype-system': 'http://example.com/dtd'})"
    )]
    public async Task Serialize_SameCombinations_UnderVersion31_AreAccepted(string expression) =>
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo(string.Empty);
}
