namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:for-each-group</c>, <c>xsl:fork</c>, and <c>xsl:merge-source</c> over streamed documents (#2509): the results are those of
/// the tree evaluation (<see cref="SchematronStreamingMode.Off"/>), and the documents are read while the instruction runs.
/// </summary>
public class StreamedGroupingTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    // Keys a a b b a c; the text of an item is its number.
    private const string List =
        "<?pi x?><list k=\"v\">\n <!-- c -->\n <i n=\"1\" g=\"a\">1</i>\n <i n=\"2\" g=\"a\">2<s>x</s></i>\n"
        + " <other n=\"9\"/>\n <i n=\"3\" g=\"b\">3</i>\n <i n=\"4\" g=\"b\"/>\n <i n=\"5\" g=\"a\">5</i>\n"
        + " <i n=\"6\" g=\"c\">6</i>\n</list>";

    private const string Render =
        "string-join(for $r in f:run() return if ($r instance of node()) "
        + "then concat(name($r), ':', $r/@k, ':', $r/@n, ':', string($r)) else string($r), '|')";

    private static string Source(string body) =>
        "<xsl:function name=\"f:run\" as=\"item()*\">"
        + $"<xsl:source-document href=\"list.xml\" streamable=\"yes\">{body}</xsl:source-document></xsl:function>";

    private static SchematronValidatorBuilder Builder(
        string declarations,
        SchematronStreamingMode mode,
        InMemoryResourceResolver resolver,
        string render = Render
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/>"
                            + declarations
                            + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"false()\">[<value-of select=\"{render}\"/>]</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                    )
                    .AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithResolver(resolver);

    private static InMemoryResourceResolver Resolver(string content, string second = "<list/>") =>
        new InMemoryResourceResolver()
            .Add("file:///list.xml", Encoding.UTF8.GetBytes(content))
            .Add("file:///a.xml", Encoding.UTF8.GetBytes(content))
            .Add("file:///b.xml", Encoding.UTF8.GetBytes(second));

    private static string Run(
        string declarations,
        SchematronStreamingMode mode,
        string content = List,
        string second = "<list/>",
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null,
        string render = Render
    )
    {
        var builder = Builder(declarations, mode, Resolver(content, second), render);
        var validator = (configure?.Invoke(builder) ?? builder).BuildNow();
        return string.Join("\n", Validate(validator, "<doc/>").Issues.Select(i => i.Message));
    }

    private static async Task AssertSameAsTree(
        string declarations,
        string content = List,
        string second = "<list/>",
        bool strict = true
    )
    {
        var expected = Run(declarations, SchematronStreamingMode.Off, content, second);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, content, second)).IsEqualTo(expected);
        if (strict)
        {
            await Assert.That(Run(declarations, SchematronStreamingMode.Strict, content, second)).IsEqualTo(expected);
        }
    }

    private static string Constraints(string declarations, SchematronStreamingMode mode)
    {
        var validator = Builder(declarations, mode, Resolver(A, B)).BuildNow();

        return string.Join(" ", Validate(validator, "<doc/>").Issues.Select(i => i.Constraint));
    }

    private static string StrictCodes(string declarations) =>
        string.Join(
            " ",
            Capture(() => _ = Builder(declarations, SchematronStreamingMode.Strict, Resolver(List)).BuildNow())
                .Issues.Select(i => i.Constraint)
        );

    private static string Group(string attributes, string body = "") =>
        $"<xsl:for-each-group select=\"list/i\" {attributes}>"
        + (
            body.Length > 0
                ? body
                : "<g "
                    + (
                        attributes.Contains("group-adjacent", StringComparison.Ordinal)
                            ? "k=\"{string(current-grouping-key())}\" "
                            : string.Empty
                    )
                    + "n=\"{count(current-group())}\" p=\"{position()}\"><xsl:value-of select=\"current-group()/@n\" separator=\",\"/></g>"
        )
        + "</xsl:for-each-group>";

    // The streamed shapes of xsl:for-each-group.

    [Test]
    [Arguments("group-adjacent=\"@g\"")]
    [Arguments("group-adjacent=\"string(@g)\"")]
    [Arguments("group-adjacent=\"number(@n) > 2\"")]
    [Arguments("group-adjacent=\"@g\" composite=\"yes\"")]
    [Arguments("group-starting-with=\"i[@g = 'b']\"")]
    [Arguments("group-starting-with=\"i[@n = '3']\"")]
    [Arguments("group-starting-with=\"i\"")]
    [Arguments("group-starting-with=\"s\"")]
    [Arguments("group-ending-with=\"i[@g = 'b']\"")]
    [Arguments("group-ending-with=\"i[@n = '2']\"")]
    [Arguments("group-ending-with=\"missing\"")]
    public async Task ForEachGroup_HasTheResultOfTheTree(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        await AssertSameAsTree(Source(Group(attributes)));
    }

    [Test]
    public async Task ForEachGroup_BodyReadsTheGroup() =>
        await AssertSameAsTree(
            Source(
                Group(
                    "group-adjacent=\"@g\"",
                    "<xsl:sequence select=\"concat(@n, '/', sum(current-group()/@n), '/', string-join(current-group()/string(), '+'), '/', count(current-group()/s))\"/>"
                )
            )
        );

    [Test]
    public async Task ForEachGroup_BodyHasTheFocusOfTheInitialItem() =>
        await AssertSameAsTree(
            Source(
                Group(
                    "group-adjacent=\"@g\"",
                    "<xsl:copy-of select=\".\"/><xsl:sequence select=\"position()\"/><xsl:sequence select=\"name(current-group()[1])\"/>"
                )
            )
        );

    [Test]
    public async Task ForEachGroup_ElementWithoutMatchingItems_HasNoGroup() =>
        await AssertSameAsTree(
            Source(Group("group-adjacent=\"@g\"").Replace("list/i", "list/missing", StringComparison.Ordinal))
        );

    [Test]
    public async Task ForEachGroup_GroupOverManyBursts_HasTheResultOfTheTree()
    {
        var content =
            "<list>"
            + string.Concat(Enumerable.Range(1, 300).Select(n => $"<i n=\"{n}\" g=\"{(n < 250 ? "a" : "b")}\"/>"))
            + "</list>";

        await AssertSameAsTree(Source(Group("group-adjacent=\"@g\"")), content);
        await AssertSameAsTree(Source(Group("group-starting-with=\"i[@n mod 100 = 0]\"")), content);
    }

    [Test]
    public async Task ForEachGroup_KeyOfSeveralValues_FailsAsOnTheTree()
    {
        var declarations = Source(Group("group-adjacent=\"@g[. != 'b']\""));
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(expected).Contains("XTTE1100");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    [Test]
    public async Task ForEachGroup_FailingBody_FailsAsOnTheTree()
    {
        var declarations = Source(Group("group-adjacent=\"@g\"", "<xsl:sequence select=\"1 idiv 0\"/>"));
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(expected).DoesNotStartWith("[");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    // The first group is finished by the second key, so its body runs before the rest of the document is read; the failure of the
    // document is reported at the end, as on a tree.
    [Test]
    public async Task ForEachGroup_MalformedTail_FailsAsOnTheTree()
    {
        const string content = "<list><i n=\"1\" g=\"a\"/><i n=\"2\" g=\"b\"/><i></list>";
        var declarations = Source(Group("group-adjacent=\"@g\""));

        var result = Run(declarations, SchematronStreamingMode.Fallback, content);

        await Assert.That(result).Contains("is not available");
        await Assert.That(result).DoesNotStartWith("[");
    }

    [Test]
    [Arguments("group-adjacent=\"@g\"")]
    [Arguments("group-starting-with=\"i[@g = 'b']\"")]
    [Arguments("group-ending-with=\"i[@g = 'b']\"")]
    public async Task ForEachGroup_ReadsTheStream(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var result = Run(
            Source(Group(attributes)),
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>",
            configure: b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///list.xml' has more than 4 attributes.");
    }

    // Shapes that stay on a tree: the result is the one of the tree, and strict streaming reports them.
    [Test]
    [Arguments("group-by=\"@g\"", "<g/>")]
    [Arguments("group-adjacent=\"@g\"", "<xsl:sort select=\"@g\"/><g/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{last()}\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{count(current-group()/..)}\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{count(current-group()/ancestor::*)}\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{current-group()[1]/following-sibling::*[1]/@n}\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{count(current-group()/preceding-sibling::*)}\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<g n=\"{count(current-group() | .)}\"/>")]
    [Arguments("group-adjacent=\"@g\" composite=\"{'yes'}\"", "<g/>")]
    [Arguments("group-adjacent=\"../@k\"", "<g/>")]
    public async Task ForEachGroup_OtherShapes_KeepTheTree(string attributes, string body)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(body);

        var declarations = Source(Group(attributes, body));
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    public async Task ForEachGroup_BodyThatReadsAnAccumulator_KeepsTheTree()
    {
        var declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\" streamable=\"yes\"><xsl:accumulator-rule match=\"i\" select=\"$value + 1\"/></xsl:accumulator>"
            + "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:source-document href=\"list.xml\" streamable=\"yes\" use-accumulators=\"c\">"
            + Group("group-adjacent=\"@g\"", "<xsl:sequence select=\"accumulator-after('c')\"/>")
            + "</xsl:source-document></xsl:function>";

        await AssertSameAsTree(declarations, strict: false);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    // xsl:fork.

    private static string Fork(params string[] branches) =>
        Source("<xsl:fork>" + string.Concat(branches) + "</xsl:fork>");

    private static string Seq(string select) => $"<xsl:sequence select=\"{select}\"/>";

    [Test]
    [Arguments("count(list/i)", "sum(list/i/@n)")]
    [Arguments("sum(list/i/@n)", "count(list/i)")]
    [Arguments("count(list/i)", "count(list/i)", "count(list/other)")]
    [Arguments("max(list/i/@n)", "min(list/i/@n)", "avg(list/i/@n)")]
    [Arguments("count(list/other)", "exists(list/i)", "empty(list/i)")]
    [Arguments("exists(list/i)", "count(list/i)")]
    [Arguments("count(list/i)", "count(list/i/s)")]
    [Arguments("count(list/other)", "count(list/missing/x)")]
    public async Task Fork_Folds_HaveTheResultOfTheTree(params string[] folds) =>
        await AssertSameAsTree(Fork([.. folds.Select(Seq)]));

    [Test]
    public async Task Fork_BranchThatIsNotAFold_KeepsTheTree()
    {
        var declarations = Source(
            "<xsl:fork><xsl:sequence select=\"count(list/i)\"/><xsl:sequence select=\"reverse(list/i)\"/></xsl:fork>"
        );

        await Assert
            .That(Run(declarations, SchematronStreamingMode.Fallback))
            .IsEqualTo(Run(declarations, SchematronStreamingMode.Off));
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    public async Task Fork_Groups_HaveTheResultOfTheTree() =>
        await AssertSameAsTree(
            Fork(
                Group("group-adjacent=\"@g\""),
                "<xsl:for-each-group select=\"list/i\" group-starting-with=\"i[@g = 'b']\"><s n=\"{count(current-group())}\"/></xsl:for-each-group>"
            )
        );

    [Test]
    public async Task Fork_GroupsOfDifferentDepth_HaveTheResultOfTheTree() =>
        await AssertSameAsTree(
            Fork(
                "<xsl:for-each-group select=\"list/i\" group-adjacent=\"@g\"><a n=\"{count(current-group())}\"/></xsl:for-each-group>",
                "<xsl:for-each-group select=\"list/i/s\" group-starting-with=\"s\"><b n=\"{count(current-group())}\"/></xsl:for-each-group>"
            )
        );

    [Test]
    public async Task Fork_IgnoresFallback() =>
        await AssertSameAsTree(
            Source(
                "<xsl:fork><xsl:fallback><x/></xsl:fallback>"
                    + Seq("count(list/i)")
                    + Seq("count(list/other)")
                    + "</xsl:fork>"
            )
        );

    [Test]
    public async Task Fork_ResultsAreInTheOrderOfTheBranches()
    {
        var declarations = Fork(Seq("count(list/other)"), Seq("exists(list/i)"), Seq("sum(list/i/@n)"));

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo("[1|true|21]");
    }

    // Stops reading only when every branch is done: exists and empty are done at the first item, count is not.
    [Test]
    public async Task Fork_ReadsTheStreamUntilEveryBranchIsDone()
    {
        var content = "<list><i n=\"1\"/>" + new string(' ', 100_000) + "<i n=\"2\"/><broken></list>";

        await Assert
            .That(Run(Fork(Seq("exists(list/i)"), Seq("empty(list/i)")), SchematronStreamingMode.Fallback, content))
            .IsEqualTo("[true|false]");
        await Assert
            .That(Run(Fork(Seq("exists(list/i)"), Seq("count(list/i)")), SchematronStreamingMode.Fallback, content))
            .Contains("is not available");
    }

    [Test]
    [Arguments("count(list/i)", "sum(list/i/@n)")]
    public async Task Fork_ReadsTheStream(params string[] folds)
    {
        var result = Run(
            Fork([.. folds.Select(Seq)]),
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>",
            configure: b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///list.xml' has more than 4 attributes.");
    }

    [Test]
    public async Task Fork_GroupBranches_ReadTheStream()
    {
        var result = Run(
            Fork(
                Group("group-adjacent=\"@g\""),
                "<xsl:for-each-group select=\"list/i\" group-ending-with=\"i[@g = 'b']\"><e/></xsl:for-each-group>"
            ),
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>",
            configure: b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///list.xml' has more than 4 attributes.");
    }

    [Test]
    public async Task Fork_FailingBranch_FailsAsOnTheTree()
    {
        var declarations = Fork(Seq("count(list/i)"), Seq("sum(list/i/@g)"));
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(expected).DoesNotStartWith("[");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    // xsl:merge-source.

    private const string A =
        "<list><i n=\"1\" s=\"a1\"/><i n=\"3\" s=\"a3\"/><i n=\"3\" s=\"a3b\"/><i n=\"7\" s=\"a7\"/></list>";

    private const string B = "<list><i n=\"2\" s=\"b2\"/><i n=\"3\" s=\"b3\"/><i n=\"4\" s=\"b4\"/></list>";

    private static string Merge(
        string source = "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"",
        string key = "<xsl:merge-key select=\"@n\" data-type=\"number\"/>",
        string action =
            "<m k=\"{current-merge-key()}\" n=\"{count(current-merge-group())}\"><xsl:for-each select=\"current-merge-group()\"><xsl:value-of select=\"@s\"/>;</xsl:for-each></m>",
        string more = ""
    ) =>
        "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:merge>"
        + $"<xsl:merge-source {source}>{key}</xsl:merge-source>{more}"
        + $"<xsl:merge-action>{action}</xsl:merge-action></xsl:merge></xsl:function>";

    [Test]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"")]
    [Arguments("for-each-source=\"('b.xml', 'a.xml')\" select=\"list/i\" streamable=\"yes\"")]
    [Arguments("for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\"")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml', 'a.xml')\" select=\"list/i\" streamable=\"yes\"")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i[@n != '4']\" streamable=\"yes\"")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/missing\" streamable=\"yes\"")]
    [Arguments("name=\"x\" for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"")]
    public async Task Merge_StreamedSource_HasTheResultOfTheTree(string source) =>
        await AssertSameAsTree(Merge(source), A, B);

    [Test]
    public async Task Merge_KeysOfSeveralValuesAndTextKeys_HaveTheResultOfTheTree()
    {
        const string key = "<xsl:merge-key select=\"@g\"/><xsl:merge-key select=\"@n\" data-type=\"number\"/>";

        await AssertSameAsTree(
            Merge(key: key),
            "<list><i n=\"1\" g=\"a\" s=\"1\"/><i n=\"2\" g=\"a\" s=\"2\"/><i n=\"1\" g=\"b\" s=\"3\"/></list>",
            "<list><i n=\"1\" g=\"a\" s=\"4\"/><i n=\"3\" g=\"b\" s=\"5\"/></list>"
        );
    }

    [Test]
    public async Task Merge_DescendingInput_HasTheResultOfTheTree() =>
        await AssertSameAsTree(
            Merge(key: "<xsl:merge-key select=\"@n\" data-type=\"number\" order=\"descending\"/>"),
            "<list><i n=\"9\" s=\"a9\"/><i n=\"5\" s=\"a5\"/></list>",
            "<list><i n=\"7\" s=\"b7\"/><i n=\"5\" s=\"b5\"/><i n=\"1\" s=\"b1\"/></list>"
        );

    [Test]
    public async Task Merge_ManyItems_HaveTheResultOfTheTree()
    {
        static string Items(int step, int count) =>
            "<list>"
            + string.Concat(Enumerable.Range(0, count).Select(n => $"<i n=\"{n * step}\" s=\"{step}-{n}\"/>"))
            + "</list>";

        await AssertSameAsTree(Merge(), Items(2, 400), Items(3, 300));
    }

    [Test]
    public async Task Merge_NamedGroups_HaveTheResultOfTheTree() =>
        await AssertSameAsTree(
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:merge>"
                + "<xsl:merge-source name=\"x\" for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\"><xsl:merge-key select=\"@n\" data-type=\"number\"/></xsl:merge-source>"
                + "<xsl:merge-source name=\"y\" for-each-source=\"'b.xml'\" select=\"list/i\" streamable=\"yes\"><xsl:merge-key select=\"@n\" data-type=\"number\"/></xsl:merge-source>"
                + "<xsl:merge-action><m k=\"{current-merge-key()}\" x=\"{count(current-merge-group('x'))}\" y=\"{count(current-merge-group('y'))}\"/></xsl:merge-action>"
                + "</xsl:merge></xsl:function>",
            A,
            B
        );

    // A streamed source and a source that is read on a tree merge together.
    [Test]
    public async Task Merge_StreamedAndBufferedSources_HaveTheResultOfTheTree() =>
        await AssertSameAsTree(
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:merge>"
                + "<xsl:merge-source for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\"><xsl:merge-key select=\"@n\" data-type=\"number\"/></xsl:merge-source>"
                + "<xsl:merge-source for-each-source=\"'b.xml'\" select=\"list/i\"><xsl:merge-key select=\"@n\" data-type=\"number\"/></xsl:merge-source>"
                + "<xsl:merge-action><m k=\"{current-merge-key()}\" n=\"{count(current-merge-group())}\"/></xsl:merge-action>"
                + "</xsl:merge></xsl:function>",
            A,
            B
        );

    [Test]
    public async Task Merge_InputOutOfOrder_FailsAsOnTheTree()
    {
        var declarations = Merge();
        var unsorted = "<list><i n=\"1\" s=\"x\"/><i n=\"5\" s=\"x\"/><i n=\"2\" s=\"x\"/></list>";
        var expected = Run(declarations, SchematronStreamingMode.Off, unsorted, B);

        await Assert.That(expected).Contains("XTDE2220");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, unsorted, B)).IsEqualTo(expected);
    }

    [Test]
    public async Task Merge_MalformedInput_Fails()
    {
        var result = Run(Merge(), SchematronStreamingMode.Fallback, "<list><i n=\"1\" s=\"a\"/><i></list>", B);

        await Assert.That(result).Contains("is not available");
    }

    [Test]
    public async Task Merge_MissingDocument_FailsWithXtre1160()
    {
        var declarations = Merge("for-each-source=\"('a.xml', 'missing.xml')\" select=\"list/i\" streamable=\"yes\"");
        var expected = Run(declarations, SchematronStreamingMode.Off, A, B);

        var streamed = Run(declarations, SchematronStreamingMode.Fallback, A, B);

        await Assert.That(expected).DoesNotStartWith("[");
        await Assert.That(streamed).DoesNotStartWith("[");
        await Assert.That(streamed).Contains("missing.xml");
        await Assert.That(Constraints(declarations, SchematronStreamingMode.Fallback)).Contains("XTRE1160");
    }

    [Test]
    public async Task ForEachGroup_Xml11Document_IsEvaluatedOnATree() =>
        await AssertSameAsTree(Source(Group("group-adjacent=\"@g\"")), "<?xml version=\"1.1\"?>" + List);

    [Test]
    public async Task Fork_Xml11Document_IsEvaluatedOnATree() =>
        await AssertSameAsTree(Fork(Seq("count(list/i)"), Seq("sum(list/i/@n)")), "<?xml version=\"1.1\"?>" + List);

    [Test]
    public async Task Merge_Xml11Document_IsEvaluatedOnATree() =>
        await AssertSameAsTree(Merge(), "<?xml version=\"1.1\"?>" + A, B);

    [Test]
    public async Task Merge_ReadsTheStream()
    {
        var result = Run(
            Merge(),
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\" n=\"1\"/></list>",
            B,
            b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///a.xml' has more than 4 attributes.");
    }

    // Shapes that stay on a tree.
    [Test]
    [Arguments(
        "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\" sort-before-merge=\"yes\"",
        ""
    )]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list//i\" streamable=\"yes\"", "")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i[2]\" streamable=\"yes\"", "")]
    [Arguments("select=\"doc('a.xml')/list/i\" streamable=\"yes\"", "")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"", "../x")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"", "ancestor::list/@k")]
    [Arguments("for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"", "string-join(*, '')")]
    public async Task Merge_OtherShapes_KeepTheTree(string source, string keySelect)
    {
        ArgumentNullException.ThrowIfNull(keySelect);

        var key = keySelect.Length == 0 ? null : $"<xsl:merge-key select=\"{keySelect}\"/>";
        var declarations = key is null ? Merge(source) : Merge(source, key);
        var expected = Run(declarations, SchematronStreamingMode.Off, A, B);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, A, B)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    [Arguments("<m n=\"{string-join(current-merge-group()/@s, ',')}\"/>")]
    [Arguments("<m n=\"{count(current-merge-group()/..)}\"/>")]
    [Arguments("<m n=\"{count(current-merge-group()/ancestor::*)}\"/>")]
    [Arguments("<m n=\"{count(current-merge-group() | .)}\"/>")]
    [Arguments("<m n=\"{count(current-merge-group()/following-sibling::*)}\"/>")]
    public async Task Merge_ActionThatOrdersOrLeavesTheGroupNodes_KeepsTheTree(string action)
    {
        var declarations = Merge(action: action);
        var expected = Run(declarations, SchematronStreamingMode.Off, A, B);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, A, B)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    // The streamed shapes that were found to differ from the tree when they were analyzed as grounded.

    private const string ParentCount = "string(count(f:run()/..))";

    [Test]
    [Arguments("<xsl:sequence select=\"current-group()\"/>")]
    [Arguments("<xsl:sequence select=\"(current-group())\"/>")]
    [Arguments("<xsl:sequence select=\"current-group()[1]\"/>")]
    [Arguments("<xsl:sequence select=\".\"/>")]
    [Arguments("<xsl:sequence select=\"@n\"/>")]
    [Arguments("<xsl:sequence select=\"(., @n)\"/>")]
    [Arguments("<xsl:variable name=\"g\" select=\"current-group()\"/><xsl:sequence select=\"$g\"/>")]
    [Arguments("<xsl:for-each select=\"current-group()\"><xsl:sequence select=\".\"/></xsl:for-each>")]
    [Arguments("<xsl:iterate select=\"current-group()\"><xsl:sequence select=\".\"/></xsl:iterate>")]
    [Arguments("<xsl:iterate select=\"current-group()\"><xsl:break select=\".\"/></xsl:iterate>")]
    public async Task ForEachGroup_BodyThatReturnsNodes_KeepsTheTree(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var declarations = Source(Group("group-adjacent=\"@g\"", body));
        var expected = Run(declarations, SchematronStreamingMode.Off, render: ParentCount);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, render: ParentCount)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    [Arguments("<g n=\"{count(/list/i)}\"/>")]
    [Arguments("<g n=\"{count(//i)}\"/>")]
    [Arguments("<g n=\"{count(current-group()[/list])}\"/>")]
    [Arguments("<xsl:for-each select=\"current-group()\"><g n=\"{count(/list/i)}\"/></xsl:for-each>")]
    [Arguments("<g n=\"{count(current-group()/self::i/preceding::i)}\"/>")]
    [Arguments("<g n=\"{count(current-group()/following-sibling::i)}\"/>")]
    public async Task ForEachGroup_BodyThatLeavesTheGroup_KeepsTheTree(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var declarations = Source(Group("group-adjacent=\"@g\"", body));
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    // Shapes that the text of an earlier rule rejected although they are streamable.
    [Test]
    [Arguments("group-starting-with=\"i[@g = 'b'] | i[@n = '6']\"", "")]
    [Arguments("group-ending-with=\"i[@g = 'b'] | i[@n = '6']\"", "")]
    [Arguments("group-adjacent=\"@g\"", "<xsl:value-of select=\"current-group()/@n\" separator=\" | \"/>")]
    [Arguments("group-adjacent=\"@g\"", "<xsl:sequence select=\"concat('a', ' is ', @g, ' .. ')\"/>")]
    [Arguments("group-adjacent=\"@g\"", "<xsl:sequence select=\"string-join(current-group()//s, ' ')\"/>")]
    public async Task ForEachGroup_StreamedShapes_AreStreamed(string attributes, string body)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(body);

        var declarations = Source(Group(attributes, body));
        await AssertSameAsTree(declarations);

        var result = Run(
            declarations,
            SchematronStreamingMode.Fallback,
            "<list><i a=\"\" b=\"\" c=\"\" d=\"\" e=\"\"/></list>",
            configure: b => b.WithLimits(ValidationLimits.Default.WithMaxAttributesPerElement(4))
        );

        await Assert.That(result).Contains("An element of 'file:///list.xml' has more than 4 attributes.");
    }

    [Test]
    public async Task Fork_InsideAnElement_HasTheResultOfTheTree()
    {
        static string Declarations(string fork) =>
            "<xsl:function name=\"f:run\" as=\"item()*\"><out><xsl:source-document href=\"list.xml\" streamable=\"yes\">"
            + fork
            + "</xsl:source-document></out></xsl:function>";

        foreach (
            var fork in new[]
            {
                "<xsl:fork>" + Seq("count(list/i)") + Seq("sum(list/i/@n)") + "</xsl:fork>",
                "<xsl:fork>"
                    + Group("group-adjacent=\"@g\"")
                    + "<xsl:for-each-group select=\"list/i\" group-starting-with=\"i[@g = 'b']\"><s n=\"{count(current-group())}\"/></xsl:for-each-group></xsl:fork>",
            }
        )
        {
            var declarations = Declarations(fork);
            const string render = "string-join(for $n in f:run()/(@*, node()) return string($n), '|')";
            var expected = Run(declarations, SchematronStreamingMode.Off, render: render);

            await Assert.That(expected).StartsWith("[");
            await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, render: render)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("<m n=\"{string-join(current-merge-group()[@s]/@s, ',')}\"/>")]
    [Arguments("<m n=\"{string-join((current-merge-group())/@s, ',')}\"/>")]
    [Arguments("<xsl:variable name=\"g\" select=\"current-merge-group()\"/><m n=\"{string-join($g/@s, ',')}\"/>")]
    [Arguments("<xsl:sequence select=\"current-merge-group()\"/>")]
    [Arguments("<m n=\"{count(/list)}\"/>")]
    [Arguments("<xsl:for-each select=\"current-merge-group()\"><m n=\"{count(//i)}\"/></xsl:for-each>")]
    public async Task Merge_ActionThatReturnsOrOrdersNodes_KeepsTheTree(string action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var declarations = Merge(action: action);
        var expected = Run(declarations, SchematronStreamingMode.Off, A, B, render: MergeRender);

        await Assert
            .That(Run(declarations, SchematronStreamingMode.Fallback, A, B, render: MergeRender))
            .IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    private const string MergeRender =
        "string-join(for $r in f:run() return if ($r instance of node()) then concat(name($r), ':', string($r/@n), ':', count($r/..)) else string($r), '|')";

    private const string Accumulator =
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"i\" select=\"$value + 1\"/></xsl:accumulator>";

    [Test]
    [Arguments("<xsl:merge-key select=\"accumulator-before('c')\" data-type=\"number\"/>", "<m/>")]
    [Arguments("<xsl:merge-key select=\"position()\" data-type=\"number\"/>", "<m/>")]
    [Arguments("<xsl:merge-key select=\"@n\" data-type=\"number\"/>", "<m n=\"{accumulator-before('c')}\"/>")]
    public async Task Merge_AccumulatorsAndPositions_KeepTheTree(string key, string action)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(action);

        var content = "<list><i n=\"1\"/><i n=\"2\"/><i n=\"3\"/></list>";
        var declarations = Accumulator + Merge(key: key, action: action);
        var expected = Run(declarations, SchematronStreamingMode.Off, content, content);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, content, content)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    public async Task Merge_ItemThatIsANode_IsReadOnATree()
    {
        // The nodes are the context of document(.), which resolves a node against its own base URI.
        var declarations = Merge(
            "for-each-source=\"(doc('a.xml')/list/i[1]/@n)\" select=\"list/i\" streamable=\"yes\""
        );
        var expected = Run(declarations, SchematronStreamingMode.Off, A, B);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, A, B)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "<xsl:for-each-group select=\"list/i[number(@n) idiv 0 = 1]\" group-adjacent=\"@g\"><g/></xsl:for-each-group>"
    )]
    [Arguments("<xsl:for-each-group select=\"list/i\" group-adjacent=\"number(@n) idiv 0\"><g/></xsl:for-each-group>")]
    [Arguments(
        "<xsl:for-each-group select=\"list/i\" group-starting-with=\"i[number(@n) idiv 0 = 1]\"><g/></xsl:for-each-group>"
    )]
    [Arguments(
        "<xsl:for-each-group select=\"list/i\" group-ending-with=\"i[number(@n) idiv 0 = 1]\"><g/></xsl:for-each-group>"
    )]
    [Arguments(
        "<xsl:fork><xsl:for-each-group select=\"list/i\" group-adjacent=\"number(@n) idiv 0\"><g/></xsl:for-each-group></xsl:fork>"
    )]
    [Arguments(
        "<xsl:fork><xsl:sequence select=\"sum(list/i/@g)\"/><xsl:sequence select=\"count(list/i)\"/></xsl:fork>"
    )]
    // Every item has the same key, so the body runs when the document has ended.
    [Arguments(
        "<xsl:fork><xsl:for-each-group select=\"list/i\" group-adjacent=\"'k'\"><xsl:sequence select=\"1 idiv 0\"/></xsl:for-each-group></xsl:fork>"
    )]
    public async Task DynamicError_HasTheCodeOfTheTree(string body)
    {
        var expected = Constraints(Source(body), SchematronStreamingMode.Off);

        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Constraints(Source(body), SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i[number(@n) idiv 0 = 1]\" streamable=\"yes\"",
        "@n",
        "<m/>"
    )]
    [Arguments(
        "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"",
        "number(@n) idiv 0",
        "<m/>"
    )]
    [Arguments(
        "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"",
        "@n",
        "<xsl:sequence select=\"1 idiv 0\"/>"
    )]
    [Arguments("for-each-source=\"string(1 idiv 0)\" select=\"list/i\" streamable=\"yes\"", "@n", "<m/>")]
    [Arguments("for-each-source=\"'a.xml#part'\" select=\"list/i\" streamable=\"yes\"", "@n", "<m/>")]
    [Arguments("for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\"", "(@n, @s)", "<m/>")]
    // The second input has a number as its key and the first one a string, so the keys cannot be compared.
    [Arguments(
        "for-each-source=\"('a.xml', 'b.xml')\" select=\"list/i\" streamable=\"yes\"",
        "if (@s = 'b2') then number(@n) else string(@n)",
        "<m/>"
    )]
    // The keys of one input cannot be compared between two of its items.
    [Arguments(
        "for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\"",
        "if (@s = 'a3') then number(@n) else string(@n)",
        "<m/>"
    )]
    // Not a URI reference, so resolving it against the base URI fails.
    [Arguments("for-each-source=\"':a.xml'\" select=\"list/i\" streamable=\"yes\"", "@n", "<m/>")]
    public async Task Merge_DynamicError_HasTheCodeOfTheTree(string source, string key, string action)
    {
        var declarations = Merge(source, $"<xsl:merge-key select=\"{key}\"/>", action);
        var expected = Constraints(declarations, SchematronStreamingMode.Off);

        await Assert.That(Constraints(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    // Constructs that strict streaming rejects, and the other modes evaluate on a tree.
    [Test]
    [Arguments("<a/><xsl:for-each-group select=\"list/i\" group-adjacent=\"@g\"><g/></xsl:for-each-group>")]
    [Arguments("<a/><xsl:fork><xsl:sequence select=\"count(list/i)\"/></xsl:fork>")]
    [Arguments("<xsl:fork xpath-default-namespace=\"urn:x\"><xsl:sequence select=\"count(list/i)\"/></xsl:fork>")]
    [Arguments("<xsl:fork/>")]
    [Arguments("<xsl:fork><xsl:value-of select=\"count(list/i)\"/></xsl:fork>")]
    [Arguments("<xsl:for-each-group select=\"list/i\" group-adjacent=\"string(.)\"><g/></xsl:for-each-group>")]
    [Arguments("<xsl:for-each-group select=\".//i\" group-adjacent=\"@g\"><g/></xsl:for-each-group>")]
    [Arguments(
        "<xsl:for-each-group select=\"list/i\" group-adjacent=\"@g\" group-starting-with=\"i\"><g/></xsl:for-each-group>"
    )]
    [Arguments("<xsl:for-each-group select=\"list/i\" group-starting-with=\"i[2]\"><g/></xsl:for-each-group>")]
    [Arguments(
        "<xsl:for-each-group select=\"list/i\" group-adjacent=\"@g\"><xsl:apply-templates select=\"current-group()\"/></xsl:for-each-group>"
    )]
    [Arguments(
        "<xsl:for-each-group select=\"list/i\" group-adjacent=\"@g\"><xsl:iterate select=\"current-group()\"><xsl:on-completion select=\".\"/></xsl:iterate></xsl:for-each-group>"
    )]
    [Arguments("<xsl:apply-templates select=\".//i\"/>")]
    [Arguments("<xsl:apply-templates select=\"reverse(list)\"/>")]
    public async Task Strict_OutsideTheSubset_IsXTSE3430(string body) =>
        await Assert.That(StrictCodes(Source(body))).Contains("XTSE3430");

    [Test]
    [Arguments("<xsl:merge-key select=\"@n\"><a/></xsl:merge-key>", "<m/>")]
    [Arguments("<xsl:merge-key>text</xsl:merge-key>", "<m/>")]
    [Arguments("<xsl:merge-key select=\"position()\"/>", "<m/>")]
    [Arguments("<xsl:merge-key select=\"@n\" order=\"{'ascending'}\"/>", "<m/>")]
    [Arguments("text<xsl:merge-key select=\"@n\"/>", "<m/>")]
    [Arguments("<xsl:merge-key select=\"@n\"/>", "<m n=\"{accumulator-before('c')}\"/>")]
    public async Task Strict_MergeOutsideTheSubset_IsXTSE3430(string key, string action) =>
        await Assert.That(StrictCodes(Merge(key: key, action: action))).Contains("XTSE3430");

    [Test]
    public async Task Strict_MergeSourceWithAnExtensionAttribute_IsXTSE3430() =>
        await Assert
            .That(
                StrictCodes(
                    Merge(
                        "xmlns:e=\"urn:e\" e:hint=\"x\" for-each-source=\"'a.xml'\" select=\"list/i\" streamable=\"yes\""
                    )
                )
            )
            .Contains("XTSE3430");
}
