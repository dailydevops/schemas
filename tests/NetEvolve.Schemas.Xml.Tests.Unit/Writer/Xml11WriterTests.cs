namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

public class Xml11WriterTests
{
    private static string Write11(Action<XmlWriter> body, XmlWriterOptions? options = null, bool declare = true)
    {
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, NewTable(), options);
        if (declare)
        {
            writer.StartDocument(new XmlDeclaration("1.1", "", null));
        }

        body(writer);
        return buffer.WrittenSpan.ToString();
    }

    private static void Doc(
        XmlWriter w,
        string? text = null,
        string? attribute = null,
        XmlTextKind kind = XmlTextKind.Text
    )
    {
        w.Start("a", attrs: attribute is null ? null : [new Att("b", attribute)]);
        if (text is not null)
        {
            w.Text(text, kind);
        }

        w.End("a");
    }

    private static XmlErrorCode? CodeOf(Action action) => Assert.Throws<XmlWriteException>(action).Code;

    [Test]
    public async Task StartDocument_Version11_WritesTheDeclaration()
    {
        var xml = Write11(w => Doc(w));

        await Assert.That(xml).IsEqualTo("<?xml version=\"1.1\"?><a/>");
    }

    [Test]
    [Arguments("\u0001", "&#x1;")]
    [Arguments("\u0008", "&#x8;")]
    [Arguments("\u000B", "&#xB;")]
    [Arguments("\u000C", "&#xC;")]
    [Arguments("\u000E", "&#xE;")]
    [Arguments("\u001F", "&#x1F;")]
    [Arguments("\u007F", "&#x7F;")]
    [Arguments("\u0084", "&#x84;")]
    [Arguments("\u0085", "&#x85;")]
    [Arguments("\u0086", "&#x86;")]
    [Arguments("\u009F", "&#x9F;")]
    [Arguments("\u2028", "&#x2028;")]
    [Arguments("\r", "&#xD;")]
    [Arguments("a<b\u0001&", "a&lt;b&#x1;&amp;")]
    public async Task Text_InVersion11_EscapesWhatAReaderWouldChange(string value, string expected)
    {
        var xml = Write11(w => Doc(w, text: value));

        await Assert.That(xml).IsEqualTo($"<?xml version=\"1.1\"?><a>{expected}</a>");
    }

    [Test]
    [Arguments("\u0001", "&#x1;")]
    [Arguments("\u0085", "&#x85;")]
    [Arguments("\u2028", "&#x2028;")]
    [Arguments("\r", "&#xD;")]
    [Arguments("\u009F", "&#x9F;")]
    [Arguments("\t\n\"", "&#9;&#10;&quot;")]
    public async Task Attribute_InVersion11_EscapesWhatAReaderWouldChange(string value, string expected)
    {
        var xml = Write11(w => Doc(w, attribute: value));

        await Assert.That(xml).IsEqualTo($"<?xml version=\"1.1\"?><a b=\"{expected}\"/>");
    }

    [Test]
    [Arguments("\u0085", "&#x85;")]
    [Arguments("\u2028", "&#x2028;")]
    [Arguments("\r", "&#xD;")]
    public async Task CData_InVersion11_WithLineEndCharacters_IsWrittenAsEscapedText(string value, string expected)
    {
        var xml = Write11(w => Doc(w, text: "x" + value, kind: XmlTextKind.CData));

        await Assert.That(xml).IsEqualTo($"<?xml version=\"1.1\"?><a>x{expected}</a>");
    }

    [Test]
    public async Task CData_InVersion11_WithRestrictedCharacter_IsRejected()
    {
        var code = CodeOf(() => Write11(w => Doc(w, text: "\u0001", kind: XmlTextKind.CData)));

        await Assert.That(code).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    [Arguments("\u0000")]
    [Arguments("\uD800")]
    [Arguments("\uFFFE")]
    public async Task Text_InVersion11_WithIllegalCharacter_IsRejected(string value)
    {
        var text = CodeOf(() => Write11(w => Doc(w, text: value)));
        var attribute = CodeOf(() => Write11(w => Doc(w, attribute: value)));

        await Assert.That(text).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(attribute).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    [Arguments("\u0001")]
    [Arguments("\u007F")]
    [Arguments("\u0085")]
    [Arguments("\u2028")]
    [Arguments("\r")]
    public async Task CommentAndProcessingInstruction_InVersion11_RejectWhatNoReferenceCanCarry(string value)
    {
        var comment = CodeOf(() => Write11(w => w.Comment(value)));
        var instruction = CodeOf(() => Write11(w => w.ProcessingInstruction(w.Names.Intern("pi".AsSpan()), value)));

        await Assert.That(comment).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(instruction).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task Doctype_AndNamespaceUris_InVersion11_RejectRestrictedCharacters()
    {
        var doctype = CodeOf(() => Write11(w => w.Doctype(new XmlDoctypeInfo("a", "", "", "<!-- \u0001 -->"))));
        var declared = CodeOf(() =>
            Write11(w =>
            {
                w.StartElement(N(w.Names, "a"), default);
                w.NamespaceDeclaration(w.Names.Intern("p".AsSpan()), w.Names.Intern("u\u0001".AsSpan()));
            })
        );
        var named = CodeOf(() => Write11(w => w.StartElement(N(w.Names, "a", "p", "u\u0085"), default)));

        await Assert.That(doctype).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(declared).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(named).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task Comment_InVersion11_WithoutRestrictedCharacters_IsWritten()
    {
        var xml = Write11(w => w.Comment("fine \u00A0"));

        await Assert.That(xml).IsEqualTo("<?xml version=\"1.1\"?><!--fine \u00A0-->");
    }

    [Test]
    public async Task Version10_KeepsLiteralBehavior()
    {
        var literal = Chars(
            (w, _) =>
            {
                w.StartDocument(new XmlDeclaration("1.0", "", null));
                Doc(w, text: "\u0085\u2028");
            }
        );
        var restricted = CodeOf(() =>
            Chars(
                (w, _) =>
                {
                    w.StartDocument(new XmlDeclaration("1.0", "", null));
                    Doc(w, text: "\u0001");
                }
            )
        );

        await Assert.That(literal).IsEqualTo("<?xml version=\"1.0\"?><a>\u0085\u2028</a>");
        await Assert.That(restricted).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task WithoutDeclaration_RestrictedCharacter_IsRejected()
    {
        var code = CodeOf(() => Write11(w => Doc(w, text: "\u0001"), declare: false));

        await Assert.That(code).IsSameReferenceAs(XmlErrorCodes.XML0002);
    }

    [Test]
    public async Task OmittedDeclaration_AndCanonicalOutput_KeepTheVersion10Rules()
    {
        var omitted = CodeOf(() =>
            Write11(w => Doc(w, text: "\u0001"), new XmlWriterOptions(omitXmlDeclaration: true))
        );
        var canonical = CodeOf(() => Write11(w => Doc(w, text: "\u0001"), new XmlWriterOptions(canonical: true)));
        var plain = Write11(w => Doc(w, text: "x\r"), new XmlWriterOptions(canonical: true));
        var c14n = Write11(
            w => Doc(w, text: "x"),
            new XmlWriterOptions(canonicalization: XmlCanonicalizationMethod.Xml11)
        );

        await Assert.That(omitted).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(canonical).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(plain).IsEqualTo("<a>x&#13;</a>");
        await Assert.That(c14n).IsEqualTo("<a>x</a>");
    }

    [Test]
    public async Task Version11_WithUtf16Bytes_WritesTheDeclarationAndReferences()
    {
        var bytes = Bytes(
            (w, _) =>
            {
                w.StartDocument(new XmlDeclaration("1.1", "", null));
                Doc(w, text: "\u0001");
            },
            encoding: XmlWriterEncoding.Utf16
        );

        await Assert
            .That(System.Text.Encoding.Unicode.GetString(bytes))
            .IsEqualTo("\uFEFF<?xml version=\"1.1\" encoding=\"UTF-16\"?><a>&#x1;</a>");
    }

    [Test]
    public async Task NamespaceDeclaration_EmptyUriForAPrefix_UndeclaresInXml11()
    {
        var xml = Write11(w =>
        {
            w.Start("r", decls: [("p", "u")]);
            w.Start("a", decls: [("p", "")]);
            w.End("a");
            w.End("r");
        });

        await Assert.That(xml).Contains("<a xmlns:p=\"\"/>");
    }

    [Test]
    public async Task StartElement_PrefixUndeclaredInScope_IsDeclaredAgainInsteadOfUsingAFreshPrefix()
    {
        var xml = Write11(w =>
        {
            w.Start("r", "p", "u", decls: [("p", "u")]);
            w.Start("a", decls: [("p", "")]);
            w.Start("c", "p", "v");
            w.End("c", "p", "v");
            w.End("a");
            w.End("r", "p", "u");
        });

        await Assert.That(xml).Contains("<a xmlns:p=\"\"><p:c xmlns:p=\"v\"/></a>");
    }
}
