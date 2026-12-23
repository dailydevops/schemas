namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Syntax;

public class PrologCursorTests
{
    [Test]
    public async Task TryReadWord_MatchingKeyword_AdvancesPastItAndTheBlanksAfterIt()
    {
        var cursor = new PrologCursor("  xquery   (: c :)  version", 0);

        await Assert.That(cursor.TryReadWord("xquery")).IsTrue();
        await Assert.That(cursor.TryReadWord("version")).IsTrue();
        await Assert.That(cursor.AtEnd).IsTrue();
    }

    [Test]
    public async Task TryReadWord_OtherWord_LeavesThePositionAlone()
    {
        var cursor = new PrologCursor("xquery-x version", 0);
        var start = cursor.Position;

        await Assert.That(cursor.TryReadWord("xquery")).IsFalse();
        await Assert.That(cursor.Position).IsEqualTo(start);
    }

    [Test]
    [Arguments("xquery:x", false)]
    [Arguments("xquery.x", false)]
    [Arguments("xquery_x", false)]
    [Arguments("xquery1", false)]
    [Arguments("xquery(", true)]
    [Arguments("xquery;", true)]
    [Arguments("xquery\"", true)]
    public async Task TryReadWord_NameCharacterAfterTheWord_IsNotAKeyword(string text, bool expected) =>
        await Assert.That(new PrologCursor(text, 0).TryReadWord("xquery")).IsEqualTo(expected);

    [Test]
    public async Task PeekWord_ReturnsTheNextWordWithoutConsumingIt()
    {
        var cursor = new PrologCursor("declare  xqtest", 0);

        await Assert.That(cursor.PeekWord()).IsEqualTo("declare");
        await Assert.That(cursor.PeekWord()).IsEqualTo("declare");
        await Assert.That(new PrologCursor("; x", 0).PeekWord()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task SkipBlanks_NestedCommentsAndWhitespace_AreSkipped()
    {
        var cursor = new PrologCursor(" \t\r\n(: a (: b :) c :)\n  x", 0);

        cursor.SkipBlanks();

        await Assert.That(cursor.Position).IsEqualTo(cursor.Text.Length - 1);
    }

    [Test]
    public async Task SkipBlanks_UnterminatedComment_RaisesXPST0003()
    {
        var failure = Assert.Throws<XPathException>(() => new PrologCursor("(: open (: nested :)", 0).SkipBlanks());

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(failure.Diagnostic.Offset).IsEqualTo(0);
    }

    [Test]
    public async Task ReadStringLiteral_DecodesAndConsumes()
    {
        var cursor = new PrologCursor("  \"a&amp;b\" ;", 0);

        await Assert.That(cursor.ReadStringLiteral()).IsEqualTo("a&b");
        cursor.ExpectSeparator();
        await Assert.That(cursor.AtEnd).IsTrue();
    }

    [Test]
    [Arguments("x")]
    [Arguments("1")]
    [Arguments("")]
    [Arguments("\"open")]
    public async Task ReadStringLiteral_NoLiteral_RaisesXPST0003(string text)
    {
        var failure = Assert.Throws<XPathException>(() => new PrologCursor(text, 0).ReadStringLiteral());

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task ReadStringLiteral_CoversTheDoubledQuote()
    {
        var cursor = new PrologCursor("'it''s' x", 0);

        await Assert.That(cursor.ReadStringLiteral()).IsEqualTo("it's");
        await Assert.That(cursor.TryReadWord("x")).IsTrue();
    }

    [Test]
    public async Task ExpectSeparator_Missing_RaisesXPST0003()
    {
        var failure = Assert.Throws<XPathException>(() => new PrologCursor("x", 0).ExpectSeparator());

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Reset_RestoresAnEarlierPosition()
    {
        var cursor = new PrologCursor("a b", 0);
        var start = cursor.Position;
        _ = cursor.TryReadWord("a");

        cursor.Reset(start);

        await Assert.That(cursor.TryReadWord("a")).IsTrue();
    }
}
