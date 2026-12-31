namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.Xml.Writer;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The serialization of the control characters that XPath 4.0 permits in strings (#3470): the xml and xhtml methods with version 1.0
/// reject them (SERE0006), version 1.1 and the html method write them as character references, and U+007F to U+009F are written as
/// character references as well.
/// </summary>
public class SerializeControlCharacterTests
{
    [Test]
    [Arguments("serialize(codepoints-to-string(1), { 'version': '1.0' })")]
    [Arguments("serialize(codepoints-to-string(1))")]
    [Arguments("serialize(codepoints-to-string(1 to 31), { 'version': '1.0' })")]
    [Arguments("serialize(codepoints-to-string(1), { 'method': 'xhtml' })")]
    [Arguments("serialize(codepoints-to-string(11), { 'method': 'xml', 'version': '1.0' })")]
    public async Task Xml10_ControlCharacter_IsSERE0006(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("SERE0006");
    }

    [Test]
    [Arguments("serialize(codepoints-to-string(1), { 'version': '1.1' })", "&#x1;")]
    [Arguments("serialize(codepoints-to-string((97, 31, 98)), { 'version': '1.1' })", "a&#x1F;b")]
    [Arguments("serialize(codepoints-to-string((9, 10, 1)), { 'version': '1.1' })", "\t\n&#x1;")]
    [Arguments("serialize(codepoints-to-string(1), { 'method': 'html', 'html-version': 5.0 })", "&#x1;")]
    [Arguments("serialize(codepoints-to-string(127), { 'version': '1.0' })", "&#x7F;")]
    [Arguments("serialize(codepoints-to-string(133), { 'version': '1.1' })", "&#x85;")]
    [Arguments("serialize(codepoints-to-string(127), { 'method': 'html', 'html-version': 5.0 })", "&#x7F;")]
    public async Task ControlCharacter_IsWrittenAsACharacterReference(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("serialize(codepoints-to-string((38, 35, 120, 49, 59)), { 'version': '1.1' })", "&amp;#x1;")]
    [Arguments("serialize(codepoints-to-string((1, 38, 35, 120, 49, 59)), { 'version': '1.1' })", "&#x1;&amp;#x1;")]
    public async Task ControlCharacter_DoesNotConfuseLiteralText(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("serialize(codepoints-to-string(1), { 'method': 'text' })", "\u0001")]
    [Arguments("serialize(codepoints-to-string(1), { 'method': 'json' })", "\"\\u0001\"")]
    public async Task OtherMethods_KeepTheirOwnRules(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task BeforeXPath40_U007F_IsWrittenAsIs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert
                .That(MapFixture.Run("serialize(codepoints-to-string(127))", version))
                .IsEqualTo("string:\u007F");
        }
    }

    [Test]
    public async Task Sink_AttributeAndText_FollowTheMode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var output = new ArrayBufferWriter<char>();
        using var writer = new XmlWriter(output, new SpanInterningNameTable(16));
        var sink = new ControlCharacterSink(writer, reject: false);
        var wrapper = sink.Names.Intern(string.Empty, "w", string.Empty);

        sink.StartDocument(new XmlDeclaration(string.Empty, string.Empty, null));
        sink.StartElement(wrapper, default);
        sink.Attribute(sink.Names.Intern(string.Empty, "b", string.Empty), "x\u0001y".AsSpan());
        sink.EndAttributes();
        sink.Text("t\u007Fu".AsSpan(), XmlTextKind.Text);
        sink.EndElement(wrapper);
        sink.EndDocument();

        await Assert.That(sink.Restore(output.WrittenSpan.ToString())).IsEqualTo("<w b=\"x&#x1;y\">t&#x7F;u</w>");
    }

    [Test]
    public async Task Sink_CommentProcessingInstructionAndCData_CannotCarryAReference(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var writer = new XmlWriter(new ArrayBufferWriter<char>(), new SpanInterningNameTable(16));
        var sink = new ControlCharacterSink(writer, reject: false);
        var target = sink.Names.Intern("pi");

        await Assert.That(() => sink.Comment("a\u0001b".AsSpan())).Throws<XPathException>();
        await Assert.That(() => sink.ProcessingInstruction(target, "a\u0001b".AsSpan())).Throws<XPathException>();
        await Assert.That(() => sink.Text("a\u0001b".AsSpan(), XmlTextKind.CData)).Throws<XPathException>();
    }

    // The result of the call as text: the fixture describes a string as "string:" and its value.
    private static string Text(string expression) =>
        MapFixture.Run(expression, XPathVersion.V40).Replace("string:", string.Empty, System.StringComparison.Ordinal);
}
