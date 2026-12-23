namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Syntax;

public class StringLiteralDecoderTests
{
    [Test]
    [Arguments("\"abc\"", "abc")]
    [Arguments("'abc'", "abc")]
    [Arguments("\"\"", "")]
    [Arguments("\"a&amp;b\"", "a&b")]
    [Arguments("\"&lt;&gt;&amp;&quot;&apos;\"", "<>&\"'")]
    [Arguments("\"&#x41;&#66;\"", "AB")]
    [Arguments("\"it\"\"s\"", "it\"s")]
    [Arguments("'it''s'", "it's")]
    [Arguments("\"&#x1F600;\"", "\U0001F600")]
    [Arguments("\"&#x9;\"", "\t")]
    public async Task Decode_Literal_ReturnsTheValue(string literal, string expected) =>
        await Assert.That(XQueryStringLiterals.Decode(literal, 0)).IsEqualTo(expected);

    [Test]
    [Arguments("\"&bogus;\"", "XPST0003", 1, 7)]
    [Arguments("\"ab&amp\"", "XPST0003", 3, 4)]
    [Arguments("\"a&\"", "XPST0003", 2, 1)]
    [Arguments("\"&#;\"", "XPST0003", 1, 3)]
    [Arguments("\"&#xG;\"", "XPST0003", 1, 5)]
    [Arguments("\"&#0;\"", "XQST0090", 1, 4)]
    [Arguments("\"x&#xD800;\"", "XQST0090", 2, 8)]
    [Arguments("\"&#x110000;\"", "XQST0090", 1, 10)]
    public async Task Decode_BadReference_RaisesTheCodeAtTheReference(
        string literal,
        string code,
        int offset,
        int length
    )
    {
        var failure = Assert.Throws<XPathException>(() => XQueryStringLiterals.Decode(literal, 0));

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo(code);
        await Assert.That(failure.Diagnostic.Offset).IsEqualTo(offset);
        await Assert.That(failure.Diagnostic.Length).IsEqualTo(length);
    }

    [Test]
    public async Task Decode_Offset_ShiftsTheDiagnostic()
    {
        var failure = Assert.Throws<XPathException>(() => XQueryStringLiterals.Decode("\"&#0;\"", 40));

        await Assert.That(failure!.Diagnostic.Offset).IsEqualTo(41);
    }

    [Test]
    public async Task Decode_ValueWithoutReferences_IsReturnedWithoutCopyingTwice()
    {
        var value = XQueryStringLiterals.Decode("\"plain text\"", 0);

        await Assert.That(value).IsEqualTo("plain text");
    }
}
