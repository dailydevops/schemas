namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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
        + " <l:i n=\"2\"><![CDATA[3]]></l:i>\n <l:i n=\"3\"/>\n</l:list>";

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
        string binding = "xslt3"
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"l\" uri=\"urn:l\"/>"
                            + Source(body)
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
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null
    )
    {
        var builder = Builder(body, "false()", mode, Resolver(content));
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
    [Arguments("<xsl:for-each select=\"snapshot(l:list/l:i)\"><xsl:sequence select=\"string(../@k)\"/></xsl:for-each>")]
    [Arguments(
        "<xsl:iterate select=\"l:list/l:i\"><xsl:param name=\"t\" select=\"0\"/>"
            + "<xsl:on-completion select=\"$t\"/>"
            + "<xsl:next-iteration><xsl:with-param name=\"t\" select=\"$t + number(@n)\"/></xsl:next-iteration></xsl:iterate>"
    )]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"position()\"/></xsl:for-each>")]
    public async Task Streamed_HasTheResultOfTheTree(string body)
    {
        var expected = Run(body, SchematronStreamingMode.Off);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(body, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(Run(body, SchematronStreamingMode.Strict)).IsEqualTo(expected);
    }

    [Test]
    public async Task Fallback_LoadOptionsUnderXslt4_HaveTheResultOfTheTree()
    {
        const string body = "<xsl:for-each select=\"list\"><xsl:sequence select=\"count(node())\"/></xsl:for-each>";

        string Result(SchematronStreamingMode mode)
        {
            var builder = Builder(body, "false()", mode, Resolver("<list> <i/> </list>"), "xslt4");
            return string.Join("\n", Validate(builder.BuildNow(), "<doc/>").Issues.Select(i => i.Message));
        }

        // strip-space="all" leaves one child; the streamed reader would keep all three.
        await Assert.That(Result(SchematronStreamingMode.Fallback)).IsEqualTo(Result(SchematronStreamingMode.Off));
    }

    // Shapes that stay on the tree.
    [Test]
    [Arguments("<xsl:for-each select=\"l:list/l:i\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each><a/>")]
    [Arguments("<xsl:for-each select=\"snapshot(l:list/l:i)\"><xsl:sequence select=\"last()\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"l:list/l:i[2]\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\".//s\"><xsl:sequence select=\"name()\"/></xsl:for-each>")]
    [Arguments("<xsl:sequence select=\"sum(l:list/l:i/@n)\"/>")]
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
}
