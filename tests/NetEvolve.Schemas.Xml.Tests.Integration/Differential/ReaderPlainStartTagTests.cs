namespace NetEvolve.Schemas.Xml.Tests.Integration.Differential;

using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Reader.Core;

/// <summary>
/// Characterization of start tags (#991): what a reader of this library reports for start tags of every shape that a
/// direct path of the fast loop could take or must leave to the staged path. Each input is read on the reference path and on
/// the default path, chunked and whole, and the transcripts (events, positions inside the callbacks, error code and position)
/// must be equal. A few results are pinned as text, so that the order of the checks (limits, duplicates, name resolution) is
/// written down and not only compared.
/// </summary>
[NotInParallel]
public class ReaderPlainStartTagTests
{
    private static readonly int[] Chunks = [0, 1, 3, 7, 64];

    // Plain tags, and every shape next to them: names with prefixes, the declarations and xml:id, references and line breaks
    // inside the tag, duplicates and name errors in every combination, and tags that end the input.
    private static readonly string[] Documents =
    [
        "<a/>",
        "<a></a>",
        "<a><b/><c></c><d>x</d></a>",
        "<a x=\"1\"/>",
        "<a x=\"1\" y='2'>t</a>",
        "<a x=\"\" y=''/>",
        "<root><item id=\"1\" kind=\"a\"/><item id=\"2\" kind=\"b\"></item><item id=\"3\"/></root>",
        "<a\nx=\"1\"\n y=\"2\"\n/>",
        "<a x=\"1\"\n></a>",
        "<a\tx=\"1\"\t\ty=\"2\"\t/>",
        "<a x=\"a&amp;b\" y=\"c\"/>",
        "<a x=\"&#65;\"/>",
        "<a x=\"1\" xmlns=\"urn:d\"/>",
        "<a xmlns=\"urn:d\" x=\"1\"><b y=\"2\"/></a>",
        "<p:a xmlns:p=\"urn:p\" p:x=\"1\" y=\"2\"><p:b p:q=\"v\"/></p:a>",
        "<a xmlns:p=\"urn:p\"><p:b p:x=\"1\" x=\"2\"/><b p:x=\"1\"/></a>",
        "<a xmlns:p=\"urn:p\"><b xmlns:p=\"urn:q\" p:x=\"1\"/><b p:x=\"1\"/></a>",
        "<a xmlns:p=\"urn:p\" xmlns:q=\"urn:p\" p:x=\"1\" q:x=\"2\"/>",
        "<a xmlns:p=\"urn:p\" xmlns:q=\"urn:p\" p:x=\"1\" q:y=\"2\"/>",
        "<a xml:lang=\"en\" xml:space=\"preserve\"><b xml:lang=\"de\"/></a>",
        "<a xml:id=\"i1\"><b xml:id=\"i1\"/></a>",
        "<a xml:id=\"i 1\"/>",
        "<a xmlx=\"1\" xml=\"2\" xmln=\"3\" xmlns1=\"4\"/>",
        "<a x=\"1\" x=\"2\"/>",
        "<a x=\"1\" y=\"2\" x=\"3\"/>",
        "<q:a x=\"1\" x=\"2\"/>",
        "<q:a x=\"1\"/>",
        "<a q:x=\"1\"/>",
        "<a q:x=\"1\" q:x=\"2\"/>",
        "<q:a q:x=\"1\" x=\"2\" x=\"3\"/>",
        "<a :x=\"1\"/>",
        "<:a/>",
        "<a:b:c/>",
        "<a b:c:d=\"1\"/>",
        "<xmlns:a/>",
        "<a xmlns:xmlns=\"urn:x\"/>",
        "<a xml:x=\"1\"><xml:b/></a>",
        "<a x=\"1\" y=\"2\" z=\"3\" u=\"4\" v=\"5\" w=\"6\" s=\"7\" t=\"8\" r=\"9\" q=\"10\" p=\"11\" o=\"12\" n=\"13\" m=\"14\" l=\"15\" k=\"16\"/>",
        "<a x=\"1\" y=\"2\" z=\"3\" u=\"4\" v=\"5\" w=\"6\" s=\"7\" t=\"8\" r=\"9\" q=\"10\" p=\"11\" o=\"12\" n=\"13\" m=\"14\" l=\"15\" k=\"16\" x=\"17\"/>",
        "<a x=\"1\"/><b/>",
        "<a/><b/>",
        "<a x=\"1\"",
        "<a x=\"1\" ",
        "<a x=\"1\"/",
        "<a",
        "<a ",
        "<a x",
        "<a><b x=\"1\"",
        "<a><b/>",
        "<a><b></a>",
        "<a><b x=\"1\"></a>",
        "<a><b></b x=\"1\"></a>",
        "<a>\u00E9<b x=\"1\"/></a>",
        "<a x=\"\u00E9\" y=\"2\"/>",
        "<\u00E9 x=\"1\"/>",
        "<a \u00E9=\"1\"/>",
        "<a x=\"1\" y=\"2\"/>\n<b/>",
        "<!DOCTYPE a [<!ATTLIST a d CDATA \"v\">]>\n<a x=\"1\"><b/></a>",
        "<!DOCTYPE a [<!ATTLIST b d CDATA \"v\" i ID #IMPLIED>]>\n<a x=\"1\"><b i=\"z\"/><b/></a>",
        "<!DOCTYPE a [<!ATTLIST a x NMTOKEN #IMPLIED>]>\n<a x=\"  v  \"/>",
        "<!DOCTYPE a [<!ELEMENT a ANY>]>\n<a x=\"1\"><a/></a>",
        "<a>" + string.Concat(Enumerable.Range(0, 300).Select(i => $"<e a=\"{i}\" b='{i}'/><f/>")) + "</a>",
        "<a>" + string.Concat(Enumerable.Range(0, 100).Select(i => $"<n{i} k{i}=\"v\"/>")) + "</a>",
        "<a>"
            + string.Concat(Enumerable.Range(0, 20).Select(i => $"<b{i}>"))
            + string.Concat(Enumerable.Range(0, 20).Select(i => $"</b{19 - i}>"))
            + "</a>",
    ];

