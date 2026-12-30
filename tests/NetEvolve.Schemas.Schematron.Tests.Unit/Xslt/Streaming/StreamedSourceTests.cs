namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The streamed source of <c>xsl:source-document streamable="yes"</c>: the results are those of the tree evaluation
/// (<see cref="SchematronStreamingMode.Off"/>), and only what the stylesheet consumes is read.
/// </summary>
public class StreamedSourceTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string List =
        "<?pi x?><l:list xmlns:l=\"urn:l\" k=\"v\">\n <!-- c -->\n <l:i n=\"1\">1<s>a</s></l:i>\n <other n=\"9\"/>\n"
        + " <l:i n=\"2\"><![CDATA[3]]></l:i>\n <l:i n=\"3\"><t xmlns=\"urn:t\"><?p y?></t></l:i>\n</l:list>";

    // The rendering of every result item: its name, value, n attribute, and the k attribute of its parent (snapshot keeps ancestors).
    private const string Render =
        "string-join(for $r in f:run() return if ($r instance of node()) "
        + "then concat(name($r), ':', $r, ':', $r/@n, ':', $r/../@k, ':', count($r/namespace::*)) else string($r), '|')";

    private static string Source(string body, string href = "list.xml") =>
        "<xsl:function name=\"f:run\" as=\"item()*\">"
        + $"<xsl:source-document href=\"{href}\" streamable=\"yes\">{body}</xsl:source-document></xsl:function>";

    private static SchematronValidatorBuilder Builder(
        string body,
        string test,
        SchematronStreamingMode mode,
        InMemoryResourceResolver resolver,
        string binding = "xslt3",
        string href = "list.xml"
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"l\" uri=\"urn:l\"/>"
                            + Source(body, href)
                            + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">[<value-of select=\"{Render}\"/>]</assert></rule></pattern>",
                        $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:l=\"urn:l\""
                    )
                    .AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithResolver(resolver);

    private static InMemoryResourceResolver Resolver(string content) =>
        new InMemoryResourceResolver().Add("file:///list.xml", Encoding.UTF8.GetBytes(content));

    // The failed assertion carries the rendering of the result, and a failed run carries its problem.
    private static string Run(
        string body,
        SchematronStreamingMode mode,
        string content = List,
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null,
        string binding = "xslt3"
    )
    {
        var builder = Builder(body, "false()", mode, Resolver(content), binding);
        var validator = (configure?.Invoke(builder) ?? builder).BuildNow();
        return string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));
    }

    [Test]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"string(.)\"/></xsl:for-each>")]
    [Arguments(
        "<xsl:for-each select=\"l:list/l:i\"><o n=\"{@n}\"><xsl:value-of select=\"position()\"/></o></xsl:for-each>"
    )]
    [Arguments("<xsl:for-each select=\"l:list/*[@n != '9']\"><xsl:sequence select=\"name()\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list[@k = 'v']/l:i\"><xsl:sequence select=\"number(@n)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list\"><xsl:sequence select=\"count(l:i)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i/s\"><xsl:sequence select=\"string(.)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/missing\"><a/></xsl:for-each>")]
    [Arguments("<xsl:copy-of select=\"l:list/l:i\"/>")]
    [Arguments("<xsl:copy-of select=\"snapshot(l:list/l:i)\"/>")]
    [Arguments("<xsl:copy-of select=\"copy-of(l:list/l:i)\"/>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:copy-of select=\"copy-of()\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"string(snapshot()/..)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"snapshot(l:list/l:i)\"><xsl:sequence select=\"string(../@k)\"/></xsl:for-each>")]
    [Arguments(
        "<xsl:iterate select=\"l:list/l:i\"><xsl:param name=\"t\" select=\"0\"/>"
            + "<xsl:on-completion select=\"$t\"/>"
            + "<xsl:next-iteration><xsl:with-param name=\"t\" select=\"$t + number(@n)\"/></xsl:next-iteration></xsl:iterate>"
    )]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"position()\"/></xsl:for-each>")]
    [Arguments("<xsl:sequence select=\"count(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"count(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"avg(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"avg(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"min(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"min(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"max(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"max(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"exists(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"exists(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"empty(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"empty(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"count(l:list/l:i)\"/>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/*[@n != '9']/@n)\"/>")]
    [Arguments("<xsl:sequence select=\"count(snapshot(l:list/l:i))\"/>")]
    [Arguments("<xsl:sequence select=\"max(l:list/l:i/s/@n)\"/>")]
    [Arguments("<xsl:value-of select=\"count(l:list/l:i)\"/>")]
    [Arguments("<xsl:value-of select=\"sum(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:value-of select=\"avg(l:list/missing)\"/>")]
    public async Task Streamed_HasTheResultOfTheTree(string body)
    {
        var expected = Run(body, SchematronStreamingMode.Off);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(body, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(Run(body, SchematronStreamingMode.Strict)).IsEqualTo(expected);
    }

    // head() is XPath 3.0, which the expressions of xslt4 have.
    [Test]
    [Arguments("<xsl:value-of select=\"head(l:list/l:i)\"/>")]
    [Arguments("<xsl:value-of select=\"head(l:list/l:i/@n)\"/>")]
    [Arguments("<xsl:value-of select=\"head(l:list/missing)\"/>")]
    [Arguments("<xsl:sequence select=\"head(snapshot(l:list/l:i))\"/>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/l:i/@n)\"/>")]
    public async Task Streamed_Xslt4_HasTheResultOfTheTree(string body)
    {
        var expected = Run(body, SchematronStreamingMode.Off, binding: "xslt4");

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(body, SchematronStreamingMode.Fallback, binding: "xslt4")).IsEqualTo(expected);
        await Assert.That(Run(body, SchematronStreamingMode.Strict, binding: "xslt4")).IsEqualTo(expected);
    }

    [Test]
    public async Task Streamed_Head_StopsAtTheFirstItem()
    {
        var content = "<list><i n=\"1\"/>" + new string(' ', 100_000) + "<broken></list>";

        var result = Run(
            "<xsl:value-of select=\"head(list/i/@n)\"/>",
            SchematronStreamingMode.Fallback,
            content,
            binding: "xslt4"
        );

        await Assert.That(result).IsEqualTo("[:1:::0]");
    }

    [Test]
    public async Task Fallback_LoadOptionsUnderXslt4_HaveTheResultOfTheTree()
    {
        // strip-space="all" leaves one child; the streamed reader would keep all three.
        const string body = "<xsl:for-each select=\"list\"><xsl:sequence select=\"count(node())\"/></xsl:for-each>";
        const string content = "<list> <i/> </list>";

        await Assert
            .That(Run(body, SchematronStreamingMode.Fallback, content, binding: "xslt4"))
            .IsEqualTo(Run(body, SchematronStreamingMode.Off, content, binding: "xslt4"));
    }

    // Shapes that stay on the tree.
    [Test]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each><a/>")]
    [Arguments("<xsl:for-each select=\"snapshot(l:list/l:i)\"><xsl:sequence select=\"last()\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i[2]\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\".//s\"><xsl:sequence select=\"name()\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each>text")]
    [Arguments(
        "<xsl:iterate select=\"l:list/l:i\"><xsl:param name=\"t\" select=\"count(l:list)\"/><xsl:sequence select=\"$t\"/></xsl:iterate>"
    )]
    [Arguments("<xsl:sequence select=\"sum(l:list/l:i/@n, 7)\"/>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/l:i/@n) + 1\"/>")]
    [Arguments("<xsl:value-of select=\"count(l:list/l:i)\" separator=\",\"/>")]
    [Arguments("<xsl:value-of><xsl:sequence select=\"count(l:list/l:i)\"/></xsl:value-of>")]
    public async Task Fallback_OtherShapes_HaveTheResultOfTheTree(string body) =>
        await Assert
            .That(Run(body, SchematronStreamingMode.Fallback))
            .IsEqualTo(Run(body, SchematronStreamingMode.Off));

    private const string Break =
        "<xsl:iterate select=\"list/i\"><xsl:sequence select=\"string(@n)\"/><xsl:break/></xsl:iterate>";

    [Test]
    public async Task Streamed_ReadsOnlyWhatTheLoopConsumes()
    {
        // Malformed far behind the first item: only a reader that stops never sees it.
        var content = "<list><i n=\"1\"/>" + new string(' ', 100_000) + "<broken></list>";

        await Assert.That(Run(Break, SchematronStreamingMode.Fallback, content)).IsEqualTo("[1]");
        await Assert.That(Run(Break, SchematronStreamingMode.Off, content)).Contains("list.xml");
    }

    [Test]
    [Arguments("<xsl:sequence select=\"exists(list/i)\"/>", "[true]")]
    [Arguments("<xsl:sequence select=\"empty(list/i)\"/>", "[false]")]
    public async Task Streamed_FoldStopsAtTheFirstItem(string body, string expected)
    {
        var content = "<list><i n=\"1\"/>" + new string(' ', 100_000) + "<broken></list>";

        await Assert.That(Run(body, SchematronStreamingMode.Fallback, content)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("sum")]
    [Arguments("avg")]
    [Arguments("min")]
    public async Task Streamed_FoldOverANonNumber_FailsAsOnTheTree(string fold)
    {
        var body = $"<xsl:sequence select=\"{fold}(list/i/@n)\"/>";
        var content = "<list><i n=\"1\"/><i n=\"x\"/></list>";

        var expected = Run(body, SchematronStreamingMode.Off, content);

        await Assert.That(expected).DoesNotStartWith("[");
        await Assert.That(Run(body, SchematronStreamingMode.Fallback, content)).IsEqualTo(expected);
    }

    private const string Each = "<xsl:for-each select=\"list/i\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each>";

    [Test]
    [Arguments("<list><i n=\"1\"/><i></list>", "is not available")]
    [Arguments("<!DOCTYPE list><list/>", "is not available")]
    [Arguments(
        "<list><i><a><a><a><a><a><a><a><a><a><a><a/></a></a></a></a></a></a></a></a></a></a></a></i></list>",
        "nested deeper than 12"
    )]
    [Arguments("<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>", "more than 4 attributes")]
    public async Task Streamed_DocumentOutsideTheRules_Fails(string content, string message)
    {
        var result = Run(Each, SchematronStreamingMode.Fallback, content, b =>
            b.WithLimits(ValidationLimits.Default.WithMaxDepth(12).WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains(message);
    }

    // The message is that of the streamed reader, so each of these shapes is streamed, not evaluated on a tree.
    [Test]
    [Arguments("<xsl:copy-of select=\"list/i\"/>")]
    [Arguments("<xsl:copy-of select=\"snapshot(list/i)\"/>")]
    [Arguments("<xsl:for-each select=\"copy-of(list/i)\"><a/></xsl:for-each>")]
    [Arguments("<xsl:iterate select=\"list/i\"><a/></xsl:iterate>")]
    [Arguments("<xsl:sequence select=\"count(list/i)\"/>")]
    [Arguments("<xsl:sequence select=\"sum(list/i/@a)\"/>")]
    public async Task Streamed_EveryShape_ReadsTheStream(string body)
    {
        var result = Run(
            body,
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>",
            b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///list.xml' has more than 4 attributes.");
    }

    [Test]
    public async Task Streamed_ResourceOverTheSizeLimit_Fails()
    {
        var result = Run(Each, SchematronStreamingMode.Fallback, "<list>" + new string(' ', 2_000) + "</list>", b =>
            b.WithLimits(ValidationLimits.Default.WithMaxResourceSize(1_000))
        );

        await Assert.That(result).Contains("larger than 1000 bytes");
    }

    [Test]
    public async Task Streamed_MissingDocument_Fails()
    {
        var validator = Builder(Each, "false()", SchematronStreamingMode.Fallback, new InMemoryResourceResolver())
            .BuildNow();

        var messages = string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));

        await Assert.That(messages).Contains("list.xml");
        await Assert.That(messages).DoesNotStartWith("[");
    }

    private const string Xml11 = "<?xml version=\"1.1\" encoding=\"UTF-8\"?><list><i n=\"1\"/><i n=\"2\"/></list>";

    [Test]
    [Arguments(SchematronStreamingMode.Off)]
    [Arguments(SchematronStreamingMode.Fallback)]
    [Arguments(SchematronStreamingMode.Strict)]
    public async Task Xml11Document_IsReadOnce(SchematronStreamingMode mode)
    {
        var result = Run(Each, mode, Xml11, b => b.WithLimits(ValidationLimits.Default.WithMaxExternalResources(1)));

        await Assert.That(result).IsEqualTo("[1|2]");
    }

    [Test]
    public async Task Xml11Document_Utf16_IsRead()
    {
        var content = Encoding
            .Unicode.GetPreamble()
            .Concat(Encoding.Unicode.GetBytes(Xml11.Replace("UTF-8", "UTF-16", StringComparison.Ordinal)));
        var validator = Builder(
                Each,
                "false()",
                SchematronStreamingMode.Fallback,
                new InMemoryResourceResolver().Add("file:///list.xml", content.ToArray())
            )
            .BuildNow();

        var messages = string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));

        await Assert.That(messages).IsEqualTo("[1|2]");
    }

    [Test]
    [Arguments("doc('list.xml')")]
    [Arguments("document('list.xml')")]
    public async Task Xml11Document_IsReadByTheDocumentFunctions(string call)
    {
        var validator = SchemaValidator
            .ForSchematron(
                Wrap(
                        $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"count({call}/list/i) = 2\">no</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}"
                    )
                    .AsSpan(),
                SchemaSystemId
            )
            .WithResolver(Resolver(Xml11))
            .BuildNow();

        await Assert.That(Validate(validator, "<doc/>").Issues).IsEmpty();
    }

    [Test]
    [Arguments(
        "<list><i><a><a><a><a><a><a><a><a><a><a><a/></a></a></a></a></a></a></a></a></a></a></i></list>",
        "exceeds the maximum depth"
    )]
    [Arguments("<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>", "maximum number of attributes")]
    [Arguments("<list><i></list>", "is not available")]
    public async Task Xml11Document_OutsideTheRules_Fails(string content, string message)
    {
        var result = Run(Each, SchematronStreamingMode.Fallback, "<?xml version='1.1'?>" + content, b =>
            b.WithLimits(ValidationLimits.Default.WithMaxDepth(12).WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains(message);
    }

    [Test]
    public async Task Xml11Document_OverTheSizeLimit_Fails()
    {
        var content = "<?xml version=\"1.1\"?><list>" + new string(' ', 2_000) + "</list>";

        var result = Run(Each, SchematronStreamingMode.Fallback, content, b =>
            b.WithLimits(ValidationLimits.Default.WithMaxResourceSize(1_000))
        );

        await Assert.That(result).Contains("larger than 1000 bytes");
    }

    [Test]
    [Arguments(SchematronStreamingMode.Off, null)]
    [Arguments(SchematronStreamingMode.Fallback, null)]
    [Arguments(SchematronStreamingMode.Off, "<list><i></list>")]
    [Arguments(SchematronStreamingMode.Fallback, "<list><i></list>")]
    public async Task LoadFailure_ReportsXtre1160(SchematronStreamingMode mode, string? content)
    {
        var resolver = content is null ? new InMemoryResourceResolver() : Resolver(content);
        var validator = Builder(Each, "false()", mode, resolver).BuildNow();

        var issues = Validate(validator, "<doc/>").Issues;

        await Assert.That(issues.Select(i => i.Constraint)).Contains("XTRE1160");
    }

    // An error of the loop itself, of its body, or of its parameters ends the streamed run with the code of the tree.
    [Test]
    [Arguments("<xsl:for-each select=\"list/i[number(@n) idiv 0 = 1]\"><a/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"list/i\"><xsl:sequence select=\"number(@n) idiv 0\"/></xsl:for-each>")]
    [Arguments("<xsl:iterate select=\"list/i[number(@n) idiv 0 = 1]\"><a/></xsl:iterate>")]
    [Arguments("<xsl:iterate select=\"list/i\"><xsl:sequence select=\"number(@n) idiv 0\"/></xsl:iterate>")]
    [Arguments(
        "<xsl:iterate select=\"list/i\"><xsl:param name=\"t\" select=\"'a'\" as=\"xs:integer\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/><a/></xsl:iterate>"
    )]
    [Arguments("<xsl:copy-of select=\"list/i[number(@n) idiv 0 = 1]\"/>")]
    public async Task Streamed_DynamicError_HasTheCodeOfTheTree(string body)
    {
        string?[] Codes(SchematronStreamingMode mode)
        {
            var validator = Builder(body, "false()", mode, Resolver("<list><i n=\"1\"/></list>")).BuildNow();
            return Validate(validator, "<doc/>").Issues.Select(i => i.Constraint).ToArray();
        }

        var expected = Codes(SchematronStreamingMode.Off);

        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Codes(SchematronStreamingMode.Fallback)).IsEquivalentTo(expected);
    }

    // A reference that cannot be streamed keeps the result of the tree evaluation.
    [Test]
    [Arguments("list.xml#part")]
    [Arguments("{1 idiv 0}")]
    public async Task Fallback_UnstreamableReference_HasTheResultOfTheTree(string href)
    {
        string Result(SchematronStreamingMode mode)
        {
            var validator = Builder(Each, "false()", mode, Resolver("<list><i n=\"1\"/></list>"), href: href)
                .BuildNow();
            return string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));
        }

        await Assert.That(Result(SchematronStreamingMode.Fallback)).IsEqualTo(Result(SchematronStreamingMode.Off));
    }

    [Test]
    public async Task Streamed_OverTheRequestLimit_Fails()
    {
        var validator = Builder(
                Each,
                "count((f:run(), f:run())) = 0",
                SchematronStreamingMode.Fallback,
                Resolver("<list><i n=\"1\"/></list>")
            )
            .WithLimits(ValidationLimits.Default.WithMaxExternalResources(1))
            .BuildNow();

        var messages = string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));

        await Assert.That(messages).Contains("More than 1 external resources are referenced.");
    }

    [Test]
    public async Task Streamed_StripSpace_AppliesToTheBursts()
    {
        const string body = "<xsl:for-each select=\"list/i\"><xsl:sequence select=\"count(node())\"/></xsl:for-each>";

        string Result(SchematronStreamingMode mode)
        {
            var builder = SchemaValidator
                .ForSchematron(
                    Wrap(
                            "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:strip-space elements=\"*\"/>"
                                + Source(body)
                                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"false()\">[<value-of select=\"{Render}\"/>]</assert></rule></pattern>",
                            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                        )
                        .AsSpan(),
                    SchemaSystemId,
                    new SchematronCompileOptions { Streaming = mode }
                )
                .WithResolver(Resolver("<list><i> <a/> </i></list>"));
            return string.Join("\n", Validate(builder.BuildNow(), "<doc/>").Issues.Select(i => i.Message));
        }

        await Assert.That(Result(SchematronStreamingMode.Fallback)).IsEqualTo(Result(SchematronStreamingMode.Off));
    }

    // A stream of unknown length reaches the size limit only while it is read.
    [Test]
    [Arguments("<list>", "<i/></list>")]
    [Arguments("<list/><!--", "-->")]
    [Arguments("<?xml version=\"1.1\"?><list>", "</list>")]
    public async Task Streamed_UnseekableResourceOverTheSizeLimit_Fails(string head, string tail)
    {
        var content = Encoding.UTF8.GetBytes(head + new string(' ', 20_000) + tail);
        var validator = SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/>"
                            + Source(Each)
                            + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"empty(f:run())\">no</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                    )
                    .AsSpan(),
                SchemaSystemId
            )
            .WithResolver(new UnseekableResolver(content))
            .WithLimits(ValidationLimits.Default.WithMaxResourceSize(10_000))
            .BuildNow();

        var messages = string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));

        await Assert.That(messages).Contains("larger than 10000 bytes");
    }

    internal sealed class UnseekableResolver(byte[] content) : IResourceResolver
    {
#pragma warning disable CA2000 // The result owns the stream.
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken) =>
            ResourceResult.Found(new Unseekable(content), request.ResolvedUri);
#pragma warning restore CA2000

        public ValueTask<ResourceResult> ResolveAsync(
            ResourceRequest request,
            CancellationToken cancellationToken = default
        ) => new(Resolve(in request, cancellationToken));
    }

    internal sealed class Unseekable(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
