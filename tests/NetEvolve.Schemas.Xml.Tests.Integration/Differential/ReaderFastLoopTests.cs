namespace NetEvolve.Schemas.Xml.Tests.Integration.Differential;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// Checks of the fast loop of the parser (#2457) that the differential harness cannot make: that it is used at all, and that
/// its character classes agree with <see cref="XmlCharClass"/>.
/// </summary>
public class ReaderFastLoopTests
{
    /// <summary>
    /// On the benchmark documents, read whole, the fast loop takes at least 95 percent of the constructs in its scope: text
    /// runs, line breaks, predefined and character references, start tags (with plain attributes or without), and end tags (every end tag of these documents is
    /// <c>&lt;/name&gt;</c>). The counter counts coarse tokens: a start tag with attributes is its name, each attribute, and its end.
    /// Without this check the fast loop could silently stop being used while the differential tests stay green.
    /// </summary>
    /// <param name="lines">The invoice lines: 200 for Invoice, 20,000 for Large.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [Test]
    [Arguments(200)]
    [Arguments(20_000)]
    public async Task BenchmarkDocument_ReadWhole_HasAtLeast95PercentOfItsScopeOnTheFastLoop(
        int lines,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await AssertCoverage(ReaderDifferentialTests.BuildInvoice(lines, "\n"), false, lines, cancellationToken);
    }

    /// <summary>
    /// The same threshold for the benchmark documents declared XML 1.1 (#2734): plain, and with references to restricted
    /// characters, which the 1.1 rules allow and the fast loop resolves like the token path.
    /// </summary>
    /// <param name="lines">The invoice lines: 200 for Invoice, 20,000 for Large.</param>
    /// <param name="references">Whether the descriptions end with references to restricted characters.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [Test]
    [Arguments(200, false)]
    [Arguments(20_000, false)]
    [Arguments(200, true)]
    public async Task Xml11BenchmarkDocument_ReadWhole_HasAtLeast95PercentOfItsScopeOnTheFastLoop(
        int lines,
        bool references,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var xml = ReaderDifferentialTests.BuildInvoice(lines, "\n");
        if (references)
        {
            xml = xml.Replace("</description>", "&#x1;&#x7F;&#x9F;</description>", StringComparison.Ordinal);
        }

        await AssertCoverage(ReaderDifferentialTests.Xml11(xml), true, lines, cancellationToken);
    }

    private static async Task AssertCoverage(string xml, bool xml11, int lines, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var limits = XmlReaderLimits.Default;
        using var parser = new XmlParser(limits, allowXml11Declaration: xml11);
        var sink = new ScopeSink(new SpanInterningNameTable(limits.MaxDistinctNames));
        parser.Feed(xml.AsMemory(), true);
        var before = XmlParser.FastConstructsOnThread;
        var status = parser.Pump(ref sink);
        var fast = XmlParser.FastConstructsOnThread - before;
        var tokens = CoarseTokens(xml, limits, xml11);
        await TestContext.Current!.OutputWriter.WriteLineAsync(
            $"{lines} lines, XML 1.1 {xml11}: the fast loop took {fast} of {sink.InScope} coarse tokens in its scope ({fast * 100.0 / sink.InScope:F1} percent), {fast} of {tokens} coarse tokens in all ({fast * 100.0 / tokens:F1} percent).".AsMemory(),
            cancellationToken
        );

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(fast).IsLessThanOrEqualTo(sink.InScope);
        await Assert.That(fast * 100).IsGreaterThanOrEqualTo(sink.InScope * 95);
    }

    /// <summary>Every entry of the class table of the fast loop follows from <see cref="XmlCharClass"/>.</summary>
    [Test]
    public async Task FastClasses_OfEveryAsciiCharacter_FollowTheCharacterClasses()
    {
        await Assert.That(XmlParser.FastClasses.Length).IsEqualTo(0x80);
        await Assert.That(Mismatches()).IsEmpty();

        static List<int> Mismatches()
        {
            var mismatches = new List<int>();
            for (var c = '\0'; c < 0x80; c++)
            {
                var text = XmlCharClass.IsChar(c) && c is not ('<' or '&' or '\n' or '\r' or ']' or '\u007F');
                var value = XmlCharClass.IsChar(c) && c is not ('<' or '&' or '\t' or '\n' or '\r' or '\u007F');
                var expected =
                    (text ? 1 : 0)
                    | (XmlCharClass.IsNameStartChar(c) ? 2 : 0)
                    | (XmlCharClass.IsNameChar(c) ? 4 : 0)
                    | (value ? 8 : 0);
                if (XmlParser.FastClasses[c] != expected)
                {
                    mismatches.Add(c);
                }
            }

            return mismatches;
        }
    }

    // The number of tokens of the token path for the whole document.
    private static int CoarseTokens(string xml, XmlReaderLimits limits, bool xml11)
    {
        var tokenizer = new XmlTokenizer(limits, false, false, xml11, coarseTokens: true);
        var input = xml.AsSpan();
        var count = 0;
        while (tokenizer.Next(input, true, out _, out var consumed) == XmlTokenStatus.Token)
        {
            input = input.Slice(consumed);
            count++;
        }

        return count;
    }

    // Counts the coarse tokens of the constructs in the scope of the fast loop, from the events (they do not depend on the
    // path): a start tag whose attribute values are plain ASCII is its name, each attribute, and its end. That the tags have
    // the lexical shape of the loop (no white space around the equals sign) is not visible in the events; the documents have it.
    private sealed class ScopeSink(XmlNameTable names) : IXmlSink
    {
        private bool _plainStartTag;
        private int _attributes;

        internal long InScope { get; private set; }

        public XmlNameTable Names { get; } = names;

        public void StartDocument(in XmlDeclaration declaration) { }

        public void EndDocument() { }

        public void StartElement(XmlName name, XmlPosition position)
        {
            _plainStartTag = true;
            _attributes = 0;
        }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => _attributes++;

        public void Attribute(XmlName name, ReadOnlySpan<char> value)
        {
            _attributes++;
            _plainStartTag &= value.IndexOfAnyExceptInRange('\u0020', '\u007E') < 0;
        }

        public void EndAttributes() =>
            InScope +=
                !_plainStartTag ? 0
                : _attributes == 0 ? 1
                : _attributes + 2;

        public void EndElement(XmlName name) => InScope++;

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
            InScope += kind is XmlTextKind.Text or XmlTextKind.LineBreak or XmlTextKind.Reference ? 1 : 0;

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) { }
    }
}
