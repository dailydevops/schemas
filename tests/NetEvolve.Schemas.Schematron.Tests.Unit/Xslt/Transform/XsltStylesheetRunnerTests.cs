namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Transform;

using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The stylesheet runner behind <c>fn:transform</c>: a stylesheet runs without a Schematron schema, and loads only through the resolver of the context.</summary>
public class XsltStylesheetRunnerTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static XdmItem Node(string xml) =>
        XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document));

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmSequence Seq(XdmItem item) => XdmSequence.Create(item);

    private static XdmSequence Options(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(Text(key), Seq(value));
        }

        return map.ToSequence();
    }

    private static string Stylesheet(string body, string attributes = "") =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl} {attributes}>{body}</xsl:stylesheet>";

    private static string Output(XdmSequence result)
    {
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text("output"), out var output);
        _ = output[0].TryGetNode(out var document);
        return document.StringValue();
    }

    private static string Run(string stylesheet, string? source, params (string Key, XdmItem Value)[] more)
    {
        var entries = new System.Collections.Generic.List<(string, XdmItem)> { ("stylesheet-node", Node(stylesheet)) };
        if (source is not null)
        {
            entries.Add(("source-node", Node(source)));
        }

        entries.AddRange(more);
        using var context = new XPathEvaluationContext();
        return Output(new XsltStylesheetRunner().Transform(Options([.. entries]), context));
    }

    private static string Code(Func<XdmSequence> action)
    {
        try
        {
            _ = action();
            return "none";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code.ToString();
        }
    }

    [Test]
    public async Task IntegralDecimalForIntegerResult_UnderXslt30_IsStillATypeError()
    {
        var stylesheet = Stylesheet(
            "<xsl:template match=\"/\"><out><xsl:call-template name=\"ten\"/></out></xsl:template>"
                + "<xsl:template name=\"ten\" as=\"xs:integer\"><xsl:sequence select=\"10.\"/></xsl:template>",
            "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

        var failure = await Assert.That(() => Run(stylesheet, "<a/>")).Throws<XPathException>();

        _ = await Assert.That(failure!.Message).Contains("XTTE0505");
    }

    [Test]
    [Arguments("4.0")]
    [Arguments("4")]
    public async Task InitialMatchSelectionOfAtomicValues_UnderXslt40_RunsOtherwise(string version)
    {
        var selection = XdmSequence.Create([XdmItem.FromInteger(1), XdmItem.FromInteger(2)]);
        var options = XdmMap
            .Empty.Put(
                Text("stylesheet-text"),
                Seq(
                    Text(
                        $"<xsl:stylesheet version=\"4.0\" {Xsl} xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
                            + "<xsl:template match=\".\" as=\"xs:integer\"><xsl:sequence select=\"() otherwise 10.\"/></xsl:template>"
                            + "</xsl:stylesheet>"
                    )
                )
            )
            .Put(Text("delivery-format"), Seq(Text("raw")))
            .Put(Text("xslt-version"), Seq(XdmItem.FromDecimal(XsdDecimal.Parse(version).Value)))
            .Put(Text("initial-match-selection"), selection)
            .ToSequence();
        using var context = new XPathEvaluationContext();

        var result = new XsltStylesheetRunner().Transform(options, context);

        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text("output"), out var output);
        _ = await Assert.That(output.Count).IsEqualTo(2);
        await Assert.That(output[1].TryGetInteger(out var number)).IsTrue();
        _ = await Assert.That(number).IsEqualTo(10L);
    }

    [Test]
    public async Task StaticCurrentDateTime_WithCacheFalse_IsEvaluatedAgainForEachCall()
    {
        const string Query = """
            let $xsl := "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>
                <xsl:variable name='dateTime' static='yes' select='current-dateTime()'/>
                <xsl:template match='/'>
                    <x dither='{sum((-100000 to +100000)!(.*.))}'><xsl:value-of select='$dateTime'/></x>
                </xsl:template>
            </xsl:stylesheet>"
            return let $one := fn:transform(map { "stylesheet-text": $xsl, "source-node": parse-xml("<doc1/>"), "cache": false() })?output//x/string()
            return let $two := fn:transform(map { "stylesheet-text": $xsl, "source-node": parse-xml("<doc2/>"), "cache": false() })?output//x/string()
            return $one eq $two
            """;
        var compiled = XPathExpression.TryCompile(
            Query,
            XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31).Build(),
            XPathEngine.AllSlots
        );
        using var context = new XPathEvaluationContext();
        context.Host.Transform = new XsltStylesheetRunner();
        var result = compiled.Expression!.TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        _ = result.Value[0].TryGetBoolean(out var same);
        await Assert.That(same).IsFalse();
    }

    // A message is a diagnostic, not an error: fn:transform has no channel for it, wherever it is raised.
    [Test]
    [Arguments("<xsl:template match=\"/\"><xsl:message>m</xsl:message>x</xsl:template>")]
    [Arguments(
        "<xsl:function name=\"xsl2:f\" xmlns:xsl2=\"urn:f\"><xsl:message>m</xsl:message><xsl:sequence select=\"'x'\"/></xsl:function>"
            + "<xsl:template match=\"/\" xmlns:g=\"urn:f\"><xsl:value-of select=\"g:f()\"/></xsl:template>"
    )]
    [Arguments(
        "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"a\"><xsl:message>m</xsl:message><xsl:sequence select=\"1\"/></xsl:accumulator-rule></xsl:accumulator>"
            + "<xsl:template match=\"a\"><xsl:if test=\"accumulator-after('c') = 1\">x</xsl:if></xsl:template>"
    )]
    public async Task Message_DoesNotFailTheTransform(string body) =>
        await Assert.That(Run(Stylesheet(body), "<a/>")).IsEqualTo("x");

    [Test]
    public async Task StylesheetNode_ApplyTemplatesToTheSourceNode_BuildsTheResultDocument() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template match=\"/a\"><r><xsl:value-of select=\"b\"/></r></xsl:template>"),
                    "<a><b>x</b></a>"
                )
            )
            .IsEqualTo("x");

    [Test]
    public async Task InitialMode_SelectsTheTemplateRulesOfThatMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\">default</xsl:template><xsl:template match=\"/\" mode=\"m\">moded</xsl:template>"
                    ),
                    "<a/>",
                    ("initial-mode", Text("m"))
                )
            )
            .IsEqualTo("moded");

    [Test]
    public async Task StripSpace_RemovesWhitespaceOnlyTextNodesOfTheSourceDocument() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:strip-space elements=\"*\"/><xsl:template match=\"/\"><xsl:value-of select=\"count(a/text())\"/></xsl:template>"
                    ),
                    "<a> <b/> </a>"
                )
            )
            .IsEqualTo("0");

    [Test]
    public async Task PreserveSpace_KeepsTheWhitespaceOnlyTextNodesOfTheSourceDocument() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template match=\"/\"><xsl:value-of select=\"count(a/text())\"/></xsl:template>"),
                    "<a> <b/> </a>"
                )
            )
            .IsEqualTo("2");

    [Test]
    public async Task SimplifiedStylesheet_ActsAsTheTemplateOfTheRootNode() =>
        await Assert
            .That(Run($"<out {Xsl} xsl:version=\"2.0\"><xsl:value-of select=\".\"/></out>", "<doc>this</doc>"))
            .IsEqualTo("this");

    [Test]
    public async Task SimplifiedStylesheet_AsNestedElement_KeepsInheritedNamespaces()
    {
        using var context = new XPathEvaluationContext();
        var document = XmlDocumentLoader
            .Load(
                $"<w xmlns:p=\"urn:p\"><out {Xsl} xsl:version=\"2.0\"><xsl:value-of select=\"name(doc/p:x)\"/></out></w>".AsSpan()
            )
            .Document;
        var sheet = new XPathNode(document.FirstChild.FirstChild);
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(XdmItem.FromNode(sheet)))
            .Put(Text("source-node"), Seq(Node("<doc xmlns:p=\"urn:p\"><p:x/></doc>")))
            .ToSequence();

        await Assert.That(Output(new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("p:x");
    }

    [Test]
    public async Task InitialMatchSelection_AppliesTheTemplateRulesToEveryItemInOrder()
    {
        using var context = new XPathEvaluationContext();
        var selection = XdmSequence.Create([Node("<a>x</a>"), Node("<a>y</a>")]);
        var sheet = Stylesheet("<xsl:template match=\"/\"><xsl:value-of select=\"a\"/></xsl:template>");
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(sheet)))
            .Put(Text("initial-match-selection"), selection)
            .ToSequence();

        await Assert.That(Output(new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("xy");
    }

    [Test]
    public async Task InitialMatchSelection_OfAtomicValues_AppliesTheTemplateRulesAndDeliversRawItems()
    {
        using var context = new XPathEvaluationContext();
        var selection = XdmSequence.Create([XdmItem.FromInteger(1), XdmItem.FromInteger(2), XdmItem.FromInteger(3)]);
        var sheet = Stylesheet(
            "<xsl:template match=\".\" as=\"xs:integer\"><xsl:sequence select=\". * .\"/></xsl:template>",
            "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(sheet)))
            .Put(Text("initial-match-selection"), selection)
            .Put(Text("delivery-format"), Seq(Text("raw")))
            .ToSequence();

        var value = Entry(new XsltStylesheetRunner().Transform(options, context));

        await Assert.That(value.Count).IsEqualTo(3);
        await Assert.That(value[2].TryGetInteger(out var last)).IsTrue();
        await Assert.That(last).IsEqualTo(9L);
    }

    [Test]
    [Arguments("<xsl:template match=\"a\">c</xsl:template>", "XTTE0520")]
    [Arguments(
        "<xsl:mode on-multiple-match=\"fail\"/><xsl:template match=\".\">a</xsl:template><xsl:template match=\".\">b</xsl:template>",
        "XTDE0540"
    )]
    public async Task InitialMatchSelection_OfAtomicValues_FailsWithoutASingleTemplateForDot(string body, string code)
    {
        using var context = new XPathEvaluationContext();
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(Stylesheet(body))))
            .Put(Text("initial-match-selection"), XdmSequence.Create(XdmItem.FromInteger(1)))
            .ToSequence();

        var failure = Assert.Throws<XPathException>(() => new XsltStylesheetRunner().Transform(options, context));

        await Assert.That(failure.Message).Contains(code);
    }

    [Test]
    public async Task InitialMatchSelection_OfAtomicValues_UnionOfDotPatternsMatches()
    {
        using var context = new XPathEvaluationContext();
        var sheet = Stylesheet("<xsl:template match=\".|.\"><xsl:sequence select=\". + 1\"/></xsl:template>");
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(sheet)))
            .Put(Text("initial-match-selection"), XdmSequence.Create(XdmItem.FromInteger(1)))
            .Put(Text("delivery-format"), Seq(Text("raw")))
            .ToSequence();

        var value = Entry(new XsltStylesheetRunner().Transform(options, context));

        await Assert.That(value[0].TryGetInteger(out var number)).IsTrue();
        await Assert.That(number).IsEqualTo(2L);
    }

    [Test]
    public async Task InitialMatchSelection_WithAnInitialTemplate_FailsWithFoxt0002()
    {
        using var context = new XPathEvaluationContext();
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(Stylesheet("<xsl:template name=\"go\">c</xsl:template>"))))
            .Put(Text("initial-match-selection"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("initial-template"), Seq(Text("go")))
            .ToSequence();

        await Assert.That(Code(() => new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task InitialMatchSelection_WithASourceNode_FailsWithFoxt0002()
    {
        using var context = new XPathEvaluationContext();
        var options = XdmMap
            .Empty.Put(Text("stylesheet-node"), Seq(Node(Stylesheet("<xsl:template match=\"/\">c</xsl:template>"))))
            .Put(Text("initial-match-selection"), XdmSequence.Create(Node("<a/>")))
            .Put(Text("source-node"), Seq(Node("<a/>")))
            .ToSequence();

        await Assert.That(Code(() => new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task XsltVersion_WithADecimal_IsAccepted() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template match=\"/\">ok</xsl:template>"),
                    "<a/>",
                    ("xslt-version", XdmItem.FromDecimal(XsdDecimal.Parse("3.0").Value))
                )
            )
            .IsEqualTo("ok");

    [Test]
    public async Task XsltVersion_WithAString_FailsWithXpty0004()
    {
        using var context = new XPathEvaluationContext();
        var options = Options(
            ("stylesheet-node", Node(Stylesheet("<xsl:template match=\"/\">ok</xsl:template>"))),
            ("source-node", Node("<a/>")),
            ("xslt-version", Text("2.0"))
        );

        await Assert.That(Code(() => new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("1.0")]
    [Arguments("2.0")]
    [Arguments("4.0")]
    [Arguments("17.5")]
    public async Task XsltVersion_AnyDecimal_IsAccepted(string version) =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template match=\"/\">ok</xsl:template>"),
                    "<a/>",
                    ("xslt-version", XdmItem.FromDecimal(XsdDecimal.Parse(version).Value))
                )
            )
            .IsEqualTo("ok");

    [Test]
    public async Task StylesheetParams_KeepTheTypeOfTheSuppliedValue() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\"/><xsl:template match=\"/\"><xsl:value-of select=\"$p instance of xs:integer\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("stylesheet-params", XdmMap.Empty.Put(QName("p"), Seq(XdmItem.FromInteger(5))).ToSequence()[0])
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task InitialTemplate_RunsTheNamedTemplateWithoutASourceNode() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template name=\"go\">called</xsl:template>"),
                    null,
                    ("initial-template", Text("go"))
                )
            )
            .IsEqualTo("called");

    [Test]
    public async Task StylesheetParams_ArePassedToTheGlobalParameters() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\" select=\"'none'\"/><xsl:template match=\"/\"><xsl:value-of select=\"$p\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("stylesheet-params", XdmMap.Empty.Put(QName("p"), Seq(Text("given"))).ToSequence()[0])
                )
            )
            .IsEqualTo("given");

    private static XdmItem Params(params (string Name, string Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (name, value) in entries)
        {
            map = map.Put(Text(name), Seq(Text(value)));
        }

        return map.ToSequence()[0];
    }

    private const string ThreeParams =
        "<xsl:template name=\"main\"><xsl:param name=\"a\" select=\"'a0'\"/><xsl:param name=\"b\" select=\"'b0'\" tunnel=\"yes\"/>"
        + "<xsl:param name=\"c\" select=\"'c0'\"/><xsl:value-of select=\"$a, $b, $c\"/></xsl:template>";

    [Test]
    public async Task TemplateParams_OverrideTheNonTunnelParametersOfTheInitialTemplate() =>
        await Assert
            .That(
                Run(
                    Stylesheet(ThreeParams),
                    null,
                    ("initial-template", Text("main")),
                    ("template-params", Params(("a", "a1"), ("b", "ignored"), ("unknown", "x")))
                )
            )
            .IsEqualTo("a1 b0 c0");

    [Test]
    public async Task TunnelParams_OverrideTheTunnelParametersOfTheInitialTemplate() =>
        await Assert
            .That(
                Run(
                    Stylesheet(ThreeParams),
                    null,
                    ("initial-template", Text("main")),
                    ("template-params", Params(("a", "a1"))),
                    ("tunnel-params", Params(("b", "b1"), ("c", "ignored")))
                )
            )
            .IsEqualTo("a1 b1 c0");

    [Test]
    public async Task TemplateParams_ArePassedToTheTemplateRulesOfTheInitialMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\"><xsl:param name=\"p\" select=\"'none'\"/><xsl:value-of select=\"$p\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("template-params", Params(("p", "given")))
                )
            )
            .IsEqualTo("given");

    [Test]
    public async Task TemplateParams_MissingRequiredParameter_IsXtde0700()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            (
                                "stylesheet-node",
                                Node(
                                    Stylesheet(
                                        "<xsl:template name=\"main\"><xsl:param name=\"r\" required=\"yes\"/>x</xsl:template>"
                                    )
                                )
                            ),
                            ("initial-template", Text("main")),
                            ("template-params", Params(("other", "v")))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("XTDE0700");
    }

    private const string UserFunction =
        "<xsl:function name=\"my:f\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:param name=\"y\"/><this><xsl:value-of select=\"$x, $y\"/></this></xsl:function>";

    private static XdmItem Array(params string[] members) =>
        XdmArray.Create([.. members.Select(member => Seq(Text(member)))]).ToItem();

    private static XdmItem Name(string value) => XdmItem.FromString("Q{urn:t}" + value);

    [Test]
    public async Task InitialFunction_CallsTheFunctionWithTheFunctionParams() =>
        await Assert
            .That(
                Run(
                    Stylesheet(UserFunction, "xmlns:my=\"urn:t\""),
                    null,
                    ("initial-function", Name("f")),
                    ("function-params", Array("n1", "n2"))
                )
            )
            .IsEqualTo("n1 n2");

    [Test]
    public async Task InitialFunction_WithRawDelivery_ReturnsTheResultOfTheFunction()
    {
        using var context = new XPathEvaluationContext();
        var value = Entry(
            new XsltStylesheetRunner().Transform(
                Options(
                    (
                        "stylesheet-node",
                        Node(
                            Stylesheet(
                                "<xsl:function name=\"my:f\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x, 2\"/></xsl:function>",
                                "xmlns:my=\"urn:t\""
                            )
                        )
                    ),
                    ("initial-function", Name("f")),
                    ("function-params", Array("1")),
                    ("delivery-format", Text("raw"))
                ),
                context
            )
        );

        await Assert.That(value.Count).IsEqualTo(2);
    }

    [Test]
    public async Task InitialFunction_WithoutFunctionParams_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet(UserFunction, "xmlns:my=\"urn:t\""))),
                            ("initial-function", Name("f"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task InitialFunction_UnknownFunction_IsFoxt0003()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet(UserFunction, "xmlns:my=\"urn:t\""))),
                            ("initial-function", Name("g")),
                            ("function-params", Array("1", "2"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task StylesheetText_ParsesTheStylesheetFromAString()
    {
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(
            Options(
                ("stylesheet-text", Text(Stylesheet("<xsl:template match=\"/\">text</xsl:template>"))),
                ("source-node", Node("<a/>"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("text");
    }

    [Test]
    public async Task StylesheetBaseUri_IsTheStaticBaseUriOfAStylesheetText()
    {
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(
            Options(
                (
                    "stylesheet-text",
                    Text(
                        Stylesheet(
                            "<xsl:template match=\"/\"><xsl:value-of select=\"static-base-uri()\"/></xsl:template>"
                        )
                    )
                ),
                ("stylesheet-base-uri", Text("http://example.test/base/a.xsl")),
                ("source-node", Node("<a/>"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("http://example.test/base/a.xsl");
    }

    // Without a scheme, System.Uri reads these as file URIs on some platforms only.
    [Test]
    [Arguments("/base/a.xsl")]
    [Arguments("\\\\server\\share\\a.xsl")]
    public async Task StylesheetBaseUri_WithoutAScheme_IsRejectedOnEveryPlatform(string value)
    {
        using var context = new XPathEvaluationContext();
        var options = Options(
            ("stylesheet-text", Text(Stylesheet("<xsl:template match=\"/\">text</xsl:template>"))),
            ("stylesheet-base-uri", Text(value)),
            ("source-node", Node("<a/>"))
        );

        await Assert.That(Code(() => new XsltStylesheetRunner().Transform(options, context))).IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task StaticParams_GiveTheStaticParametersTheirValue() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"s\" static=\"yes\" select=\"'none'\"/>"
                            + "<xsl:template match=\"/\" use-when=\"$s = 'given'\">given</xsl:template>"
                            + "<xsl:template match=\"/\" use-when=\"$s = 'none'\">none</xsl:template>"
                    ),
                    "<a/>",
                    ("static-params", Params(("s", "given")))
                )
            )
            .IsEqualTo("given");

    [Test]
    public async Task StaticParams_AreReadableInSelectExpressions() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\" static=\"yes\" select=\"'dflt'\"/>"
                            + "<xsl:template match=\"/\"><xsl:value-of select=\"$p\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("static-params", Params(("p", "Hello World")))
                )
            )
            .IsEqualTo("Hello World");

    [Test]
    public async Task StaticParams_DependentStaticParamIsRecomputed() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\" static=\"yes\" select=\"'dflt'\"/>"
                            + "<xsl:param name=\"q\" static=\"yes\" select=\"upper-case($p)\"/>"
                            + "<xsl:template match=\"/\"><xsl:value-of select=\"$p\"/><xsl:value-of select=\"$q\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("static-params", Params(("p", "Hello")))
                )
            )
            .IsEqualTo("HelloHELLO");

    [Test]
    public async Task StaticParams_ProvidedValueOverridesADependentStaticParam() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\" static=\"yes\" select=\"'dflt'\"/>"
                            + "<xsl:param name=\"q\" static=\"yes\" select=\"upper-case($p)\"/>"
                            + "<xsl:template match=\"/\"><xsl:value-of select=\"$p\"/><xsl:value-of select=\"$q\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("static-params", Params(("p", "Hello"), ("q", "World")))
                )
            )
            .IsEqualTo("HelloWorld");

    [Test]
    public async Task Cache_IsAcceptedAsABoolean_AndOtherwiseFoxt0002()
    {
        var stylesheet = Node(Stylesheet("<xsl:template match=\"/\">c</xsl:template>"));

        await Assert
            .That(
                Fail(
                    ("stylesheet-node", stylesheet),
                    ("source-node", Node("<a/>")),
                    ("cache", XdmItem.FromBoolean(true))
                )
            )
            .IsEqualTo("none");
        await Assert
            .That(Fail(("stylesheet-node", stylesheet), ("source-node", Node("<a/>")), ("cache", Text("yes"))))
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task InitialMode_WithInitialTemplate_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet("<xsl:template name=\"t\"/>"))),
                            ("initial-mode", Text("m")),
                            ("initial-template", Text("t"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    private static string Fail(params (string Key, XdmItem Value)[] entries)
    {
        using var context = new XPathEvaluationContext();
        return Code(() => new XsltStylesheetRunner().Transform(Options(entries), context));
    }

    private static string Package(string body) =>
        $"<xsl:package name=\"urn:test:p\" package-version=\"1.0\" version=\"3.0\" {Xsl}>{body}</xsl:package>";

    [Test]
    public async Task PackageText_RunsTheTopLevelPackage()
    {
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(
            Options(
                ("package-text", Text(Package("<xsl:template match=\"/\">pkg</xsl:template>"))),
                ("source-node", Node("<a/>"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("pkg");
    }

    [Test]
    public async Task PackageText_WithExposeAndVisibilities_RunsAsPrincipal()
    {
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(
            Options(
                (
                    "package-text",
                    Text(
                        Package(
                            "<xsl:expose component=\"function\" names=\"*\" visibility=\"public\"/>"
                                + "<xsl:template name=\"t\" visibility=\"public\">named</xsl:template>"
                                + "<xsl:template match=\"/\"><xsl:call-template name=\"t\"/></xsl:template>"
                        )
                    )
                ),
                ("source-node", Node("<a/>"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("named");
    }

    [Test]
    public async Task PackageNode_RunsTheTopLevelPackage()
    {
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(
            Options(
                ("package-node", Node(Package("<xsl:template match=\"/\">node</xsl:template>"))),
                ("source-node", Node("<a/>"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("node");
    }

    [Test]
    public async Task PackageText_WithStylesheetText_IsFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("package-text", Text(Package(""))),
                    ("stylesheet-text", Text(Stylesheet(""))),
                    ("source-node", Node("<a/>"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task PackageVersion_WithoutPackageName_IsFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("package-text", Text(Package(""))),
                    ("package-version", Text("1.0")),
                    ("source-node", Node("<a/>"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task PackageName_NotAvailable_IsFoxt0003() =>
        await Assert
            .That(Fail(("package-name", Text("urn:test:missing")), ("source-node", Node("<a/>"))))
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task StylesheetText_NotWellFormed_IsFoxt0002() =>
        await Assert
            .That(Fail(("stylesheet-text", Text("<xsl:stylesheet")), ("source-node", Node("<a/>"))))
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task StylesheetText_WithStylesheetLocation_IsFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-text", Text(Stylesheet(""))),
                    ("stylesheet-location", Text("urn:test:a.xsl")),
                    ("source-node", Node("<a/>"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task FunctionParams_NotAnArray_IsFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-node", Node(Stylesheet(UserFunction, "xmlns:my=\"urn:t\""))),
                    ("initial-function", Name("f")),
                    ("function-params", Text("x"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task InitialFunction_WithInitialTemplate_IsFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-node", Node(Stylesheet(UserFunction, "xmlns:my=\"urn:t\""))),
                    ("initial-function", Name("f")),
                    ("initial-template", Text("t")),
                    ("function-params", Array("1", "2"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    [Arguments("template-params")]
    [Arguments("tunnel-params")]
    public async Task TemplateAndTunnelParams_NotAMap_IsFoxt0002(string option) =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-node", Node(Stylesheet("<xsl:template name=\"t\"/>"))),
                    ("initial-template", Text("t")),
                    (option, Text("x"))
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task InitialFunction_FailingBody_IsFoxt0003() =>
        await Assert
            .That(
                Fail(
                    (
                        "stylesheet-node",
                        Node(
                            Stylesheet(
                                "<xsl:function name=\"my:f\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:sequence select=\"error()\"/></xsl:function>",
                                "xmlns:my=\"urn:t\""
                            )
                        )
                    ),
                    ("initial-function", Name("f")),
                    ("function-params", Array("1"))
                )
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task TemplateParams_NamespacedName_IsMatchedByExpandedName() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template name=\"main\"><xsl:param name=\"my:p\" select=\"'none'\"/><xsl:value-of select=\"$my:p\"/></xsl:template>",
                        "xmlns:my=\"urn:t\""
                    ),
                    null,
                    ("initial-template", Text("main")),
                    ("template-params", Params(("Q{urn:t}p", "given")))
                )
            )
            .IsEqualTo("given");

    [Test]
    public async Task StylesheetLocation_LoadsThroughTheResolverOfTheContext()
    {
        var resolver = new InMemoryResourceResolver().Add(
            "urn:test:a.xsl",
            Encoding.UTF8.GetBytes(Stylesheet("<xsl:template match=\"/\">loaded</xsl:template>"))
        );
        using var context = new XPathEvaluationContext { ResourceResolver = Wrap(resolver) };

        var result = new XsltStylesheetRunner().Transform(
            Options(("stylesheet-location", Text("urn:test:a.xsl")), ("source-node", Node("<a/>"))),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("loaded");
    }

    [Test]
    public async Task StylesheetLocation_WithoutAResolver_IsDeniedAndFails()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(("stylesheet-location", Text("urn:test:a.xsl")), ("source-node", Node("<a/>"))),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task Options_NeitherStylesheetNorBoth_AreFoxt0002()
    {
        using var context = new XPathEvaluationContext();
        var runner = new XsltStylesheetRunner();

        await Assert
            .That(Code(() => runner.Transform(Options(("source-node", Node("<a/>"))), context)))
            .IsEqualTo("FOXT0002");
        await Assert
            .That(
                Code(() =>
                    runner.Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet(""))),
                            ("stylesheet-location", Text("x")),
                            ("source-node", Node("<a/>"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task Options_NoSourceAndNoInitialTemplate_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(Options(("stylesheet-node", Node(Stylesheet("")))), context)
                )
            )
            .IsEqualTo("FOXT0002");
    }

    private const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";

    private static XdmSequence Entry(XdmSequence result)
    {
        _ = XdmMap.TryRead(in result, out var map);
        _ = map!.TryGet(Text("output"), out var output);
        return output;
    }

    private static XdmSequence Deliver(string format, string body, string attributes = "", string source = "<a>x</a>")
    {
        using var context = new XPathEvaluationContext();
        return Entry(
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet(body, attributes))),
                    ("source-node", Node(source)),
                    ("delivery-format", Text(format))
                ),
                context
            )
        );
    }

    private static string Serialized(string output, string source = "<a>x</a>")
    {
        var value = Deliver(
            "serialized",
            $"{output}<xsl:template match=\"/\"><r><xsl:value-of select=\".\"/></r></xsl:template>",
            source: source
        );
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task DeliveryFormat_Serialized_ReturnsOneStringWithTheXmlDeclarationByDefault()
    {
        var value = Deliver("serialized", "<xsl:template match=\"/\"><r>x</r></xsl:template>");

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo(Declaration + "<r>x</r>");
    }

    private static string SerializedWith(string output, XdmSequence serializationParams)
    {
        using var context = new XPathEvaluationContext();
        var result = Entry(
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet($"{output}<xsl:template match=\"/\"><r>x</r></xsl:template>"))),
                    ("source-node", Node("<a/>")),
                    ("delivery-format", Text("serialized")),
                    ("serialization-params", serializationParams[0])
                ),
                context
            )
        );
        _ = result[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task SerializationParams_OverrideXslOutputOfTheStylesheet() =>
        await Assert
            .That(
                SerializedWith(
                    "<xsl:output omit-xml-declaration=\"no\"/>",
                    XdmMap
                        .Empty.Put(Text("omit-xml-declaration"), XdmSequence.Create(XdmItem.FromBoolean(true)))
                        .ToSequence()
                )
            )
            .IsEqualTo("<r>x</r>");

    private sealed class MyBindings : NetEvolve.Schemas.Xml.Datatypes.QNames.INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> name, out string? resolved)
        {
            resolved = name.SequenceEqual("my".AsSpan()) ? "urn:my" : null;
            return resolved is not null;
        }
    }

    // "my:x" is in urn:my, a bare "x" is in no namespace.
    private static XdmItem QName(string lexical)
    {
        var name = NetEvolve.Schemas.Xml.Datatypes.QNames.XsdQName.Parse(lexical.AsSpan(), new MyBindings()).Value;
        return XdmItem.FromQName(new XdmQName(name, lexical.Contains(':', StringComparison.Ordinal) ? "my" : null));
    }

    private static string SerializedBody(string body, string key, XdmSequence value)
    {
        using var context = new XPathEvaluationContext();
        var result = Entry(
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet(body, "xmlns:my=\"urn:my\""))),
                    ("initial-template", QName("main")),
                    ("delivery-format", Text("serialized")),
                    ("serialization-params", XdmMap.Empty.Put(Text(key), value).ToSequence()[0])
                ),
                context
            )
        );
        _ = result[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task SerializationParams_CdataSectionElementsAreMergedWithTheXslOutputDeclaration()
    {
        var text = SerializedBody(
            "<xsl:output cdata-section-elements=\"b my:b\"/><xsl:template name=\"main\"><my:a><my:b>g</my:b><my:c>u</my:c><b>r</b><c>p</c><d>k</d></my:a></xsl:template>",
            "cdata-section-elements",
            XdmSequence.Create(new[] { QName("my:c"), QName("c") })
        );

        await Assert.That(text).Contains("<![CDATA[g]]>").And.Contains("<![CDATA[u]]>");
        await Assert.That(text).Contains("<b><![CDATA[r]]></b>").And.Contains("<c><![CDATA[p]]></c>");
        await Assert.That(text).Contains("<d>k</d>");
    }

    [Test]
    public async Task SerializationParams_SuppressIndentationIsMergedWithTheXslOutputDeclaration()
    {
        var text = SerializedBody(
            "<xsl:output indent=\"yes\" suppress-indentation=\"b my:b\"/><xsl:template name=\"main\"><my:a><my:b><t>g</t></my:b><b><t>r</t></b><c><t>p</t></c><d><t>k</t></d></my:a></xsl:template>",
            "suppress-indentation",
            XdmSequence.Create(QName("c"))
        );

        await Assert.That(text).Contains("><t>g</t><").And.Contains("><t>r</t><").And.Contains("><t>p</t><");
        await Assert.That(text).DoesNotContain("><t>k</t><");
    }

    [Test]
    public async Task SerializationParams_CharacterMapIsMergedWithTheNamedCharacterMapsOfTheXslOutput()
    {
        var text = SerializedBody(
            "<xsl:output use-character-maps=\"m\"/><xsl:character-map name=\"m\"><xsl:output-character character=\"-\" string=\"(hyphen)\"/><xsl:output-character character=\"*\" string=\"(asterisk)\"/></xsl:character-map><xsl:template name=\"main\"><out>a-b*c</out></xsl:template>",
            "use-character-maps",
            XdmMap.Empty.Put(Text("*"), Seq(Text("(star)"))).ToSequence()
        );

        await Assert.That(text).Contains(">a(hyphen)b(star)c</out>");
    }

    [Test]
    public async Task SerializationParams_UsedCharacterMapsAreFollowedAndTheOwnCharactersWin()
    {
        var text = SerializedBody(
            "<xsl:output use-character-maps=\"m\"/><xsl:character-map name=\"m\" use-character-maps=\"n\"><xsl:output-character character=\"-\" string=\"(h)\"/></xsl:character-map><xsl:character-map name=\"n\"><xsl:output-character character=\"*\" string=\"(s)\"/><xsl:output-character character=\"-\" string=\"(old)\"/></xsl:character-map><xsl:template name=\"main\"><out>a-b*c</out></xsl:template>",
            "omit-xml-declaration",
            XdmSequence.Create(XdmItem.FromBoolean(true))
        );

        await Assert.That(text).IsEqualTo("<out xmlns:my=\"urn:my\">a(h)b(s)c</out>");
    }

    [Test]
    public async Task SerializationParams_UnparsableAndUnboundNamesOfTheXslOutputAreIgnored()
    {
        var text = SerializedBody(
            "<xsl:output cdata-section-elements=\"b 1x zz:q\" suppress-indentation=\"1x zz:q\"/><xsl:template name=\"main\"><a><b>g</b><c>u</c></a></xsl:template>",
            "omit-xml-declaration",
            XdmSequence.Create(XdmItem.FromBoolean(true))
        );

        await Assert.That(text).IsEqualTo("<a xmlns:my=\"urn:my\"><b><![CDATA[g]]></b><c>u</c></a>");
    }

    [Test]
    public async Task SerializationParams_NoMapIsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet("<xsl:template match=\"/\"><r/></xsl:template>"))),
                            ("source-node", Node("<a/>")),
                            ("delivery-format", Text("serialized")),
                            ("serialization-params", Text("x"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task DeliveryFormat_Serialized_OmitXmlDeclarationOfXslOutputIsApplied() =>
        await Assert.That(Serialized("<xsl:output omit-xml-declaration=\"yes\"/>")).IsEqualTo("<r>x</r>");

    [Test]
    public async Task DeliveryFormat_Serialized_MethodTextOfXslOutputWritesTheStringValue() =>
        await Assert.That(Serialized("<xsl:output method=\"text\"/>")).IsEqualTo("x");

    [Test]
    public async Task DeliveryFormat_Serialized_MethodHtmlOfXslOutputWritesHtml() =>
        await Assert.That(Serialized("<xsl:output method=\"html\"/>")).IsEqualTo("<r>x</r>");

    [Test]
    public async Task DeliveryFormat_Serialized_IndentOfXslOutputBreaksTheLines()
    {
        var text = Deliver(
            "serialized",
            "<xsl:output indent=\"yes\" omit-xml-declaration=\"yes\"/><xsl:template match=\"/\"><r><c/></r></xsl:template>"
        );
        _ = text[0].TryGetString(out var value);

        await Assert.That(value).IsEqualTo("<r>\n  <c/>\n</r>");
    }

    [Test]
    public async Task DeliveryFormat_Serialized_XslOutputDeclarationsAreMergedAndNamedOutputIsLeftToResultDocument() =>
        await Assert
            .That(
                Serialized(
                    "<xsl:output method=\"xml\"/><xsl:output name=\"other\" method=\"text\"/><xsl:output omit-xml-declaration=\"yes\"/>"
                )
            )
            .IsEqualTo("<r>x</r>");

    [Test]
    public async Task DeliveryFormat_Serialized_ItemSeparatorAndBooleanForms_AreRead() =>
        await Assert
            .That(
                Serialized(
                    "<xsl:output item-separator=\";\" indent=\"no\" omit-xml-declaration=\"true\" method=\" xml \"/>"
                )
            )
            .IsEqualTo("<r>x</r>");

    [Test]
    public async Task DeliveryFormat_Serialized_InvalidMethodOfXslOutputIsAStaticError()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet("<xsl:output method=\"bad\"/>"))),
                            ("source-node", Node("<a/>")),
                            ("delivery-format", Text("serialized"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task DeliveryFormat_Raw_ReturnsTheResultSequenceWithoutADocumentNode()
    {
        var value = Deliver("raw", "<xsl:template match=\"/\"><xsl:sequence select=\"1, 'a'\"/></xsl:template>");

        await Assert.That(value.Count).IsEqualTo(2);
        await Assert.That(value[0].TryGetInteger(out var number)).IsTrue();
        await Assert.That(number).IsEqualTo(1L);
        await Assert.That(value[1].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("a");
    }

    [Test]
    public async Task DeliveryFormat_Raw_ConstructedElementIsDeliveredAsAnElementNode()
    {
        var value = Deliver("raw", "<xsl:template match=\"/\"><r>x</r></xsl:template>");

        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].TryGetNode(out var node)).IsTrue();
        await Assert.That(node.Kind).IsEqualTo(XdmNodeKind.Element);
        await Assert.That(node.StringValue()).IsEqualTo("x");
    }

    [Test]
    public async Task DeliveryFormat_Raw_InitialTemplateAndEmptyResultAreDelivered()
    {
        using var context = new XPathEvaluationContext();
        var result = Entry(
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet("<xsl:template name=\"t\"/>"))),
                    ("initial-template", Text("t")),
                    ("delivery-format", Text("raw"))
                ),
                context
            )
        );

        await Assert.That(result.Count).IsEqualTo(0);
    }

    [Test]
    public async Task DeliveryFormat_UnknownValue_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(
                            ("stylesheet-node", Node(Stylesheet(""))),
                            ("source-node", Node("<a/>")),
                            ("delivery-format", Text("bogus"))
                        ),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task Stylesheet_ThatIsNoStylesheet_FailsWithFoxt0003()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(("stylesheet-node", Node("<a/>")), ("source-node", Node("<a/>"))),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task InitialTemplate_ThatIsNotDeclared_FailsWithFoxt0003()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(("stylesheet-node", Node(Stylesheet(""))), ("initial-template", Text("missing"))),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task Transform_ArgumentIsNoMap_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(Code(() => new XsltStylesheetRunner().Transform(Seq(Text("x")), context)))
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task InitialTemplate_AsAnEqName_RunsTheTemplateOfThatNamespace() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template name=\"p:go\" xmlns:p=\"urn:p\">ns</xsl:template>"),
                    null,
                    ("initial-template", Text("Q{urn:p}go"))
                )
            )
            .IsEqualTo("ns");

    [Test]
    public async Task InitialTemplate_WithAPrefixedName_IsFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        await Assert
            .That(
                Code(() =>
                    new XsltStylesheetRunner().Transform(
                        Options(("stylesheet-node", Node(Stylesheet(""))), ("initial-template", Text("p:go"))),
                        context
                    )
                )
            )
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task Options_OfTheWrongKind_AreFoxt0002()
    {
        using var context = new XPathEvaluationContext();
        var runner = new XsltStylesheetRunner();

        await Assert
            .That(Code(() => runner.Transform(Options(("stylesheet-location", XdmItem.FromInteger(1))), context)))
            .IsEqualTo("FOXT0002");
        await Assert
            .That(Code(() => runner.Transform(Options(("stylesheet-node", Text("x"))), context)))
            .IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task StylesheetParams_NoMap_FailsWithXpty0004() =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-node", Node(Stylesheet(""))),
                    ("source-node", Node("<a/>")),
                    ("stylesheet-params", Text("x"))
                )
            )
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task StylesheetParams_WithAStringKey_FailsWithFoxt0002() =>
        await Assert
            .That(
                Fail(
                    ("stylesheet-node", Node(Stylesheet(""))),
                    ("source-node", Node("<a/>")),
                    (
                        "stylesheet-params",
                        XdmMap.Empty.Put(Text("debug"), Seq(XdmItem.FromBoolean(true))).ToSequence()[0]
                    )
                )
            )
            .IsEqualTo("FOXT0002");

    [Test]
    public async Task XsltVersion_AsANumber_IsAccepted() =>
        await Assert
            .That(
                Run(
                    Stylesheet("<xsl:template match=\"/\">ok</xsl:template>"),
                    "<a/>",
                    ("xslt-version", XdmItem.FromInteger(3))
                )
            )
            .IsEqualTo("ok");

    private static XdmItem PrefixedQName(string text)
    {
        var name = XsdQName.Parse(text.AsSpan(), new QNameBindings()).Value;
        var colon = text.IndexOf(':', StringComparison.Ordinal);
        return XdmItem.FromQName(new XdmQName(name, colon < 0 ? null : text.Substring(0, colon)));
    }

    // The prefix q is urn:p and the prefix o is urn:other.
    private sealed class QNameBindings : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> name, out string? resolved)
        {
            resolved =
                name.SequenceEqual("q".AsSpan()) ? "urn:p"
                : name.SequenceEqual("o".AsSpan()) ? "urn:other"
                : null;
            return resolved is not null;
        }
    }

    [Test]
    public async Task StylesheetParams_WithANamespacedName_BindTheParameterOfThatExpandedName() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"q:p\" select=\"'none'\"/><xsl:template match=\"/\"><xsl:value-of select=\"$q:p\"/></xsl:template>",
                        "xmlns:q=\"urn:p\""
                    ),
                    "<a/>",
                    ("stylesheet-params", XdmMap.Empty.Put(PrefixedQName("q:p"), Seq(Text("given"))).ToSequence()[0])
                )
            )
            .IsEqualTo("given");

    [Test]
    public async Task StylesheetParams_WithANamespacedName_IgnoreAParameterOfAnotherNamespace() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"q:p\" select=\"'none'\"/><xsl:template match=\"/\"><xsl:value-of select=\"$q:p\"/></xsl:template>",
                        "xmlns:q=\"urn:p\""
                    ),
                    "<a/>",
                    ("stylesheet-params", XdmMap.Empty.Put(PrefixedQName("o:p"), Seq(Text("x"))).ToSequence()[0])
                )
            )
            .IsEqualTo("none");

    [Test]
    public async Task StylesheetParams_WithATypedParameter_KeepTheTypedValue() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"n\" as=\"xs:integer\" select=\"0\"/><xsl:template match=\"/\"><xsl:value-of select=\"$n + 1\"/></xsl:template>",
                        "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
                    ),
                    "<a/>",
                    (
                        "stylesheet-params",
                        XdmMap.Empty.Put(PrefixedQName("n"), Seq(XdmItem.FromInteger(41))).ToSequence()[0]
                    )
                )
            )
            .IsEqualTo("42");

    [Test]
    public async Task Stylesheet_WithABrokenTemplate_FailsWithFoxt0003AndNamesTheProblem()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(
                    (
                        "stylesheet-node",
                        Node(Stylesheet("<xsl:template match=\"/\"><xsl:value-of select=\"1 +\"/></xsl:template>"))
                    ),
                    ("source-node", Node("<a/>"))
                ),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task Stylesheet_WithARuntimeError_FailsWithFoxt0003()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(
                    (
                        "stylesheet-node",
                        Node(Stylesheet("<xsl:template match=\"/\"><xsl:value-of select=\"error()\"/></xsl:template>"))
                    ),
                    ("source-node", Node("<a/>"))
                ),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task StylesheetLocation_ThatIsNoStylesheetDocument_FailsWithFoxt0003()
    {
        var resolver = new InMemoryResourceResolver().Add("urn:test:b.xsl", Encoding.UTF8.GetBytes("<a/>"));
        using var context = new XPathEvaluationContext { ResourceResolver = Wrap(resolver) };

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(("stylesheet-location", Text("urn:test:b.xsl")), ("source-node", Node("<a/>"))),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task Run_WithACanceledToken_ThrowsOperationCanceledException(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var cancellation = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await cancellation.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = cancellation.Token };

        await Assert
            .That(() =>
                new XsltStylesheetRunner().Transform(Options(("stylesheet-node", Node(Stylesheet("")))), context)
            )
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Transform_NullContext_ThrowsArgumentNullException() =>
        await Assert.That(() => new XsltStylesheetRunner().Transform(Options(), null!)).Throws<ArgumentNullException>();

    [Test]
    public async Task StylesheetParams_ThatTheStylesheetDoesNotDeclare_AreIgnored() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:param name=\"p\" select=\"'dflt'\"/><xsl:template match=\"/\"><xsl:value-of select=\"$p\"/></xsl:template>"
                    ),
                    "<a/>",
                    ("stylesheet-params", XdmMap.Empty.Put(PrefixedQName("other"), Seq(Text("x"))).ToSequence()[0])
                )
            )
            .IsEqualTo("dflt");

    [Test]
    public async Task XsltOrigin_FromANullSchema_StaysNull()
    {
        NetEvolve.Schemas.Schematron.Model.SchematronSchema? schema = null;

        NetEvolve.Schemas.Schematron.Seams.XsltOrigin? origin = schema;

        await Assert.That(origin).IsNull();
    }

    [Test]
    public async Task GlobalContextItem_IsTheContextOfGlobalVariables_WithoutASourceNode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:variable name=\"v\" select=\"string(/a/b)\"/><xsl:template name=\"go\"><xsl:value-of select=\"$v\"/></xsl:template>"
                    ),
                    null,
                    ("global-context-item", Node("<a><b>ctx</b></a>")),
                    ("initial-template", Text("go"))
                )
            )
            .IsEqualTo("ctx");

    [Test]
    public async Task GlobalContextItem_WithAnElementSourceNode_DefaultsToTheDocumentNodeOfThatTree()
    {
        var document = XmlDocumentLoader.Load("<dummy/>".AsSpan()).Document;
        var element = XdmItem.FromNode(new XPathNode(document.FirstChild));

        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:variable name=\"v\" select=\".\"/><xsl:template match=\".\"><xsl:value-of select=\"($v instance of document-node()) and not(. instance of document-node())\"/></xsl:template>"
                    ),
                    null,
                    ("source-node", element)
                )
            )
            .IsEqualTo("true");
    }

    [Test]
    public async Task GlobalContextItem_WithXsltVersion2_IsIgnored()
    {
        var document = XmlDocumentLoader.Load("<dummy/>".AsSpan()).Document;
        var element = XdmItem.FromNode(new XPathNode(document.FirstChild));

        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:variable name=\"v\" select=\".\"/><xsl:template match=\".\"><xsl:value-of select=\"$v instance of document-node()\"/></xsl:template>"
                    ),
                    null,
                    ("source-node", element),
                    ("global-context-item", element),
                    ("xslt-version", XdmItem.FromDecimal(XsdDecimal.Parse("2.0").Value))
                )
            )
            .IsEqualTo("true");
    }

    [Test]
    [Arguments(2L, "false")]
    [Arguments(3L, "true")]
    public async Task GlobalContextItem_WithAnIntegerXsltVersion_IsIgnoredBelowThree(long version, string expected)
    {
        var document = XmlDocumentLoader.Load("<dummy/>".AsSpan()).Document;
        var element = XdmItem.FromNode(new XPathNode(document.FirstChild));

        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:variable name=\"v\" select=\".\"/><xsl:template match=\".\"><xsl:value-of select=\"$v instance of element()\"/></xsl:template>"
                    ),
                    null,
                    ("source-node", element),
                    ("global-context-item", element),
                    ("xslt-version", XdmItem.FromInteger(version))
                )
            )
            .IsEqualTo(expected);
    }

    [Test]
    public async Task GlobalContextItem_WithXsltVersion3_IsHonored()
    {
        var document = XmlDocumentLoader.Load("<dummy/>".AsSpan()).Document;
        var element = XdmItem.FromNode(new XPathNode(document.FirstChild));

        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:variable name=\"v\" select=\".\"/><xsl:template match=\".\"><xsl:value-of select=\"$v instance of element()\"/></xsl:template>"
                    ),
                    null,
                    ("source-node", element),
                    ("global-context-item", element),
                    ("xslt-version", XdmItem.FromDecimal(XsdDecimal.Parse("3.0").Value))
                )
            )
            .IsEqualTo("true");
    }

    [Test]
    public async Task GlobalContextItem_NotANode_FailsWithFoxt0002()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet(""))),
                    ("global-context-item", Text("x")),
                    ("initial-template", Text("go"))
                ),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0002");
    }

    [Test]
    public async Task GlobalContextItem_ThatTheSourceDoesNotMatch_FailsWithFoxt0003()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-node", Node(Stylesheet("<xsl:global-context-item as=\"element(b)\"/>"))),
                    ("source-node", Node("<a/>"))
                ),
                context
            )
        );

        await Assert.That(code).IsEqualTo("FOXT0003");
    }

    [Test]
    public async Task StylesheetLocation_IncludesAModuleThroughTheSameResolver()
    {
        var resolver = new InMemoryResourceResolver()
            .Add("urn:test:main.xsl", Encoding.UTF8.GetBytes(Stylesheet("<xsl:include href=\"urn:test:inc.xsl\"/>")))
            .Add(
                "urn:test:inc.xsl",
                Encoding.UTF8.GetBytes(Stylesheet("<xsl:template match=\"/\">included</xsl:template>"))
            );
        using var context = new XPathEvaluationContext { ResourceResolver = Wrap(resolver) };

        var result = new XsltStylesheetRunner().Transform(
            Options(("stylesheet-location", Text("urn:test:main.xsl")), ("source-node", Node("<a/>"))),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("included");
    }

    [Test]
    public async Task StylesheetLocation_IncludeOfAMissingModule_FailsWithXtse0165()
    {
        var resolver = new InMemoryResourceResolver().Add(
            "urn:test:main.xsl",
            Encoding.UTF8.GetBytes(Stylesheet("<xsl:include href=\"urn:test:none.xsl\"/>"))
        );
        using var context = new XPathEvaluationContext { ResourceResolver = Wrap(resolver) };

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(("stylesheet-location", Text("urn:test:main.xsl")), ("source-node", Node("<a/>"))),
                context
            )
        );

        await Assert.That(code).IsEqualTo("XTSE0165");
    }

    private const string BaseOfIncludedModule =
        "<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
        + "<xsl:template name=\"main\"><x><xsl:value-of select=\"static-base-uri()\"/></x></xsl:template></xsl:stylesheet>";

    [Test]
    public async Task StylesheetText_WithABaseUri_IncludesARelativeModuleAndKnowsItsBaseUri()
    {
        var resolver = new InMemoryResourceResolver().Add(
            "urn:test:dir/inc.xsl",
            Encoding.UTF8.GetBytes(BaseOfIncludedModule)
        );
        using var context = new XPathEvaluationContext { ResourceResolver = Wrap(resolver) };

        var result = new XsltStylesheetRunner().Transform(
            Options(
                ("stylesheet-text", Text(Stylesheet("<xsl:include href=\"inc.xsl\"/>"))),
                ("stylesheet-base-uri", Text("urn:test:dir/main.xsl")),
                ("initial-template", Text("main"))
            ),
            context
        );

        await Assert.That(Output(result)).IsEqualTo("urn:test:dir/inc.xsl");
    }

    [Test]
    public async Task StylesheetText_WithARelativeIncludeAndNoBaseUri_FailsWithXtse0165()
    {
        using var context = new XPathEvaluationContext();

        var code = Code(() =>
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-text", Text(Stylesheet("<xsl:include href=\"inc.xsl\"/>"))),
                    ("initial-template", Text("main"))
                ),
                context
            )
        );

        await Assert.That(code).IsEqualTo("XTSE0165");
    }

    [Test]
    public async Task Template_WithAMessage_RunsAndDropsTheMessage() =>
        await Assert
            .That(Run(Stylesheet("<xsl:template match=\"/\"><xsl:message>hi</xsl:message>done</xsl:template>"), "<a/>"))
            .IsEqualTo("done");

    private const string TwoResults =
        "<xsl:template match=\"/\">main<xsl:result-document href=\"HREF\"><s>one</s></xsl:result-document>"
        + "<xsl:result-document href=\"two.xml\"><s>two</s></xsl:result-document></xsl:template>";

    private static string Results(string href) => TwoResults.Replace("HREF", href, StringComparison.Ordinal);

    private static XdmMap RunMap(string stylesheet, params (string Key, XdmItem Value)[] more)
    {
        var entries = new System.Collections.Generic.List<(string, XdmItem)>
        {
            ("stylesheet-node", Node(stylesheet)),
            ("source-node", Node("<a/>")),
        };
        entries.AddRange(more);
        using var context = new XPathEvaluationContext();
        var result = new XsltStylesheetRunner().Transform(Options([.. entries]), context);
        _ = XdmMap.TryRead(in result, out var map);
        return map!;
    }

    [Test]
    public async Task ResultDocument_WithABaseOutputUri_IsAKeyOfTheResultMap()
    {
        var map = RunMap(Stylesheet(Results("one.xml")), ("base-output-uri", Text("urn:test:out/")));

        _ = map.TryGet(Text("urn:test:out/one.xml"), out var one);
        _ = map.TryGet(Text("urn:test:out/two.xml"), out var two);
        _ = one[0].TryGetNode(out var oneNode);
        _ = two[0].TryGetNode(out var twoNode);
        // F&O 3.1, 16.6: with base-output-uri the principal result is keyed by that URI, not by "output".
        _ = map.TryGet(Text("urn:test:out/"), out var principal);
        _ = principal[0].TryGetNode(out var principalNode);
        await Assert
            .That(oneNode.StringValue() + twoNode.StringValue() + principalNode.StringValue())
            .IsEqualTo("onetwomain");
        await Assert.That(map.TryGet(Text("output"), out _)).IsFalse();
    }

    // The options base-output-uri and stylesheet-base-uri are xs:anyURI in F&O 3.1 (16.6), so a resolve-uri result must be accepted.
    private static XdmItem AnyUri(string value)
    {
        using var context = new XPathEvaluationContext();
        return XPathExpression.Compile($"xs:anyURI('{value}')").Evaluate(context)[0];
    }

    [Test]
    public async Task ResultDocument_WithAnAnyUriBaseOutputUri_IsAKeyOfTheResultMap()
    {
        var map = RunMap(Stylesheet(Results("one.xml")), ("base-output-uri", AnyUri("urn:test:out/")));

        await Assert.That(map.TryGet(Text("urn:test:out/one.xml"), out _)).IsTrue();
    }

    [Test]
    public async Task StylesheetText_WithAnAnyUriStylesheetBaseUri_Runs()
    {
        using var context = new XPathEvaluationContext();
        var result = Output(
            new XsltStylesheetRunner().Transform(
                Options(
                    ("stylesheet-text", Text(Stylesheet("<xsl:template match=\"/\">ok</xsl:template>"))),
                    ("stylesheet-base-uri", AnyUri("urn:test:base/")),
                    ("source-node", Node("<a/>"))
                ),
                context
            )
        );

        await Assert.That(result).IsEqualTo("ok");
    }

    [Test]
    public async Task ResultDocument_WithSerializedDelivery_IsAString()
    {
        var map = RunMap(
            Stylesheet(Results("one.xml")),
            ("base-output-uri", Text("urn:test:out/")),
            ("delivery-format", Text("serialized"))
        );

        _ = map.TryGet(Text("urn:test:out/one.xml"), out var one);
        _ = one[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo("<?xml version=\"1.0\" encoding=\"UTF-8\"?><s>one</s>");
    }

    [Test]
    public async Task ResultDocument_WithAnAbsoluteHrefAndNoBase_UsesTheHref()
    {
        var map = RunMap(
            Stylesheet(Results("urn:test:abs.xml").Replace("two.xml", "urn:test:two.xml", StringComparison.Ordinal))
        );

        await Assert.That(map.TryGet(Text("urn:test:abs.xml"), out _)).IsTrue();
    }

    [Test]
    public async Task ResultDocument_WithARelativeHrefAndNoBase_IsFoxt0002() =>
        await Assert.That(Code(() => RunMapSequence(Stylesheet(Results("one.xml"))))).IsEqualTo("FOXT0002");

    [Test]
    public async Task ResultDocument_WithTheSameUriTwice_FailsWithFoxt0003() =>
        await Assert
            .That(
                Code(() => RunMapSequence(Stylesheet(Results("two.xml")), ("base-output-uri", Text("urn:test:out/"))))
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task ResultDocument_WithAHrefTemplate_EvaluatesTheTemplate()
    {
        var map = RunMap(
            Stylesheet(
                "<xsl:template match=\"/\"><xsl:result-document href=\"{name(/*)}.xml\"><s/></xsl:result-document></xsl:template>"
            ),
            ("base-output-uri", Text("urn:test:out/"))
        );

        await Assert.That(map.TryGet(Text("urn:test:out/a.xml"), out _)).IsTrue();
    }

    [Test]
    public async Task ResultDocument_WithAFailingHrefTemplate_FailsWithFoxt0003() =>
        await Assert
            .That(
                Code(() =>
                    RunMapSequence(
                        Stylesheet(
                            "<xsl:template match=\"/\"><xsl:result-document href=\"{error()}\"><s/></xsl:result-document></xsl:template>"
                        ),
                        ("base-output-uri", Text("urn:test:out/"))
                    )
                )
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task ResultDocument_WithAFailingBody_FailsWithFoxt0003() =>
        await Assert
            .That(
                Code(() =>
                    RunMapSequence(
                        Stylesheet(
                            "<xsl:template match=\"/\"><xsl:result-document href=\"urn:test:x\"><xsl:value-of select=\"error()\"/></xsl:result-document></xsl:template>"
                        )
                    )
                )
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task ResultDocument_WithAValidationAttribute_FailsWithFoxt0003() =>
        await Assert
            .That(
                Code(() =>
                    RunMapSequence(
                        Stylesheet(
                            "<xsl:template match=\"/\"><xsl:result-document href=\"urn:test:x\" validation=\"strict\"><s/></xsl:result-document></xsl:template>"
                        )
                    )
                )
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task ResultDocument_AsADeclaration_FailsWithFoxt0003() =>
        await Assert
            .That(
                Code(() =>
                    RunMapSequence(
                        Stylesheet(
                            "<xsl:result-document href=\"urn:test:x\"><s/></xsl:result-document><xsl:template match=\"/\">x</xsl:template>"
                        )
                    )
                )
            )
            .IsEqualTo("FOXT0003");

    [Test]
    public async Task ResultDocumentRegistry_KnowsTheInstructionAndDelegatesTheRest()
    {
        var registry = new NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument.XsltResultDocumentRegistry(
            NetEvolve.Schemas.Schematron.Xslt.Registry.XsltRegistryCatalog.Shared.Default
        );
        var resultDocument = new XPathQName("http://www.w3.org/1999/XSL/Transform", "result-document");
        var message = new XPathQName("http://www.w3.org/1999/XSL/Transform", "message");

        await Assert.That(registry.TryGet(in resultDocument, out _)).IsTrue();
        await Assert.That(registry.TryGet(in message, out _)).IsTrue();
        await Assert.That(registry.IsAvailable(in resultDocument)).IsTrue();
        await Assert.That(registry.IsAvailable(in message)).IsTrue();
        await Assert
            .That(
                registry.Classify(in resultDocument, NetEvolve.Schemas.Schematron.Seams.XsltPosition.Instruction, out _)
            )
            .IsEqualTo(NetEvolve.Schemas.Schematron.Seams.XsltElementClass.Registered);
        await Assert
            .That(registry.Classify(in message, NetEvolve.Schemas.Schematron.Seams.XsltPosition.Instruction, out _))
            .IsEqualTo(NetEvolve.Schemas.Schematron.Seams.XsltElementClass.Registered);
    }

    private static string SerializedResult(string body, string key, string attributes = "")
    {
        var map = RunMap(
            Stylesheet(body, attributes),
            ("delivery-format", Text("serialized")),
            ("base-output-uri", Text("urn:test:out/"))
        );
        _ = map.TryGet(Text(key), out var value);
        _ = value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    public async Task ResultDocument_Serialized_OmitXmlDeclarationOfTheInstructionIsApplied() =>
        await Assert
            .That(
                SerializedResult(
                    "<xsl:template match=\"/\"><xsl:result-document href=\"o\" omit-xml-declaration=\"yes\"><out>1</out></xsl:result-document></xsl:template>",
                    "urn:test:out/o"
                )
            )
            .IsEqualTo("<out>1</out>");

    [Test]
    public async Task ResultDocument_WithAnEmptyPrincipalResult_LeavesThePrincipalKeyOut()
    {
        var map = RunMap(
            Stylesheet(
                "<xsl:template match=\"/\"><xsl:result-document href=\"o\"><out/></xsl:result-document></xsl:template>"
            ),
            ("delivery-format", Text("serialized")),
            ("base-output-uri", Text("urn:test:out/"))
        );

        // Only the secondary result is a key; QT3 fn-transform-43 parses every value of the map as XML.
        await Assert.That(map.Entries().Length).IsEqualTo(1);
        await Assert.That(map.TryGet(Text("urn:test:out/o"), out _)).IsTrue();
    }

    [Test]
    public async Task EmptyPrincipalResult_WithoutResultDocuments_KeepsThePrincipalKey()
    {
        var map = RunMap(Stylesheet("<xsl:template match=\"/\"/>"));

        await Assert.That(map.TryGet(Text("output"), out _)).IsTrue();
    }

    [Test]
    public async Task ResultDocument_Serialized_MethodOfTheInstructionIsApplied() =>
        await Assert
            .That(
                SerializedResult(
                    "<xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"text\"><out>1</out></xsl:result-document></xsl:template>",
                    "urn:test:out/o"
                )
            )
            .IsEqualTo("1");

    [Test]
    public async Task ResultDocument_Serialized_AttributeValueTemplateOfTheInstructionIsEvaluated() =>
        await Assert
            .That(
                SerializedResult(
                    "<xsl:template match=\"/\"><xsl:result-document href=\"o\" omit-xml-declaration=\"{'yes'}\"><out>1</out></xsl:result-document></xsl:template>",
                    "urn:test:out/o"
                )
            )
            .IsEqualTo("<out>1</out>");

    [Test]
    public async Task ResultDocument_Serialized_WithoutAttributesKeepsTheOutputDeclaration() =>
        await Assert
            .That(
                SerializedResult(
                    "<xsl:output omit-xml-declaration=\"yes\"/><xsl:template match=\"/\"><xsl:result-document href=\"o\"><out>1</out></xsl:result-document></xsl:template>",
                    "urn:test:out/o"
                )
            )
            .IsEqualTo("<out>1</out>");

    [Test]
    public async Task ResultDocument_Serialized_InvalidMethodIsAnError() =>
        _ = await Assert
            .That(() =>
                SerializedResult(
                    "<xsl:template match=\"/\"><xsl:result-document href=\"o\" method=\"bogus\"><out>1</out></xsl:result-document></xsl:template>",
                    "urn:test:out/o"
                )
            )
            .Throws<NetEvolve.Schemas.XPath.Errors.XPathException>();

    [Test]
    public async Task DefaultMode_SelectsTheTemplateRulesOfThatModeAsInitialMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\" mode=\"#unnamed\">WRONG</xsl:template><xsl:template match=\"/\" mode=\"x\">RIGHT</xsl:template>",
                        "default-mode=\"x\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("RIGHT");

    [Test]
    public async Task DefaultMode_AppliesToApplyTemplatesWithoutAMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\"><xsl:apply-templates select=\"*\"/></xsl:template>"
                            + "<xsl:template match=\"a\" mode=\"x\">RIGHT</xsl:template><xsl:template match=\"a\" mode=\"#unnamed\">WRONG</xsl:template>",
                        "default-mode=\"x\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("RIGHT");

    [Test]
    public async Task DefaultMode_UnnamedKeepsTheUnnamedMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\">UNNAMED</xsl:template><xsl:template match=\"/\" mode=\"x\">X</xsl:template>",
                        "default-mode=\"#unnamed\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("UNNAMED");

    [Test]
    public async Task DefaultMode_InitialModeOptionWins() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\" mode=\"x\">X</xsl:template><xsl:template match=\"/\" mode=\"y\">Y</xsl:template>",
                        "default-mode=\"x\""
                    ),
                    "<a/>",
                    ("initial-mode", Text("y"))
                )
            )
            .IsEqualTo("Y");

    private static string ResultDocumentBody(string attributes) =>
        ResultDocumentTemplate.Replace("ATTRS", attributes, StringComparison.Ordinal);

    private const string ResultDocumentTemplate =
        "<xsl:template match=\"/\"><xsl:result-document href=\"o\" ATTRS><out>1</out></xsl:result-document></xsl:template>";

    [Test]
    public async Task ResultDocument_Serialized_FlagsAndItemSeparatorAreRead() =>
        await Assert
            .That(
                SerializedResult(
                    ResultDocumentBody("indent=\"no\" omit-xml-declaration=\"false\" item-separator=\"|\""),
                    "urn:test:out/o"
                )
            )
            .Contains("<out>1</out>");

    [Test]
    public async Task ResultDocument_Serialized_InvalidFlagIsAnError() =>
        _ = await Assert
            .That(() => SerializedResult(ResultDocumentBody("indent=\"{'maybe'}\""), "urn:test:out/o"))
            .Throws<XPathException>();

    [Test]
    public async Task ResultDocument_Serialized_SerializationParamsOverrideTheInstruction()
    {
        var parameters = XdmMap.Empty.Put(Text("omit-xml-declaration"), Seq(XdmItem.FromBoolean(true))).ToSequence();
        var map = RunMap(
            Stylesheet(ResultDocumentBody("omit-xml-declaration=\"no\"")),
            ("delivery-format", Text("serialized")),
            ("base-output-uri", Text("urn:test:out/")),
            ("serialization-params", parameters[0])
        );
        _ = map.TryGet(Text("urn:test:out/o"), out var value);
        _ = value[0].TryGetString(out var text);

        await Assert.That(text).IsEqualTo("<out>1</out>");
    }

    [Test]
    public async Task DefaultMode_ExpandedNameIsUsed() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\">RIGHT</xsl:template><xsl:template match=\"/\" mode=\"#unnamed\">WRONG</xsl:template>",
                        "default-mode=\"Q{urn:x}m\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("RIGHT");

    [Test]
    public async Task DefaultMode_InvalidNameKeepsTheUnnamedMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\">UNNAMED</xsl:template><xsl:template match=\"/\" mode=\"x\">X</xsl:template>",
                        "default-mode=\"1 bad\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("UNNAMED");

    [Test]
    public async Task DefaultMode_TemplateWithoutModeJoinsTheDefaultMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\">RIGHT</xsl:template><xsl:template match=\"/\" mode=\"#unnamed\">WRONG</xsl:template>",
                        "default-mode=\"x\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("RIGHT");

    [Test]
    public async Task DefaultMode_DefaultTokenResolvesToTheDefaultMode() =>
        await Assert
            .That(
                Run(
                    Stylesheet(
                        "<xsl:template match=\"/\" mode=\"#default\">RIGHT</xsl:template><xsl:template match=\"/\" mode=\"#unnamed\">WRONG</xsl:template>",
                        "default-mode=\"x\""
                    ),
                    "<a/>"
                )
            )
            .IsEqualTo("RIGHT");

    private static XdmSequence RunMapSequence(string stylesheet, params (string Key, XdmItem Value)[] more)
    {
        var entries = new System.Collections.Generic.List<(string, XdmItem)>
        {
            ("stylesheet-node", Node(stylesheet)),
            ("source-node", Node("<a/>")),
        };
        entries.AddRange(more);
        using var context = new XPathEvaluationContext();
        return new XsltStylesheetRunner().Transform(Options([.. entries]), context);
    }

    private static IXPathResourceResolver Wrap(NetEvolve.Schemas.Resources.IResourceResolver resolver) =>
        resolver as IXPathResourceResolver ?? new Adapter(resolver);

    private sealed class Adapter(NetEvolve.Schemas.Resources.IResourceResolver inner) : IXPathResourceResolver
    {
        public NetEvolve.Schemas.Resources.ResourceResult Resolve(
            in NetEvolve.Schemas.Resources.ResourceRequest request,
            System.Threading.CancellationToken cancellationToken
        ) => inner.Resolve(in request, cancellationToken);
    }
}
