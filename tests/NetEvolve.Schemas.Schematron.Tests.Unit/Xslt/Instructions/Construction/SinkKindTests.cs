namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The construction instructions in every kind of sink (design #150 EP-8): a tree sink builds in place, an item sink builds a
/// temporary tree and returns its node, and a text sink, which has no tree, gets a coded problem and never an exception.
/// </summary>
public class SinkKindTests
{
    private static async Task AssertUnsupportedInTextAsync(string fragment)
    {
        var harness = new ConstructionHarness(fragment);
        using var text = new TextSink(100);

        var status = harness.Execute(text);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.ProblemText()).IsEqualTo("problem:NES3204");
    }

    [Test]
    [Arguments("<out/>")]
    [Arguments("<xsl:element name=\"e\"/>")]
    [Arguments("<xsl:comment>c</xsl:comment>")]
    [Arguments("<xsl:processing-instruction name=\"p\"/>")]
    [Arguments("<xsl:document><a/></xsl:document>")]
    [Arguments("<xsl:attribute name=\"a\"/>")]
    [Arguments("<xsl:namespace name=\"p\" select=\"'urn:p'\"/>")]
    public async Task Construction_IntoATextSink_IsTheUnsupportedConstructError(string fragment) =>
        await AssertUnsupportedInTextAsync(fragment);

    [Test]
    [Arguments("<out/>")]
    [Arguments("<xsl:comment>c</xsl:comment>")]
    [Arguments("<xsl:document><a/></xsl:document>")]
    [Arguments("<xsl:copy-of select=\"$n\"/>")]
    public async Task Construction_IntoASinkWhoseBeginTreeFails_IsTheUnsupportedConstructError_NotAnException(
        string fragment
    )
    {
        var source = ConstructionSheet.Source("<s/>");
        var harness = new ConstructionHarness(fragment, variables: ["n"]);
        harness.Bind("n", XdmSequence.Create(XdmItem.FromNode(source)));
        var sink = new RecordingSink();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.ProblemText()).IsEqualTo("problem:NES3204");
    }

    [Test]
    public async Task CopyOf_IntoATextSink_AppendsTheStringValueOfTheNodes()
    {
        var source = ConstructionSheet.Source("<s>t<u>v</u></s>");
        var harness = new ConstructionHarness("<xsl:copy-of select=\"($n, 1)\"/>", variables: ["n"]);
        harness.Bind("n", XdmSequence.Create(XdmItem.FromNode(source)));
        using var text = new TextSink(100);

        var status = harness.Execute(text);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(text.ToString()).IsEqualTo("tv1");
    }

    [Test]
    [Arguments("<xsl:message><out>t<in>u</in></out></xsl:message>", "tu")]
    [Arguments(
        "<xsl:message><xsl:element name=\"e\"><xsl:attribute name=\"a\">x</xsl:attribute>v</xsl:element></xsl:message>",
        "v"
    )]
    [Arguments("<xsl:message>a<xsl:comment>c</xsl:comment>b</xsl:message>", "ab")]
    [Arguments(
        "<xsl:message>a<xsl:processing-instruction name=\"p\">d</xsl:processing-instruction>b</xsl:message>",
        "ab"
    )]
    [Arguments("<xsl:message><xsl:document><a>t</a></xsl:document></xsl:message>", "t")]
    [Arguments("<xsl:message select=\"'s'\"><out>t</out></xsl:message>", "st")]
    [Arguments("<xsl:message><xsl:value-of><out>t</out></xsl:value-of></xsl:message>", "t")]
    public async Task Construction_InTheContentOfAMessage_IsBuiltAsATree_AndTheMessageIsItsStringValue(
        string fragment,
        string expected
    )
    {
        ArgumentNullException.ThrowIfNull(fragment);
        var harness = new ConstructionHarness(fragment);
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;

        var status = harness.Execute(new RecordingSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(messages.Texts.Count).IsEqualTo(1);
        await Assert.That(messages.Texts[0]).IsEqualTo(expected);
    }

    [Test]
    public async Task Construction_InTheContentOfAMessage_ByCopyOfAnElement_IsBuiltAsATree()
    {
        var harness = new ConstructionHarness("<xsl:message><xsl:copy>v</xsl:copy></xsl:message>");
        harness.Focus(ConstructionSheet.Source("<s/>"));
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;

        var status = harness.Execute(new RecordingSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(messages.Texts[0]).IsEqualTo("v");
    }

    [Test]
    public async Task Construction_InTheContentOfAMessage_LongerThanTheLimit_IsTheCodedLimitError()
    {
        var harness = new ConstructionHarness("<xsl:message><out>abcdef</out></xsl:message>");
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;
        harness.Frame.MaxMessageLength = 4;

        var status = harness.Execute(new RecordingSink());

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(messages.Texts.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("<xsl:message select=\"1 idiv 0\"><out/></xsl:message>")]
    [Arguments("<xsl:message><out><xsl:value-of select=\"1 idiv 0\"/></out></xsl:message>")]
    [Arguments("<xsl:message><out/><xsl:attribute name=\"a\">v</xsl:attribute></xsl:message>")]
    [Arguments("<xsl:message select=\"1 idiv 0\"/>")]
    [Arguments("<xsl:message><xsl:value-of select=\"1 idiv 0\"/></xsl:message>")]
    public async Task Message_WithAFailingContent_IsAProblemAndSendsNoMessage(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        var harness = new ConstructionHarness(fragment);
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;

        var status = harness.Execute(new RecordingSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(messages.Texts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Message_OfPlainText_LongerThanTheLimit_IsTheCodedLimitError()
    {
        var harness = new ConstructionHarness("<xsl:message>abcdef</xsl:message>");
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;
        harness.Frame.MaxMessageLength = 4;

        var status = harness.Execute(new RecordingSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(messages.Texts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Construction_InTheContentOfAMessage_WithTerminate_SendsTheMessageThenFails()
    {
        var harness = new ConstructionHarness("<xsl:message terminate=\"yes\"><out>t</out></xsl:message>");
        var messages = new RecordingMessages();
        harness.Frame.Messages = messages;

        var status = harness.Execute(new RecordingSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.ProblemText()).IsEqualTo("problem:NES3301/XTMM9000");
        await Assert.That(messages.Texts[0]).IsEqualTo("t");
    }

    [Test]
    public async Task Construction_InTheContentOfAValueOf_IsTheStringValueOfTheNode()
    {
        var harness = new ConstructionHarness("<xsl:value-of><out>t<in>u</in></out></xsl:value-of>");

        await Assert.That(harness.Tree()).IsEqualTo("tu");
    }

    [Test]
    public async Task Construction_InAnItemSequence_BuildsNestedElements()
    {
        var harness = new ConstructionHarness("<out><in><xsl:comment>c</xsl:comment></in></out>");

        await Assert.That(harness.Items()).IsEqualTo("<out><in><!--c--></in></out>");
    }

    [Test]
    [Arguments("<xsl:attribute name=\"a\">v</xsl:attribute>", "a='v'")]
    [Arguments("<xsl:namespace name=\"p\" select=\"'urn:p'\"/>", "xmlns:p='urn:p'")]
    [Arguments("<xsl:copy-of select=\"$n\"/>", "k='1'|xmlns:q='urn:q'")]
    public async Task AttributeOrNamespace_InAnItemSequence_IsReturnedAsAParentlessNode(
        string fragment,
        string expected
    )
    {
        var source = ConstructionSheet.Source("<s k=\"1\" xmlns:q=\"urn:q\"/>");
        var harness = new ConstructionHarness(fragment, variables: ["n"]);
        harness.Bind(
            "n",
            XdmSequence.Create([
                XdmItem.FromNode(new XPathNode(source.Node.FirstAttribute)),
                XdmItem.FromNode(new XPathNode(source.Node.FirstNamespace)),
            ])
        );

        await Assert.That(harness.Items()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<out a=\"1\"/>", XmlNodeKind.Element)]
    [Arguments("<xsl:comment>c</xsl:comment>", XmlNodeKind.Comment)]
    [Arguments(
        "<xsl:processing-instruction name=\"p\">d</xsl:processing-instruction>",
        XmlNodeKind.ProcessingInstruction
    )]
    [Arguments("<xsl:attribute name=\"a\">v</xsl:attribute>", XmlNodeKind.Attribute)]
    [Arguments("<xsl:namespace name=\"p\" select=\"'urn:p'\"/>", XmlNodeKind.Namespace)]
    public async Task ConstructedNode_InAnItemSequence_IsItsOwnRoot(string fragment, XmlNodeKind kind)
    {
        var harness = new ConstructionHarness(fragment);
        var sink = new ItemSequenceSink(SinkTestSupport.NewTable());

        var status = harness.Execute(sink);
        _ = sink.Result[0].TryGetNode(out var node);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(node.Node.Kind).IsEqualTo(kind);
        await Assert.That(node.Node.Parent.IsEmpty).IsTrue();
        await Assert.That(node.Node == node.Node.Tree!.Document).IsTrue();
    }

    [Test]
    public async Task ElementWithNamespaceNodes_InAnItemSequence_OwnsItsNamespaceFixup()
    {
        var harness = new ConstructionHarness("<p:out xmlns:p=\"urn:p\" q:a=\"1\" xmlns:q=\"urn:q\"/>");

        await Assert.That(harness.Items()).IsEqualTo("<p:out xmlns:p='urn:p' xmlns:q='urn:q' q:a='1'/>");
    }

    [Test]
    public async Task Element_InAnItemSequenceInsideAnElement_KeepsTheNamespacesOfTheParent()
    {
        var harness = new ConstructionHarness("<p:out xmlns:p=\"urn:p\"><p:in p:a=\"1\"/></p:out>");

        await Assert.That(harness.Items()).IsEqualTo("<p:out xmlns:p='urn:p'><p:in p:a='1'/></p:out>");
    }
}