    private static IEnumerable<ReaderDifferentialTests.Case> Cases()
    {
        var options = new (string Name, XmlReaderOptions Value)[]
        {
            ("default", XmlReaderOptions.Default),
            ("xml11", XmlReaderOptions.Default.WithXml11Processing(true)),
            ("xmlid", XmlReaderOptions.Default.WithXmlId(true)),
            ("doctype", XmlReaderOptions.Default.WithDtdProcessing(true)),
            ("doctype+xmlid", XmlReaderOptions.Default.WithDtdProcessing(true).WithXmlId(true)),
        };
        foreach (var (name, value) in options)
        {
            foreach (var xml in Documents)
            {
                foreach (var cs in ReaderDifferentialTests.CharInputs($"{name} {Label(xml)}", xml, value, Chunks))
                {
                    yield return cs;
                }
            }
        }

        // Bytes: the same documents decoded from UTF-8 (the loader path of the benchmarks) and chunked as a stream.
        foreach (var xml in Documents)
        {
            foreach (
                var cs in ReaderDifferentialTests.ByteInputs(
                    $"utf8 {Label(xml)}",
                    Encoding.UTF8.GetBytes(xml),
                    XmlReaderOptions.Default,
                    Chunks
                )
            )
            {
                yield return cs;
            }
        }
    }

    private static string Label(string xml) => xml.Length <= 60 ? xml : xml[..60] + "...";

    [Test]
    public async Task StartTagShapes_OnBothPaths_ReadTheSame()
    {
        var divergent = ReaderDifferentialTests.Divergent([.. Cases()]);
        await Assert.That(divergent).IsEmpty();
    }

