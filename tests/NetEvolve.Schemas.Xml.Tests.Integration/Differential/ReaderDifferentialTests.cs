namespace NetEvolve.Schemas.Xml.Tests.Integration.Differential;

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Differential harness of the reader (#2457): every input is read twice with the same chunking, once held on the reference
/// path (<c>WithReferencePath(true)</c>) and once on the path the reader takes by default, and the two transcripts
/// (<see cref="ReaderTranscript"/>) must be equal. The default path runs the fast loop of the parser next to the token path,
/// so the fast loop is checked against the token path without a stored expectation.
/// </summary>
/// <remarks>
/// The matrix: the three reader benchmark documents (rebuilt here by the rules of the benchmark project, which the tests do
/// not reference) with LF, CRLF, and CR line ends, every truncation and single character or byte replacement of the small
/// document and of a one-line invoice, sampled ones of the invoice, and tiny limits of every kind (the xmlconf files are in
/// <see cref="ReaderDifferentialXmlConfTests"/>); each as
/// characters, UTF-8, and UTF-16, fed in chunks of 1, 2, 3, 7, and 64 and whole; the benchmark documents and the extra
/// constructs also in chunks of 1000 and of seeded random lengths. Not in parallel with other tests: the hostile corpus next
/// to it measures processor time of the process.
/// </remarks>
[NotInParallel]
public class ReaderDifferentialTests
{
    private const string Small =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<note id=\"n1\"><to>Example</to><body>Hello &amp; welcome</body></note>\n";

    internal static readonly int[] ChunkSizes = [1, 2, 3, 7, 64, 0];

    // Fixed and moving chunk edges (a negative size is a seeded random length up to its magnitude, see ReaderTranscript).
    private static readonly int[] MixedChunkSizes = [1, 2, 3, 7, 64, 1000, -7, -64, -1000, 0];

    private static readonly string[] LineEnds = ["\n", "\r\n", "\r"];

    private static readonly string[] LimitKinds =
    [
        "document",
        "tag",
        "value",
        "name",
        "text",
        "depth",
        "attributes",
        "nodes",
        "token",
    ];

    // Markup, white space, a line end of each kind, a character that is not allowed, and bytes that are not UTF-8.
    private static readonly byte[] Replacements =
    [
        (byte)'<',
        (byte)'>',
        (byte)'&',
        (byte)'/',
        (byte)'"',
        (byte)' ',
        (byte)'\n',
        (byte)'\r',
        (byte)']',
        (byte)'x',
        0x00,
        0xC3,
        0xFF,
    ];

    internal static readonly XmlReaderOptions Plain = XmlReaderOptions.Default;

    // XML 1.1 documents (#2734): the declaration version 1.1 is accepted.
    internal static readonly XmlReaderOptions Plain11 = XmlReaderOptions.Default.WithXml11Processing(true);

    internal static readonly XmlReaderOptions WithDoctype = XmlReaderOptions
        .Default.WithDtdProcessing(true)
        .WithXml11Processing(true);

    internal sealed record Case(string Label, Func<XmlReaderOptions, StringBuilder> Run, XmlReaderOptions Options);

    [Test]
    public async Task Transcript_OfASmallDocument_HoldsEventsPositionsAndTheEnd()
    {
        var transcript = ReaderTranscript.Chars("<a b=\"1\">x</a>", 0, Plain).ToString();

        await Assert
            .That(transcript)
            .IsEqualTo(
                "\nSD|0:|0:|0:@1:1:0@1:3:2"
                    + "\nSE|0:|1:a|0:@1:1:0@1:1:0@1:10:9"
                    + "\nAT|0:|1:b|0:|1:1@1:4:3@1:10:9"
                    + "\nEA@1:4:3@1:10:9"
                    + "\nTX|4:Text|1:x@1:10:9@1:11:10"
                    + "\nEE|0:|1:a|0:@1:11:10@1:15:14"
                    + "\nED@1:11:10@1:15:14"
                    + "\nEND|9:Completed@1:15:14"
            );
    }

    [Test]
    public async Task Difference_OfTwoRuns_IsFoundInEventsPositionsAndDiagnostics()
    {
        static string? Compare(string left, string right) =>
            ReaderTranscript.Difference(
                ReaderTranscript.Chars(left, 0, Plain),
                ReaderTranscript.Chars(right, 0, Plain)
            );

        await Assert.That(Compare("<a>x</a>", "<a>x</a>")).IsNull();
        await Assert.That(Compare("<a>x</a>", "<a>y</a>")).IsNotNull();
        await Assert.That(Compare("<a><b/></a>", "<a> <b/></a>")).IsNotNull();
        await Assert.That(Compare("<a>x</b>", "<a>xx</b>")).IsNotNull();
    }

    [Test]
    public async Task BenchmarkDocuments_WithEveryLineEnd_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        foreach (var lineEnd in LineEnds)
        {
            var name =
                lineEnd == "\n" ? "LF"
                : lineEnd == "\r" ? "CR"
                : "CRLF";
            foreach (var options in new[] { Plain, WithDoctype })
            {
                cases.AddRange(
                    Inputs(
                        $"small {name}",
                        Small.Replace("\n", lineEnd, StringComparison.Ordinal),
                        options,
                        MixedChunkSizes
                    )
                );
                cases.AddRange(Inputs($"invoice {name}", BuildInvoice(200, lineEnd), options, MixedChunkSizes));
            }
        }

        cases.AddRange(Inputs("indented", Indented, Plain, MixedChunkSizes));
        cases.AddRange(Inputs("comments", CommentLine, Plain, MixedChunkSizes));
        foreach (var document in Extras)
        {
            cases.AddRange(Inputs("extra " + document, document, Plain, MixedChunkSizes));
            cases.AddRange(Inputs("extra with doctype " + document, document, WithDoctype, MixedChunkSizes));
        }

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    // 2.5 MB per run: only whole, in chunks of 64, and in seeded random chunks up to 1000, and one run at a time because a
    // transcript is about 30 MB.
    [Test]
    public async Task LargeDocument_WithEveryLineEnd_ReadsTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        foreach (var lineEnd in LineEnds)
        {
            cases.AddRange(Inputs("large", BuildInvoice(20_000, lineEnd), Plain, [64, -1000, 0]));
        }

        await Assert.That(Divergent(cases, 1)).IsEmpty();
    }

    [Test]
    public async Task Truncations_AtEveryOffset_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        var line = BuildInvoice(1, "\n");
        var invoice = BuildInvoice(200, "\n");
        for (var length = 0; length < Small.Length; length++)
        {
            cases.AddRange(Inputs($"small cut at {length}", Small.Substring(0, length), Plain));
        }

        for (var length = 0; length < line.Length; length++)
        {
            cases.AddRange(Inputs($"line cut at {length}", line.Substring(0, length), Plain));
        }

        for (var length = 1; length < invoice.Length; length += 127)
        {
            cases.AddRange(Inputs($"invoice cut at {length}", invoice.Substring(0, length), Plain));
        }

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    [Test]
    public async Task Replacements_OfASingleCharacterOrByte_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        cases.AddRange(Mutations("small", Small, 1));
        cases.AddRange(Mutations("line", BuildInvoice(1, "\n"), 1));
        cases.AddRange(Mutations("attributes", AttributeLine, 1));
        cases.AddRange(Mutations("comments", CommentLine, 1));
        cases.AddRange(Mutations("invoice", BuildInvoice(200, "\n"), 1999, [1, 64, 0]));

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    // Every limit at every value from one to one past the length: each character is the one that crosses a limit once.
    [Test]
    public async Task TinyLimits_OfEveryKind_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        var line = BuildInvoice(1, "\n");
        foreach (var kind in LimitKinds)
        {
            for (var value = 1; value <= Small.Length + 1; value++)
            {
                cases.AddRange(Inputs($"small {kind} {value}", Small, Limited(kind, value)));
            }

            for (var value = 1; value <= line.Length + 1; value += value < 64 ? 1 : 5)
            {
                cases.AddRange(Inputs($"line {kind} {value}", line, Limited(kind, value)));
            }

            for (var value = 1; value <= AttributeLine.Length + 1; value++)
            {
                cases.AddRange(Inputs($"attributes {kind} {value}", AttributeLine, Limited(kind, value)));
            }

            for (var value = 1; value <= CommentLine.Length + 1; value++)
            {
                cases.AddRange(Inputs($"comments {kind} {value}", CommentLine, Limited(kind, value)));
            }
        }

        foreach (var lineEnd in LineEnds)
        {
            var invoice = BuildInvoice(200, lineEnd);
            cases.AddRange(Inputs("invoice tag 20", invoice, Limited("tag", 20)));
            cases.AddRange(Inputs("invoice document 37", invoice, Limited("document", 37)));
            cases.AddRange(Inputs("invoice text 9", invoice, Limited("text", 9)));
            cases.AddRange(Inputs("invoice nodes 50", invoice, Limited("nodes", 50)));
        }

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    // XML 1.1 (#2734): the benchmark documents declared version 1.1 with every line end, the variants of the 1.1 benchmarks
    // (NEL and LINE SEPARATOR, references to restricted characters), raw restricted characters, namespace undeclaring, and the
    // constructs of the extras, each read as characters and bytes in every chunking.
    [Test]
    public async Task Xml11Documents_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        foreach (var lineEnd in LineEnds)
        {
            cases.AddRange(
                Inputs(
                    "small 1.1",
                    Xml11(Small.Replace("\n", lineEnd, StringComparison.Ordinal)),
                    Plain11,
                    MixedChunkSizes
                )
            );
            cases.AddRange(Inputs("invoice 1.1", Xml11(BuildInvoice(200, lineEnd)), Plain11, MixedChunkSizes));
        }

        var invoice = BuildInvoice(200, "\n");
        cases.AddRange(
            Inputs(
                "invoice 1.1 line ends",
                Xml11(
                    invoice.Replace("</description>", "\u0085x\u2028y\r\u0085z</description>", StringComparison.Ordinal)
                ),
                Plain11,
                MixedChunkSizes
            )
        );
        cases.AddRange(
            Inputs(
                "invoice 1.1 references",
                Xml11(
                    invoice.Replace(
                        "</description>",
                        "&#x1;&#x7F;&#x9F;&#x85;&#xD;</description>",
                        StringComparison.Ordinal
                    )
                ),
                Plain11,
                MixedChunkSizes
            )
        );
        foreach (var document in Extras11)
        {
            cases.AddRange(Inputs("extra 1.1 " + document, document, Plain11, MixedChunkSizes));
            cases.AddRange(Inputs("extra 1.1 with doctype " + document, document, WithDoctype, MixedChunkSizes));
        }

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    [Test]
    public async Task Xml11Documents_WithTruncationsAndReplacements_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        var line = Xml11(BuildInvoice(1, "\n"));
        for (var length = 0; length < line.Length; length++)
        {
            cases.AddRange(Inputs($"1.1 line cut at {length}", line.Substring(0, length), Plain11));
        }

        cases.AddRange(Mutations("1.1 small", Xml11(Small), 1, null, Plain11));
        cases.AddRange(Mutations("1.1 line", line, 1, null, Plain11));
        cases.AddRange(Mutations("1.1 attributes", Xml11(AttributeLine), 1, null, Plain11));
        cases.AddRange(Mutations("1.1 invoice", Xml11(BuildInvoice(200, "\n")), 1999, [1, 64, 0], Plain11));

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    [Test]
    public async Task Xml11Documents_WithTinyLimits_ReadTheSameOnBothPaths()
    {
        var cases = new List<Case>();
        var line = Xml11(BuildInvoice(1, "\n"));
        foreach (var kind in LimitKinds)
        {
            for (var value = 1; value <= line.Length + 1; value += value < 64 ? 1 : 5)
            {
                cases.AddRange(
                    Inputs($"1.1 line {kind} {value}", line, Limited(kind, value).WithXml11Processing(true))
                );
            }

            for (var value = 1; value <= AttributeLine.Length + 40; value++)
            {
                cases.AddRange(
                    Inputs(
                        $"1.1 attributes {kind} {value}",
                        Xml11(AttributeLine),
                        Limited(kind, value).WithXml11Processing(true)
                    )
                );
            }
        }

        await Assert.That(Divergent(cases)).IsEmpty();
    }

    internal static string Xml11(string xml) =>
        xml.StartsWith("<?xml", StringComparison.Ordinal)
            ? xml.Replace("version=\"1.0\"", "version=\"1.1\"", StringComparison.Ordinal)
            : "<?xml version=\"1.1\"?>" + xml;

    private static readonly string[] Extras11 =
    [
        "<?xml version=\"1.1\"?>\n<a>one\u0085two\u2028three\r\u0085four\r\nfive\rsix\n</a>",
        "<?xml version=\"1.1\"?><a>x\u007Fy</a>",
        "<?xml version=\"1.1\"?><a>x\u0080y\u0085z\u009Fw</a>",
        "<?xml version=\"1.1\"?><a>x\u0001y</a>",
        "<?xml version=\"1.1\"?><a x=\"a\u007Fb\"/>",
        "<?xml version=\"1.1\"?><a x=\"a\u0085b\u2028c\"/>",
        "<?xml version=\"1.1\"?><a\u0085x=\"1\"\u2028y=\"2\"\u0085/>",
        "<?xml version=\"1.1\"?><a x=\"1\"\u0085>t</a\u2028>",
        "<?xml version=\"1.1\"?><a>&#x1;&#x8;&#xB;&#xC;&#xE;&#x1F;&#x7F;&#x84;&#x85;&#x86;&#x9F;&#xD;&#x2028;</a>",
        "<?xml version=\"1.1\"?><a x=\"&#x1;&#x7F;&#x85;&#xD;&#x2028;&#9;&#10;\"/>",
        "<?xml version=\"1.1\"?><a>&#0;&#xFFFE;&#xD800;&#x110000;</a>",
        "<?xml version=\"1.1\"?><a xmlns:p=\"urn:p\"><p:b xmlns:p=\"\"><c/></p:b><p:d/></a>",
        "<?xml version=\"1.1\"?><a xmlns=\"urn:d\"><b xmlns=\"\"><c/></b></a>",
        "<?xml version=\"1.1\"?><a xmlns:p=\"\" p:x=\"1\"/>",
        "<?xml version=\"1.1\"?><a xmlns:p=\"urn:p\" xmlns:p=\"\"/>",
        "<?xml version=\"1.1\"?><p:a xmlns:p=\"urn:p\" p:x=\"1\"><p:b/><c xml:lang=\"en\"/></p:a>",
        "<?xml version=\"1.1\"?><a>x]]>y</a><b/>",
        "<?xml version=\"1.1\"?><!-- c --><a><![CDATA[x\u0085y\u007F]]><?pi d?></a>",
        "<?xml version=\"1.1\"?><a>\U0001F600<\u00E9l\u00E8ve/>\u540D</a>",
        "<?xml version=\"1.1\"?><a>text</a>trailing",
        "<?xml version=\"1.1\"?><a x=\"1\" x=\"2\"/>",
        "<?xml version=\"1.1\"?><a><b>x</c></a>",
        "<?xml version=\"1.1\"?><!DOCTYPE a [<!ENTITY e \"<b>in\u0085</b>&#x1;\"><!ATTLIST a d CDATA \"v\">]><a>&e;<c>after</c></a>",
        "<?xml version=\"1.0\"?><a>x\u0085y\u007Fz</a>",
        "<a>no declaration \u0085</a>",
        "<?xml version=\"1.1\"?><a>",
    ];

    // The first labels whose two runs differ, with the first difference of each.
    internal static List<string> Divergent(List<Case> cases, int parallelism = -1)
    {
        var divergent = new ConcurrentQueue<string>();
        _ = Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, (item, state) =>
        {
            var difference = ReaderTranscript.Difference(
                item.Run(item.Options.WithReferencePath(true)),
                item.Run(item.Options.WithReferencePath(false))
            );
            if (difference is not null)
            {
                divergent.Enqueue($"{item.Label}: {difference}");
                if (divergent.Count >= 5)
                {
                    state.Stop();
                }
            }
        });
        return [.. divergent];
    }

    private static IEnumerable<Case> Inputs(
        string label,
        string xml,
        XmlReaderOptions options,
        int[]? chunkSizes = null
    )
    {
        chunkSizes ??= ChunkSizes;
        return CharInputs(label, xml, options, chunkSizes)
            .Concat(ByteInputs(label + " UTF-8", Encoding.UTF8.GetBytes(xml), options, chunkSizes))
            .Concat(ByteInputs(label + " UTF-16", Utf16(xml), options, chunkSizes));
    }

    internal static IEnumerable<Case> CharInputs(
        string label,
        string xml,
        XmlReaderOptions options,
        int[] chunkSizes
    ) => CharInputs(label, () => xml, options, chunkSizes);

    // The input is built when the case runs, so that a list of many variants of one document stays small.
    internal static IEnumerable<Case> CharInputs(
        string label,
        Func<string> xml,
        XmlReaderOptions options,
        int[] chunkSizes
    ) =>
        chunkSizes.Select(size => new Case(
            $"{label}, chars, {ReaderTranscript.Chunking(size)}",
            o => ReaderTranscript.Chars(xml(), size, o),
            options
        ));

    internal static IEnumerable<Case> ByteInputs(
        string label,
        byte[] bytes,
        XmlReaderOptions options,
        int[] chunkSizes
    ) => ByteInputs(label, () => bytes, options, chunkSizes);

    internal static IEnumerable<Case> ByteInputs(
        string label,
        Func<byte[]> bytes,
        XmlReaderOptions options,
        int[] chunkSizes
    ) =>
        chunkSizes.Select(size => new Case(
            $"{label}, bytes, {ReaderTranscript.Chunking(size)}",
            o => ReaderTranscript.Bytes(bytes(), size, o),
            options
        ));

    // One replacement at every `stride`-th offset: a character of the characters, a byte of the UTF-8 and of the UTF-16 form.
    private static IEnumerable<Case> Mutations(
        string label,
        string xml,
        int stride,
        int[]? chunkSizes = null,
        XmlReaderOptions? options = null
    )
    {
        chunkSizes ??= ChunkSizes;
        options ??= Plain;
        var utf8 = Encoding.UTF8.GetBytes(xml);
        var utf16 = Utf16(xml);
        foreach (var replacement in Replacements)
        {
            for (var i = 0; i < utf16.Length; i += stride)
            {
                var name = $"{label} {i} to 0x{replacement.ToString("X2", CultureInfo.InvariantCulture)}";
                if (i < xml.Length && xml[i] != replacement)
                {
                    var at = i;
                    var mutated = () =>
                        string.Concat(xml.AsSpan(0, at), ((char)replacement).ToString(), xml.AsSpan(at + 1));
                    foreach (var item in CharInputs(name, mutated, options, chunkSizes))
                    {
                        yield return item;
                    }

                    foreach (
                        var item in ByteInputs(
                            name + " UTF-8",
                            () => Replace(utf8, at, replacement),
                            options,
                            chunkSizes
                        )
                    )
                    {
                        yield return item;
                    }
                }

                if (utf16[i] != replacement)
                {
                    var at = i;
                    foreach (
                        var item in ByteInputs(
                            name + " UTF-16",
                            () => Replace(utf16, at, replacement),
                            options,
                            chunkSizes
                        )
                    )
                    {
                        yield return item;
                    }
                }
            }
        }
    }

    private static byte[] Replace(byte[] bytes, int index, byte value)
    {
        var copy = (byte[])bytes.Clone();
        copy[index] = value;
        return copy;
    }

    internal static XmlReaderOptions Limited(string kind, int value)
    {
        var limits = XmlReaderLimits.Default;
        return Plain.WithLimits(
            kind switch
            {
                "document" => limits.WithMaxDocumentCharacters(value),
                "tag" => limits.WithMaxStartTagCharacters(value),
                "value" => limits.WithMaxAttributeValueLength(value),
                "name" => limits.WithMaxNameLength(value),
                "text" => limits.WithMaxTextNodeLength(value),
                "depth" => limits.WithMaxElementDepth(value),
                "attributes" => limits.WithMaxAttributesPerElement(value),
                "token" => limits.WithMaxTokenLength(value),
                _ => limits.WithMaxNodeCount(value),
            }
        );
    }

    // UTF-16LE with a byte order mark, declared as UTF-16 where the document declares UTF-8.
    internal static byte[] Utf16(string xml)
    {
        var text = Encoding.Unicode.GetBytes(
            xml.Replace("encoding=\"UTF-8\"", "encoding=\"UTF-16\"", StringComparison.Ordinal)
        );
        var bytes = new byte[text.Length + 2];
        bytes[0] = 0xFF;
        bytes[1] = 0xFE;
        text.CopyTo(bytes, 2);
        return bytes;
    }

    // The invoice of the reader benchmarks (ReaderBenchmarkInput.BuildInvoice): 200 lines for Invoice, 20,000 for Large.
    internal static string BuildInvoice(int lines, string lineEnd)
    {
        var sb = new StringBuilder(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<invoice xmlns=\"http://example.org/billing\">\n"
        ).Append(
            "<header><number>2026-0001</number><date>2026-11-22</date><customer>Example Corp</customer></header>\n"
        );
        for (var i = 0; i < lines; i++)
        {
            var n = i.ToString(CultureInfo.InvariantCulture);
            _ = sb.Append("<line id=\"l")
                .Append(n)
                .Append("\" kind=\"goods\" currency=\"EUR\"><description>Item ")
                .Append(n)
                .Append(" &amp; accessories</description><quantity>")
                .Append((i % 7) + 1)
                .Append("</quantity><price>9.99</price><!-- line ")
                .Append(n)
                .Append(" --></line>\n");
        }

        return sb.Append("</invoice>\n").Replace("\n", lineEnd).ToString();
    }

    // Tags with attributes of every quote style and a reference, a prefix, and a white space of each kind between them.
    private const string AttributeLine =
        "<r a=\"1\" b='2'><e c=\"x'y\" d='x\"y' f=\"&amp;&#65;\"\n  g=\"a>b\"/><p:e xmlns:p=\"u\" p:h=\"\">t&lt;&#x42;</p:e></r>";

    // Comments (#2457, slice 3): plain, empty, with single dashes, over several lines, between text and tags.
    private const string CommentLine =
        "<r>t<!-- a -->u<!----><!-- x-y -z- --><!--\n two\n  lines\n--><a><!-- in a --></a>\n<!--\ttab--></r>";

    private const string Indented =
        "<root>\n  <a>\n    <b>text</b>\r\n    <c/>\r    <d>more text\n  on two lines</d>\n\t<e> </e>\n  </a>\n</root>\n";

    // Constructs next to the common ones: every line end mixed, a byte order mark, surrogate pairs and a lone surrogate,
    // names that are not ASCII, prefixes, CDATA, references, a processing instruction, XML 1.1 line ends, an internal
    // entity, white space in tags, a bracket run in text, and errors of both layers.
    private static readonly string[] Extras =
    [
        "<a>one\ntwo\r\nthree\rfour\n\n\r\r\n</a>",
        "\uFEFF<a>x</a>\n",
        "<a>\U0001F600 and \U0001F600</a><!-- \U0001F600 -->",
        "<a>x\uD83Dy</a>",
        "<\u00E9l\u00E8ve><\u540D\u524D>x</\u540D\u524D></\u00E9l\u00E8ve>",
        "<p:a xmlns:p=\"urn:p\"><p:b>x</p:b><c xmlns=\"urn:d\">y</c></p:a>",
        "<a><b>x</c></a>",
        "<a><b>x</b ><c >y</c></a >",
        "<a>x]]>y</a>",
        "<a>]]</a><b>]</b>",
        "<a><![CDATA[x<y]]>&#65;&lt;&amp;<?pi data?>z</a>",
        "<?xml version=\"1.1\"?>\n<a>one\u0085two\u2028three\r\u0085four</a>",
        "<!DOCTYPE a [<!ENTITY e \"<b>in</b> text\n\"><!ATTLIST a d CDATA \"v\">]>\n<a>&e;<c>after</c>\n</a>",
        "<a><b></b><b/></a>\n<!-- end -->\n",
        "<a>x</a>trailing",
        "<a>x</a><b>y</b>",
        "<a>\u0001</a>",
        "<a><1b>x</1b></a>",
        "<a><b>x</b>",
        "x<a/>",
        string.Empty,
        // Start tags with attributes (#2457, slice 2): every quote style, the other quote and a bracket inside a value, an empty
        // value, many attributes, a duplicate, white space of every kind around and between attributes, and tags that are not
        // well formed.
        "<a x=\"1\" y='2' z=\"a'b\" w='a\"b' v=\"a>b\" u='>' t=\"\" s=''>text</a>",
        "<r>"
            + string.Join(string.Empty, Enumerable.Range(0, 40).Select(i => $"<e a{i}=\"{i}\" b{i}='v{i}'/>"))
            + "</r>",
        "<a>"
            + string.Concat(Enumerable.Range(0, 40).Select(i => $" n{i}=\"{i}\"").Prepend("<b").Append("/>"))
            + "</a>",
        "<a x=\"1\" x=\"2\"/>",
        "<a x=\"1\" y=\"2\" x='3'>t</a>",
        "<a\n  x=\"1\"\n\ty=\"2\"\n/>\n<b\tx=\"1\" ></b >",
        "<a\r\nx=\"1\"\ry=\"2\">t</a>",
        "<a x=\"1\"y=\"2\"/>",
        "<a x = \"1\" y= \"2\"/>",
        "<a x=\"1\" / >",
        "<a x=\"1\"/ >",
        "<a x=1>t</a>",
        "<a x=\"1>t</a>",
        "<a x='1\">t</a>",
        "<a x=\"a<b\"/>",
        "<a x=\"a\u0001b\"/>",
        "<a x=\"a\tb\nc\r\nd\re\"/>",
        "<a x=\"\u00E9 \U0001F600\" \u00E9=\"1\"/>",
        "<a x",
        "<a x=",
        "<a x=\"1",
        "<a x=\"1\"",
        "<a x=\"1\" ",
        "<p:a xmlns:p=\"urn:p\" p:x=\"1\" xmlns=\"urn:d\" y=\"2\"><p:b p:q=\"v\"/><c xml:lang=\"en\" xml:space=\"preserve\"/></p:a>",
        "<q:a q:x=\"1\"/>",
        "<a xmlns:p=\"urn:p\" xmlns:p=\"urn:q\" p:x=\"1\"/>",
        "<a xmlns:xml=\"urn:x\" xmlns:xmlns=\"urn:y\" xmlns=\"\"/>",
        "<!DOCTYPE a [<!ATTLIST a d CDATA \"v\" id ID #IMPLIED n NMTOKENS #IMPLIED>]>\n<a id=\"i1\" n=\"  x   y \"><a id=\"i1\"/></a>",
        // References in attribute values and in text.
        "<a x=\"a&amp;b&lt;c&gt;d&quot;e&apos;f\" y='&#65;&#x42;&#x1F600;&#128512;'>&amp;&#65;&#x42;&#128512;&apos;</a>",
        "<a x=\"&unknown;\"/>",
        "<a x=\"&#0;\"/>",
        "<a x=\"&#xD800;\"/>",
        "<a x=\"&#x110000;\"/>",
        "<a x=\"&#65\"/>",
        "<a x=\"&amp\"/>",
        "<a x=\"&\"/>",
        "<a>&#;&#x;&#xZ;&#1;&#xFFFE;&lt</a>",
        "<a>&amp;&amp;<b>&lt;</b>&gt;]]&gt;</a>",
        "<a x=\"&#9;&#10;&#13;\"/>",
        // Comments (#2457, slice 3): empty, one dash, dashes that end it wrongly, a CR, a tab, a control character, non-ASCII,
        // a surrogate pair, a lone surrogate, a comment cut short, in the prolog and the epilog, and before the root.
        "<a><!----></a>",
        "<a><!-- a - b -- c --></a>",
        "<a><!-- a --->x</a>",
        "<a><!-- a ---></a>",
        "<a><!-- a -",
        "<a><!-- a --",
        "<a><!-- a ",
        "<a><!--",
        "<a><!-",
        "<a><!-->x</a>",
        "<a><!--->x</a>",
        "<a><!-- one\r\ntwo\rthree\nfour --></a>",
        "<a>x<!--\ttab\u0001ctl--></a>",
        "<a><!-- caf\u00E9 \U0001F600 \uD83D --></a>",
        "<!-- before --><a><!-- in --></a><!-- after -->\n<!-- end -->",
        "<a>x<!-- c1 -->y<!-- c2 -->z<b/><!-- c3 --></a>",
        "<a><!-- ]]> &amp; <b> --></a>",
    ];
}
