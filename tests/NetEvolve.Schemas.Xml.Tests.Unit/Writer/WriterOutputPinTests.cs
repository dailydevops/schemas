namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

/// <summary>
/// Pins the exact output of the writer for a broad set of documents, so that changes to the event path (the tree pump
/// and the per-event work of the writer) cannot alter a single byte. The writer has no indentation option.
/// </summary>
public class WriterOutputPinTests
{
    private static string PumpChars(string xml, XmlWriterOptions? options = null)
    {
        var tree = XmlDocumentLoader.Load(xml.AsSpan());
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, tree.Names, options);
        XmlTreePump.Pump(tree.Document, writer);

        return buffer.WrittenSpan.ToString();
    }

    private static byte[] PumpBytes(string xml, XmlWriterOptions? options = null)
    {
        var tree = XmlDocumentLoader.Load(xml.AsSpan());
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new XmlWriter(buffer, tree.Names, options))
        {
            XmlTreePump.Pump(tree.Document, writer);
        }

        return buffer.WrittenSpan.ToArray();
    }

    [Test]
    [Arguments("<a/>", "<a/>")]
    [Arguments("<a></a>", "<a/>")]
    [Arguments("<a><b/><c></c></a>", "<a><b/><c/></a>")]
    [Arguments("<a x=\"1\" y='2'/>", "<a x=\"1\" y=\"2\"/>")]
    [Arguments("<a x=\"&lt;&amp;&gt;&quot;&#9;&#10;&#13;'\"/>", "<a x=\"&lt;&amp;&gt;&quot;&#9;&#10;&#13;'\"/>")]
    [Arguments("<a>x &amp; y &lt; z &gt; w &#13; v</a>", "<a>x &amp; y &lt; z &gt; w &#13; v</a>")]
    [Arguments("<a><![CDATA[<x>&]]></a>", "<a>&lt;x&gt;&amp;</a>")]
    [Arguments("<a><!-- c --><?pi data?><?empty?></a>", "<a><!-- c --><?pi data?><?empty?></a>")]
    [Arguments("<!--before--><a/><?after x?>", "<!--before--><a/><?after x?>")]
    [Arguments("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a>é€\U0001F600</a>", "<a>é€\U0001F600</a>")]
    [Arguments("<a>one<b>two</b>three<c/>four</a>", "<a>one<b>two</b>three<c/>four</a>")]
    [Arguments(
        "<a xmlns=\"urn:d\" xmlns:p=\"urn:p\"><p:b p:at=\"1\" at=\"2\"><c/></p:b></a>",
        "<a xmlns=\"urn:d\" xmlns:p=\"urn:p\"><p:b p:at=\"1\" at=\"2\"><c/></p:b></a>"
    )]
    [Arguments(
        "<a xmlns=\"urn:d\"><b xmlns=\"\"><c xmlns=\"urn:e\"/></b></a>",
        "<a xmlns=\"urn:d\"><b xmlns=\"\"><c xmlns=\"urn:e\"/></b></a>"
    )]
    [Arguments(
        "<p:a xmlns:p=\"urn:p\"><p:b xmlns:p=\"urn:q\"/><p:c/></p:a>",
        "<p:a xmlns:p=\"urn:p\"><p:b xmlns:p=\"urn:q\"/><p:c/></p:a>"
    )]
    [Arguments("<a xmlns:x=\"urn:x\" xml:lang=\"en\" x:k=\"v\"/>", "<a xmlns:x=\"urn:x\" xml:lang=\"en\" x:k=\"v\"/>")]
    public async Task Pump_WritesTheModelExactly(string xml, string expected) =>
        await Assert.That(PumpChars(xml)).IsEqualTo(expected);

    [Test]
    public async Task Pump_Bytes_AreUtf8_WithoutBom_AndEqualTheCharacterOutput()
    {
        const string xml = "<a xmlns=\"urn:d\" k=\"é\"><b>€\U0001F600&amp;</b><!--ü--></a>";
        var bytes = PumpBytes(xml);

        await Assert.That(Encoding.UTF8.GetString(bytes)).IsEqualTo(PumpChars(xml));
        await Assert.That(bytes.AsSpan(0, 3).SequenceEqual("<a "u8)).IsTrue();
        await Assert
            .That(Encoding.UTF8.GetString(bytes))
            .IsEqualTo("<a xmlns=\"urn:d\" k=\"é\"><b>€\U0001F600&amp;</b><!--ü--></a>");
    }

    [Test]
    public async Task Pump_Utf16_WritesBomAndLittleEndianBytes()
    {
        const string xml = "<a k=\"é\">€\U0001F600</a>";
        var bytes = PumpBytes(xml, new XmlWriterOptions(encoding: XmlWriterEncoding.Utf16));

        await Assert.That(bytes[0]).IsEqualTo((byte)0xFF);
        await Assert.That(bytes[1]).IsEqualTo((byte)0xFE);
        await Assert.That(Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2)).IsEqualTo(PumpChars(xml));
        await Assert.That(bytes.Length).IsEqualTo(2 + (PumpChars(xml).Length * 2));
    }

    [Test]
    public async Task Pump_OmitXmlDeclarationAndCanonical_KeepTheirShapes()
    {
        const string xml = "<a b=\"2\" a=\"1\"><c/></a>";

        await Assert
            .That(PumpChars(xml, new XmlWriterOptions(omitXmlDeclaration: true)))
            .IsEqualTo("<a b=\"2\" a=\"1\"><c/></a>");
        await Assert
            .That(PumpChars(xml, new XmlWriterOptions(canonical: true)))
            .IsEqualTo("<a a=\"1\" b=\"2\"><c></c></a>");
    }

    [Test]
    public async Task Pump_ThroughStream_EqualsTheBufferOutput(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string xml = "<a xmlns=\"urn:d\"><b id=\"1\">t</b><b id=\"2\"/></a>";
        var tree = XmlDocumentLoader.Load(xml.AsSpan());
        using var stream = new MemoryStream();
        using (var writer = new XmlWriter(stream, tree.Names))
        {
            XmlTreePump.Pump(tree.Document, writer);
            await writer.FlushAsync(cancellationToken);
        }

        await Assert.That(Encoding.UTF8.GetString(stream.ToArray())).IsEqualTo(PumpChars(xml));
    }

    [Test]
    public async Task Pump_PastTheScratchBuffer_AndAcrossASurrogatePair_StaysIntact()
    {
        // Text long enough to cross the 1024-character scratch buffer of the byte adapter several times, with
        // surrogate pairs at every offset modulo 3 so one pair straddles a flush boundary.
        var sb = new StringBuilder("<a>");
        for (var i = 0; i < 700; i++)
        {
            _ = sb.Append(i % 3 == 0 ? "\U0001F600" : "xy").Append(i % 5 == 0 ? "&amp;" : "<b/>");
        }

        var xml = sb.Append("</a>").ToString();
        var chars = PumpChars(xml);
        var bytes = PumpBytes(xml);

        await Assert.That(chars.Length).IsGreaterThan(4096);
        await Assert.That(Encoding.UTF8.GetString(bytes)).IsEqualTo(chars);
        await Assert.That(Encoding.UTF8.GetBytes(chars).AsSpan().SequenceEqual(bytes)).IsTrue();
    }

    [Test]
    [Arguments(1)]
    [Arguments(500)]
    [Arguments(1019)]
    [Arguments(1022)]
    public async Task Pump_Bytes_MarkupOfAnyLength_EqualsTheCharacterOutput(int nameLength)
    {
        // Tags and attributes below and past the length of the scratch buffer (1024), after a text of varying length so that
        // tags and attributes start at many positions of that buffer.
        var name = new string('n', nameLength);
        var sb = new StringBuilder("<r xmlns=\"urn:d\" xmlns:p=\"urn:p\">");
        for (var i = 0; i < 40; i++)
        {
            _ = sb.Append('t', i * 7 % 53)
                .Append("<p:")
                .Append(name)
                .Append(" xmlns:q=\"urn:q\" p:")
                .Append(name)
                .Append("=\"v\" q:a=\"&amp;é\"><")
                .Append(name)
                .Append(">x</")
                .Append(name)
                .Append("></p:")
                .Append(name)
                .Append('>');
        }

        var xml = sb.Append("</r>").ToString();

        await Assert.That(PumpChars(xml)).IsEqualTo(xml);
        await Assert.That(Encoding.UTF8.GetString(PumpBytes(xml))).IsEqualTo(xml);
    }

    [Test]
    public async Task Events_Declaration_IsWrittenPerOutputKind()
    {
        static void Script(XmlWriter w, bool standalone)
        {
            w.StartDocument(new XmlDeclaration("1.0", "", standalone ? true : null));
            w.Start("a");
            w.End("a");
            w.EndDocument();
        }

        await Assert.That(Chars((w, _) => Script(w, false))).IsEqualTo("<?xml version=\"1.0\"?><a/>");
        await Assert.That(Chars((w, _) => Script(w, true))).IsEqualTo("<?xml version=\"1.0\" standalone=\"yes\"?><a/>");
        await Assert
            .That(Encoding.UTF8.GetString(Bytes((w, _) => Script(w, true))))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><a/>");

        var utf16 = Bytes((w, _) => Script(w, false), encoding: XmlWriterEncoding.Utf16);
        await Assert.That(utf16[0]).IsEqualTo((byte)0xFF);
        await Assert
            .That(Encoding.Unicode.GetString(utf16, 2, utf16.Length - 2))
            .IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-16\"?><a/>");
    }

    [Test]
    public async Task Events_CData_CommentsAndInstructions_AreWrittenExactly()
    {
        var output = Chars(
            (w, t) =>
            {
                w.StartDocument(default);
                w.Comment(" top ");
                w.ProcessingInstruction(t.Intern("target"), "d a t a");
                w.Start("r");
                w.Text("a]]>b", XmlTextKind.CData);
                w.Text("plain<", XmlTextKind.CData);
                w.Text("cr\rlf", XmlTextKind.CData);
                w.Text("", XmlTextKind.Text);
                w.Text("x&y", XmlTextKind.Text);
                w.Comment("");
                w.ProcessingInstruction(t.Intern("bare"), "");
                w.End("r");
                w.Comment("tail");
                w.EndDocument();
            }
        );

        await Assert
            .That(output)
            .IsEqualTo(
                "<!-- top --><?target d a t a?><r><![CDATA[a]]]]><![CDATA[>b]]><![CDATA[plain<]]>cr&#13;lfx&amp;y<!----><?bare?></r><!--tail-->"
            );
    }

    [Test]
    public async Task Events_NamespaceFixup_AddsDeclarationsAndFreshPrefixes()
    {
        var output = Chars(
            (w, _) =>
            {
                w.Start("a", "", "urn:d");
                w.Start("b", "p", "urn:p", attrs: [new Att("k", "v", "q", "urn:q"), new Att("m", "n", "", "")]);
                w.Start("c", "p", "urn:other", attrs: [new Att("z", "1", "p", "urn:p")]);
                w.End("c", "p", "urn:other");
                w.End("b", "p", "urn:p");
                w.Start("d", "", "", decls: [("", "urn:d")]);
                w.End("d");
                w.Start("e", "", "urn:e", attrs: [new Att("l", "2", "xml", "http://www.w3.org/XML/1998/namespace")]);
                w.End("e", "", "urn:e");
                w.End("a", "", "urn:d");
                w.EndDocument();
            }
        );

        await Assert
            .That(output)
            .IsEqualTo(
                "<a xmlns=\"urn:d\"><p:b xmlns:p=\"urn:p\" xmlns:q=\"urn:q\" q:k=\"v\" m=\"n\">"
                    + "<ns1:c xmlns:ns1=\"urn:other\" p:z=\"1\"/></p:b>"
                    + "<d xmlns=\"\"/><e xmlns=\"urn:e\" xml:l=\"2\"/></a>"
            );
    }

    [Test]
    public async Task Events_Xml11_WritesReferencesForRestrictedCharacters()
    {
        var output = Chars(
            (w, _) =>
            {
                w.StartDocument(new XmlDeclaration("1.1", "", null));
                w.Start("a", attrs: [new Att("k", "\u0001\u0085\u2028x")]);
                w.Text("\u0002\r\u007F\u2028", XmlTextKind.Text);
                w.End("a");
                w.EndDocument();
            }
        );

        await Assert
            .That(output)
            .IsEqualTo("<?xml version=\"1.1\"?><a k=\"&#x1;&#x85;&#x2028;x\">&#x2;&#xD;&#x7F;&#x2028;</a>");
    }

    [Test]
    public async Task Events_Doctype_IsWritten()
    {
        var output = Chars(
            (w, _) =>
            {
                w.StartDocument(default);
                w.Doctype(
                    new XmlDoctypeInfo("a".AsSpan(), "-//P".AsSpan(), "s.dtd".AsSpan(), "<!ENTITY e \"v\">".AsSpan())
                );
                w.Start("a");
                w.End("a");
                w.EndDocument();
            }
        );

        await Assert.That(output).IsEqualTo("<!DOCTYPE a PUBLIC \"-//P\" \"s.dtd\" [<!ENTITY e \"v\">]><a/>");
    }

    [Test]
    public async Task Events_Canonical_SortsAttributes_AndExpandsEmptyElements()
    {
        var output = Chars(
            (w, _) =>
            {
                w.Start(
                    "a",
                    "",
                    "urn:d",
                    decls: [("z", "urn:z")],
                    attrs: [new Att("b", "\t\"<>\r"), new Att("a", "&")]
                );
                w.Start("c", "", "urn:d");
                w.End("c", "", "urn:d");
                w.Text("t\r>", XmlTextKind.CData);
                w.End("a", "", "urn:d");
                w.EndDocument();
            },
            canonical: true
        );

        await Assert
            .That(output)
            .IsEqualTo(
                "<a a=\"&amp;\" b=\"&#9;&quot;&lt;&gt;&#13;\" xmlns=\"urn:d\" xmlns:z=\"urn:z\"><c></c>t&#13;&gt;</a>"
            );
    }

    [Test]
    public async Task Events_RepeatedNames_AcrossManyElements_WriteTheSameWay()
    {
        var output = Chars(
            (w, _) =>
            {
                w.Start("r", "", "urn:d", attrs: [new Att("id", "0")]);
                for (var i = 0; i < 40; i++)
                {
                    w.Start(
                        "i",
                        "",
                        "urn:d",
                        attrs: [new Att("id", i.ToString(System.Globalization.CultureInfo.InvariantCulture))]
                    );
                    w.Text("v", XmlTextKind.Text);
                    w.End("i", "", "urn:d");
                }

                w.End("r", "", "urn:d");
                w.EndDocument();
            }
        );

        var expected = new StringBuilder("<r xmlns=\"urn:d\" id=\"0\">");
        for (var i = 0; i < 40; i++)
        {
            _ = expected.Append("<i id=\"").Append(i).Append("\">v</i>");
        }

        await Assert.That(output).IsEqualTo(expected.Append("</r>").ToString());
    }

    [Test]
    [Arguments("", "")]
    [Arguments("&", "&amp;")]
    [Arguments("<", "&lt;")]
    [Arguments(">", "&gt;")]
    [Arguments("\r", "&#13;")]
    [Arguments("\"", "&quot;")]
    [Arguments("\t", "&#9;")]
    [Arguments("\n", "&#10;")]
    [Arguments("'", "'")]
    [Arguments("\u007F\u0085\u2028", "\u007F\u0085\u2028")]
    [Arguments("\uD7FF\uE000\uFFFD\U0001F600", "\uD7FF\uE000\uFFFD\U0001F600")]
    public async Task Events_Values_AreEscapedAtEveryPosition(string special, string inAttribute)
    {
        // Text keeps quote, tab and line feed; attribute values write them as references.
        var inText = special is "\"" or "\t" or "\n" ? special : inAttribute;

        foreach (var before in new[] { 0, 1, 7, 8, 15, 16, 31, 33, 1100 })
        {
            var head = new string('x', before);
            var value = head + special + "yz";
            var output = Chars(
                (w, _) =>
                {
                    w.Start("a", attrs: [new Att("k", value), new Att("m", head)]);
                    w.Text(value.Length == 0 ? "t" : value, XmlTextKind.Text);
                    w.End("a");
                    w.EndDocument();
                }
            );

            await Assert.That(output).IsEqualTo($"<a k=\"{head}{inAttribute}yz\" m=\"{head}\">{head}{inText}yz</a>");
        }
    }

    [Test]
    [Arguments("\u0000")]
    [Arguments("\u0001")]
    [Arguments("\u001F")]
    [Arguments("\uD800")]
    [Arguments("\uDC00")]
    [Arguments("\uFFFE")]
    [Arguments("\uFFFF")]
    public async Task Events_InvalidCharacter_ThrowsAtEveryPosition_AndWritesNothing(string invalid)
    {
        foreach (var before in new[] { 0, 1, 8, 16, 33 })
        {
            var value = new string('x', before) + invalid + "&y";
            var table = NewTable();
            var buffer = new ArrayBufferWriter<char>();
            using var writer = new XmlWriter(buffer, table);
            writer.Start("a");
            writer.StartElement(N(table, "b"), default);

            var attribute = Assert.Throws<XmlWriteException>(() => writer.Attribute(N(table, "k"), value));
            writer.EndAttributes();
            var text = Assert.Throws<XmlWriteException>(() => writer.Text(value, XmlTextKind.Text));
            var cdata = Assert.Throws<XmlWriteException>(() => writer.Text(value, XmlTextKind.CData));

            await Assert.That(attribute.Code).IsEqualTo(XmlErrorCodes.XML0002);
            await Assert.That(text.Code).IsEqualTo(XmlErrorCodes.XML0002);
            await Assert.That(cdata.Code).IsEqualTo(XmlErrorCodes.XML0002);
            await Assert.That(buffer.WrittenSpan.ToString()).IsEqualTo("<a><b");
        }
    }

    [Test]
    public async Task Events_OneLocalName_WithChangingPrefixesAndNamespaces_WritesEachName()
    {
        var output = Chars(
            (w, _) =>
            {
                w.Start("r");
                for (var i = 0; i < 2; i++)
                {
                    w.Start("n");
                    w.End("n");
                    w.Start("n", "p", "urn:p");
                    w.Start("n", "", "urn:d");
                    w.Start("n", "p", "urn:q");
                    w.End("n", "p", "urn:q");
                    w.End("n", "", "urn:d");
                    w.End("n", "p", "urn:p");
                }

                w.End("r");
                w.EndDocument();
            }
        );

        const string Round = "<n/><p:n xmlns:p=\"urn:p\"><n xmlns=\"urn:d\"><ns1:n xmlns:ns1=\"urn:q\"/></n></p:n>";

        await Assert.That(output).IsEqualTo("<r>" + Round + Round + "</r>");
    }

    [Test]
    [Arguments("p", "", "XML3001")]
    [Arguments("xmlns", "urn:p", "XML3002")]
    [Arguments("1", "urn:p", "XML3004")]
    [Arguments("q", "urn:\u0001", "XML0002")]
    public async Task Events_InvalidName_AfterAValidOneOfTheSameLocalName_Throws(
        string prefix,
        string namespaceName,
        string code
    )
    {
        var table = NewTable();
        var buffer = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(buffer, table);
        writer.Start("r");
        writer.Start("n", "q", "urn:q");
        writer.End("n", "q", "urn:q");

        var error = Assert.Throws<XmlWriteException>(() =>
            writer.StartElement(N(table, "n", prefix, namespaceName), default)
        );

        await Assert.That(error!.Code.ToString()).IsEqualTo(code);
        await Assert.That(buffer.WrittenSpan.ToString()).IsEqualTo("<r><q:n xmlns:q=\"urn:q\"/>");
    }

    [Test]
    public async Task Events_ManyDistinctNames_AreWrittenExactly()
    {
        var expected = new StringBuilder("<r>");
        var output = Chars(
            (w, names) =>
            {
                w.Start("r");
                for (var i = 0; i < 5000; i++)
                {
                    var name = "n" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    for (var j = 0; j < 2; j++)
                    {
                        w.Start(name);
                        w.Text("v", XmlTextKind.Text);
                        w.End(name);
                        _ = expected.Append('<').Append(name).Append(">v</").Append(name).Append('>');
                    }
                }

                w.End("r");
                w.EndDocument();
            }
        );

        await Assert.That(output).IsEqualTo(expected.Append("</r>").ToString());
    }
}