    // Each limit at the value that a document needs and at one less, with documents whose tags are plain.
    [Test]
    [Arguments("attributes", 1)]
    [Arguments("attributes", 2)]
    [Arguments("attributes", 3)]
    [Arguments("nodes", 1)]
    [Arguments("nodes", 2)]
    [Arguments("nodes", 3)]
    [Arguments("nodes", 4)]
    [Arguments("nodes", 5)]
    [Arguments("nodes", 6)]
    [Arguments("nodes", 7)]
    [Arguments("nodes", 8)]
    [Arguments("nodes", 9)]
    [Arguments("nodes", 10)]
    [Arguments("depth", 1)]
    [Arguments("depth", 2)]
    [Arguments("depth", 3)]
    [Arguments("depth", 4)]
    [Arguments("tag", 3)]
    [Arguments("tag", 4)]
    [Arguments("tag", 12)]
    [Arguments("tag", 13)]
    [Arguments("tag", 14)]
    [Arguments("tag", 25)]
    [Arguments("tag", 26)]
    [Arguments("tag", 27)]
    [Arguments("value", 1)]
    [Arguments("value", 2)]
    [Arguments("name", 1)]
    [Arguments("name", 2)]
    [Arguments("name", 3)]
    [Arguments("document", 20)]
    [Arguments("document", 40)]
    [Arguments("document", 41)]
    public async Task Limits_AtAndAroundTheNeededValue_ReadTheSameOnBothPaths(string kind, int value)
    {
        var cases = new List<ReaderDifferentialTests.Case>();
        var options = ReaderDifferentialTests.Limited(kind, value);
        string[] inputs =
        [
            "<a x=\"1\" y=\"2\"><b z=\"3\"/><c/></a>",
            "<a><b><c><d/></c></b></a>",
            "<a x=\"12\" y=\"\"><b/><b></b></a>",
            "<abc ab=\"v\" cd=\"w\"><b ab=\"v\"/></abc>",
            "<a x=\"1\" x=\"2\"/>",
            "<q:a q:x=\"1\"/>",
        ];
        foreach (var xml in inputs)
        {
            cases.AddRange(ReaderDifferentialTests.CharInputs($"{kind}={value} {xml}", xml, options, Chunks));
        }

        var divergent = ReaderDifferentialTests.Divergent(cases);
        await Assert.That(divergent).IsEmpty();
    }

    // The name table is full: a name that is new at the limit fails on both paths at the same tag and the same attribute.
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    [Arguments(9)]
    public async Task DistinctNameLimit_AtEveryValue_ReadsTheSameOnBothPaths(int names)
    {
        var options = XmlReaderOptions.Default.WithLimits(XmlReaderLimits.Default.WithMaxDistinctNames(names));
        string[] inputs =
        [
            "<a x=\"1\" y=\"2\"><b z=\"3\"/><c/></a>",
            "<a><b/><c/><d/><e/></a>",
            "<p:a xmlns:p=\"urn:p\" p:x=\"1\" y=\"2\"><p:b q=\"v\"/></p:a>",
        ];
        var cases = new List<ReaderDifferentialTests.Case>();
        foreach (var xml in inputs)
        {
            cases.AddRange(ReaderDifferentialTests.CharInputs($"names={names} {xml}", xml, options, Chunks));
        }

        var divergent = ReaderDifferentialTests.Divergent(cases);
        await Assert.That(divergent).IsEmpty();
    }

