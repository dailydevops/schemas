namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

public class StringOverloadTests
{
    [Test]
    public async Task StringOverloads_ProduceTheSameOutputAsTheHandleApi()
    {
        var viaHandles = Chars(
            (w, t) =>
            {
                w.StartElement(N(t, "a", "p", "urn:x"), default);
                w.NamespaceDeclaration(t.Intern("q"), t.Intern("urn:q"));
                w.Attribute(N(t, "b"), "1");
                w.Attribute(N(t, "c", "q", "urn:q"), "2");
                w.EndAttributes();
                w.StartElement(N(t, "child"), default);
                w.EndAttributes();
                w.Text("t<", XmlTextKind.Text);
                w.EndElement(N(t, "child"));
                w.ProcessingInstruction(t.Intern("pi"), "d");
                w.EndElement(N(t, "a", "p", "urn:x"));
            }
        );

        var viaStrings = Chars(
            (w, _) =>
            {
                w.StartElement("a", "urn:x", "p");
                w.NamespaceDeclaration("q", "urn:q");
                w.Attribute("b", "1");
                w.Attribute("c", "urn:q", "q", "2");
                w.EndAttributes();
                w.StartElement("child");
                w.EndAttributes();
                w.Text("t<");
                w.EndElement();
                w.ProcessingInstruction("pi", "d");
                w.EndElement();
            }
        );

        await Assert.That(viaStrings).IsEqualTo(viaHandles);
    }

    [Test]
    public async Task StartElement_DefaultPrefix_UsesTheDefaultNamespace()
    {
        var xml = Chars(
            (w, _) =>
            {
                w.StartElement("a", "urn:x");
                w.EndAttributes();
                w.EndElement();
            }
        );

        await Assert.That(xml).IsEqualTo("<a xmlns=\"urn:x\"/>");
    }

    [Test]
    public async Task EndElement_ClosesTheInnermostOpenElement()
    {
        var xml = Chars(
            (w, _) =>
            {
                w.StartElement("a");
                w.EndAttributes();
                w.StartElement("b");
                w.EndAttributes();
                w.EndElement();
                w.Text("x");
                w.EndElement();
            }
        );

        await Assert.That(xml).IsEqualTo("<a><b/>x</a>");
    }

    [Test]
    public async Task EndElement_WithoutOpenElement_ThrowsXmlWriteException()
    {
        using var writer = new XmlWriter(new ArrayBufferWriter<char>(), NewTable());

        await Assert.That(() => writer.EndElement()).Throws<XmlWriteException>();
    }

    [Test]
    public async Task EndElement_InsideStartTag_ThrowsInvalidOperationException()
    {
        using var writer = new XmlWriter(new ArrayBufferWriter<char>(), NewTable());
        writer.StartElement("a");

        await Assert.That(() => writer.EndElement()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task NullArguments_ThrowArgumentNullException()
    {
        using var writer = new XmlWriter(new ArrayBufferWriter<char>(), NewTable());

        await Assert.That(() => writer.StartElement(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.StartElement("a", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.StartElement("a", "u", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.NamespaceDeclaration(null!, "u")).Throws<ArgumentNullException>();
        await Assert.That(() => writer.NamespaceDeclaration("p", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Attribute(null!, "v")).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Attribute("a", (string)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Attribute("a", null!, "p", "v")).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Attribute("a", "u", null!, "v")).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Attribute("a", "u", "p", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.ProcessingInstruction(null!, "d")).Throws<ArgumentNullException>();
        await Assert.That(() => writer.ProcessingInstruction("t", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => writer.Text((string)null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task FrozenTable_WithUnknownName_ThrowsInvalidOperationException()
    {
        var table = NewTable();
        table.Freeze();
        using var writer = new XmlWriter(new ArrayBufferWriter<char>(), table);

        await Assert.That(() => writer.StartElement("unknown")).Throws<InvalidOperationException>();
    }
}
