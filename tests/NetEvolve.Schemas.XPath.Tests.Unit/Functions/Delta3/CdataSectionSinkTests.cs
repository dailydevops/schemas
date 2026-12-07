namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.Xml.Writer;
using NetEvolve.Schemas.XPath.Functions.Delta3;

public class CdataSectionSinkTests
{
    [Test]
    public async Task Write_EveryMarkupKind_IsForwardedAndOnlyListedTextBecomesCdata(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var output = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(output, new SpanInterningNameTable(64));
        var sink = new CdataSectionSink(writer, new HashSet<string>(StringComparer.Ordinal) { "Q{}c" });
        var root = writer.Names.Intern(string.Empty, "r", string.Empty);
        var c = writer.Names.Intern(string.Empty, "c", string.Empty);
        var declaration = new XmlDeclaration(string.Empty, string.Empty, null);

        sink.StartDocument(in declaration);
        sink.Doctype(new XmlDoctypeInfo("r", default, default, default));
        sink.StartElement(root, default);
        sink.NamespaceDeclaration(writer.Names.Intern("p"), writer.Names.Intern("urn:p"));
        sink.Attribute(writer.Names.Intern(string.Empty, "a", string.Empty), "v");
        sink.EndAttributes();
        sink.Comment("k");
        sink.ProcessingInstruction(writer.Names.Intern("t"), "d");
        sink.Text("x", XmlTextKind.Text);
        sink.StartElement(c, default);
        sink.EndAttributes();
        sink.Text("y", XmlTextKind.Text);
        sink.EndElement(c);
        sink.EndElement(root);
        sink.EndDocument();

        await Assert
            .That(output.WrittenSpan.ToString())
            .Contains("<!--k-->")
            .And.Contains("<?t d?>")
            .And.Contains("<c><![CDATA[y]]></c>")
            .And.Contains(">x<");
    }
}