    // The order of the checks is pinned as text: the transcript ends with the status and the diagnostic code of the run.
    [Test]
    [Arguments("<a x=\"1\" x=\"2\"/>", "XML0006")]
    [Arguments("<q:a x=\"1\" x=\"2\"/>", "XML0006")]
    [Arguments("<q:a x=\"1\"/>", "XML3001")]
    [Arguments("<a q:x=\"1\"/>", "XML3001")]
    [Arguments("<q:a q:x=\"1\"/>", "XML3001")]
    [Arguments("<a xmlns:p=\"urn:p\" xmlns:q=\"urn:p\" p:x=\"1\" q:x=\"2\"/>", "XML3003")]
    [Arguments("<a xmlns:p=\"urn:p\" xmlns:q=\"urn:p\" p:x=\"1\" q:x=\"2\" q:x=\"3\"/>", "XML0006")]
    [Arguments("<a/><b/>", "XML0012")]
    public async Task ErrorPrecedence_OfStartTags_IsPinned(string xml, string code)
    {
        ArgumentNullException.ThrowIfNull(xml);
        foreach (var referencePath in new[] { true, false })
        {
            var transcript = ReaderTranscript
                .Chars(xml, 0, XmlReaderOptions.Default.WithReferencePath(referencePath))
                .ToString();
            await Assert.That(transcript).Contains(code);
        }
    }

    // Position and token start as seen inside the callbacks of a tag that spans lines are pinned as text.
    [Test]
    public async Task Positions_OfATagThatSpansLines_AreSeenInsideTheCallbacks()
    {
        const string xml = "<a\n  x=\"1\"\n  y=\"2\"\n/>";
        var reference = ReaderTranscript.Chars(xml, 0, XmlReaderOptions.Default.WithReferencePath(true)).ToString();
        var fast = ReaderTranscript.Chars(xml, 0, XmlReaderOptions.Default.WithReferencePath(false)).ToString();

        await Assert.That(fast).IsEqualTo(reference);
        await Assert.That(fast).Contains("AT|0:|1:x|0:|1:1@2:3:5");
        await Assert.That(fast).Contains("AT|0:|1:y|0:|1:2@3:3:13");
    }

    // A wide tree built from many plain tags, then read twice: the second load must give the same transcript (no state of the
    // first load leaks into the second through the parser pools or the name cache).
    [Test]
    public async Task Reload_OfAWideDocument_GivesTheSameTranscript()
    {
        var sb = new StringBuilder("<r xmlns=\"urn:d\">");
        for (var i = 0; i < 500; i++)
        {
            _ = sb.Append(CultureInfo.InvariantCulture, $"<e a=\"{i}\" b=\"x\"><f/></e>");
        }

        var xml = sb.Append("</r>").ToString();
        var first = ReaderTranscript.Chars(xml, 0, XmlReaderOptions.Default).ToString();
        var second = ReaderTranscript.Chars(xml, 0, XmlReaderOptions.Default).ToString();
        var reference = ReaderTranscript.Chars(xml, 0, XmlReaderOptions.Default.WithReferencePath(true)).ToString();

        await Assert.That(second).IsEqualTo(first);
        await Assert.That(first).IsEqualTo(reference);
    }

    // The direct path must be taken under the options that the loader uses (no document type declaration, no xml:id): on the
    // benchmark document every start tag but the root, which declares a namespace, goes through it. With a document type
    // declaration handler or xml:id on, the staged path takes every tag.
    [Test]
    [Arguments(false, false, true)]
    [Arguments(true, false, false)]
    [Arguments(false, true, false)]
    public async Task BenchmarkDocument_Loaded_TakesItsPlainStartTagsOnTheDirectPath(
        bool dtd,
        bool xmlId,
        bool expectDirect
    )
    {
        var xml = ReaderDifferentialTests.BuildInvoice(200, "\n");
        var options = XmlReaderOptions.Default.WithDtdProcessing(dtd).WithXmlId(xmlId);
        var before = XmlParser.PlainTagsOnThread;
        var tree = XmlDocumentLoader.Load(Encoding.UTF8.GetBytes(xml).AsSpan(), options);
        var direct = XmlParser.PlainTagsOnThread - before;

        await Assert.That(tree.Document.StringValue).IsNotEmpty();
        if (expectDirect)
        {
            // 200 lines of line, description, quantity, price and the five tags of the header, less the root.
            await Assert.That(direct).IsGreaterThanOrEqualTo(200 * 4 + 4);
        }
        else
        {
            await Assert.That(direct).IsEqualTo(0);
        }
    }
}
