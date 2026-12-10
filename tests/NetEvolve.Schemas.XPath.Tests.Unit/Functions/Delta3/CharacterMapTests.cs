namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Functions.Delta3;

/// <summary>The character map of the <c>use-character-maps</c> parameter and the sink that masks its characters (Serialization 3.1, 11).</summary>
public class CharacterMapTests
{
    private const string Pair = "\U0001F600";

    [Test]
    public async Task MaskAndRestore_SurrogatePair_RoundTripsAsOneCharacter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        map.Add(Pair, "[smile]");
        map.Add("a", "A");

        var masked = map.Mask("x" + Pair + "a" + "\uD83D" + "y");

        await Assert.That(masked).Length().IsEqualTo(5);
        await Assert.That(map.Restore(masked)).IsEqualTo("x[smile]A\uD83Dy");
    }

    [Test]
    public async Task Add_SameCharacterTwice_KeepsTheLastReplacement(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        map.Add("a", "1");
        map.Add("a", "2");

        await Assert.That(map.Restore(map.Mask("aa"))).IsEqualTo("22");
    }

    [Test]
    public async Task Mask_MoreEntriesThanPlaceholders_LeavesTheOverflowUnmapped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        for (var i = 0; i < 6401; i++)
        {
            map.Add(((char)(0x4E00 + i)).ToString(), "r");
        }

        var overflow = ((char)(0x4E00 + 6400)).ToString();

        await Assert.That(map.Mask(overflow)).IsEqualTo(overflow);
    }

    [Test]
    public async Task Restore_UnmappedPrivateUseCharacter_IsKept(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        map.Add("a", "A");

        await Assert.That(map.Restore("\uE005b")).IsEqualTo("\uE005b");
    }

    [Test]
    public async Task Apply_SurrogatePairAndLoneSurrogate_ReplacesOnlyTheMappedCharacter(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        map.Add(Pair, "[smile]");

        var applied = map.Apply("<" + Pair + "\uD83D", text => text.Replace("<", "&lt;", StringComparison.Ordinal));

        await Assert.That(applied).IsEqualTo("&lt;[smile]\uD83D");
    }

    [Test]
    public async Task Sink_MasksTextAndAttributesAndForwardsEverythingElse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var map = new CharacterMap();
        map.Add("a", "A");
        var inner = new RecordingSink();
        var sink = new CharacterMapSink(inner, map);

        await Assert.That(sink.Names).IsNull();
        sink.StartDocument(default);
        sink.StartElement(default, default);
        sink.NamespaceDeclaration(default, default);
        sink.Attribute(default, "a1".AsSpan());
        sink.EndAttributes();
        sink.Text("a2".AsSpan(), XmlTextKind.Text);
        sink.Text("a3".AsSpan(), XmlTextKind.CData);
        sink.Comment("a4".AsSpan());
        sink.ProcessingInstruction(default, "a5".AsSpan());
        sink.Doctype(default);
        sink.EndElement(default);
        sink.EndDocument();

        await Assert
            .That(inner.Events)
            .IsEquivalentTo([
                "StartDocument",
                "StartElement",
                "NamespaceDeclaration",
                "Attribute:\uE0001",
                "EndAttributes",
                "Text:\uE0002",
                "CData:a3",
                "Comment:a4",
                "PI:a5",
                "Doctype",
                "EndElement",
                "EndDocument",
            ]);
    }

    private sealed class RecordingSink : IXmlSink
    {
        public List<string> Events { get; } = [];

        public XmlNameTable Names => null!;

        public void StartDocument(in XmlDeclaration declaration) => Events.Add("StartDocument");

        public void EndDocument() => Events.Add("EndDocument");

        public void StartElement(XmlName name, XmlPosition position) => Events.Add("StartElement");

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => Events.Add("NamespaceDeclaration");

        public void Attribute(XmlName name, ReadOnlySpan<char> value) => Events.Add("Attribute:" + value.ToString());

        public void EndAttributes() => Events.Add("EndAttributes");

        public void EndElement(XmlName name) => Events.Add("EndElement");

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
            Events.Add((kind == XmlTextKind.CData ? "CData:" : "Text:") + text.ToString());

        public void Comment(ReadOnlySpan<char> text) => Events.Add("Comment:" + text.ToString());

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
            Events.Add("PI:" + data.ToString());

        public void Doctype(in XmlDoctypeInfo doctype) => Events.Add("Doctype");
    }
}
