namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.DirectOther;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct.DirectTestSupport;

/// <summary>Direct comment, processing instruction, and CDATA section constructors (XQuery 1.0, sections 3.7.1.4 to 3.7.1.6).</summary>
public class DirectOtherConstructorTests
{
    // As the whole query body and as an expression operand.
    [Test]
    [Arguments("<!-- note -->", "<!-- note -->")]
    [Arguments("<!---->", "<!---->")]
    [Arguments("<!--a-b-c-->", "<!--a-b-c-->")]
    [Arguments("<!-- <a/> {1} &amp; -->", "<!-- <a/> {1} &amp; -->")]
    [Arguments("<?target content?>", "<?target content?>")]
    [Arguments("<?target?>", "<?target ?>")]
    [Arguments("<?target   spaced  ?>", "<?target spaced  ?>")]
    [Arguments("<?t-1.x a?b>c?>", "<?t-1.x a?b>c?>")]
    [Arguments("<?t {1} &amp;?>", "<?t {1} &amp;?>")]
    [Arguments("<?Xm x?>", "<?Xm x?>")]
    [Arguments("(<!--a-->, <?t b?>, <!--c-->)", "<!--a--> <?t b?> <!--c-->")]
    [Arguments("for $i in 1 to 2 return <!--x-->", "<!--x--> <!--x-->")]
    [Arguments("if (true()) then <!--y--> else <?t?>", "<!--y-->")]
    [Arguments("count(<!--a-->) + count(<?t?>)", "2")]
    [Arguments("string(<!--a b-->)", "a b")]
    [Arguments("string(<?t  a b?>)", "a b")]
    [Arguments("name(<?tgt x?>)", "tgt")]
    [Arguments("<!-- a --> is <!-- a -->", "false")]
    [Arguments("<!--a--> instance of comment()", "true")]
    [Arguments("<?t?> instance of processing-instruction()", "true")]
    public async Task CommentAndProcessingInstruction_AsQueryBodyOrOperand_AreBuilt(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a><!--c--></a>", "<a><!--c--></a>")]
    [Arguments("<a><?t d?></a>", "<a><?t d?></a>")]
    [Arguments("<a>x<!--c-->y<?t d?>z</a>", "<a>[x]<!--c-->[y]<?t d?>[z]</a>")]
    [Arguments("<a><b><!--c--></b><!--d--></a>", "<a><b><!--c--></b><!--d--></a>")]
    [Arguments("<a>{1}<!--c-->{2}</a>", "<a>[1]<!--c-->[2]</a>")]
    [Arguments("<a><!-- {1} --></a>", "<a><!-- {1} --></a>")]
    [Arguments("<a><!--a--><!--b--></a>", "<a><!--a--><!--b--></a>")]
    [Arguments("count(<a><!--c--><?t?></a>/node())", "2")]
    [Arguments("<a x=\"1\"><!--c--></a>", "<a x=\"1\"><!--c--></a>")]
    public async Task CommentAndProcessingInstruction_InElementContent_BecomeChildren(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    // A literal line end is one #xA (A.2.3); a character or entity reference is not decoded in these constructors.
    [Test]
    [Arguments("string(<!--a\r\nb-->)", "a\nb")]
    [Arguments("string(<!--a\rb-->)", "a\nb")]
    [Arguments("string(<?t a\r\nb?>)", "a\nb")]
    [Arguments("string(<!--&#65;-->)", "&#65;")]
    public async Task LineEnds_AreNormalized_AndReferencesAreLiteral(string query, string expected) =>
        await Assert.That(Eval(query).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a><![CDATA[x]]></a>", "<a>[x]</a>")]
    [Arguments("<a><![CDATA[]]></a>", "<a></a>")]
    [Arguments("<a><![CDATA[<b/> & {1} ]] > ]]></a>", "<a>[<b/> & {1} ]] > ]</a>")]
    [Arguments("<a><![CDATA[a]]><![CDATA[b]]></a>", "<a>[ab]</a>")]
    [Arguments("<a>x<![CDATA[y]]>z</a>", "<a>[xyz]</a>")]
    [Arguments("<a>x&amp;<![CDATA[<]]>&gt;y</a>", "<a>[x&<>y]</a>")]
    [Arguments("<a>{{<![CDATA[}}]]>}}</a>", "<a>[{}}}]</a>")]
    [Arguments("<a><![CDATA[x\r\ny]]></a>", "<a>[x\ny]</a>")]
    [Arguments("<a><b/><![CDATA[x]]><c/></a>", "<a><b></b>[x]<c></c></a>")]
    [Arguments("<a><![CDATA[x]]>{1}</a>", "<a>[x1]</a>")]
    public async Task CdataSection_MergesWithAdjacentText_IntoOneTextNode(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("count(<a>x<![CDATA[y]]>z</a>/text())", "1")]
    [Arguments("count(<a><![CDATA[a]]><![CDATA[b]]></a>/node())", "1")]
    [Arguments("string(<a>x<![CDATA[y]]>z</a>/text())", "xyz")]
    public async Task CdataSection_AdjacentText_IsOneNode(string query, string expected) =>
        await Assert.That(Eval(query).Value).IsEqualTo(expected);

    // Whitespace-only CDATA is not boundary whitespace and survives `boundary-space strip` (the default).
    [Test]
    [Arguments("<a><![CDATA[ ]]></a>", "<a>[ ]</a>")]
    [Arguments("<a> <![CDATA[ ]]> </a>", "<a>[   ]</a>")]
    [Arguments("<a><b/><![CDATA[  ]]><c/></a>", "<a><b></b>[  ]<c></c></a>")]
    [Arguments("<a>{1}<![CDATA[ ]]>{2}</a>", "<a>[1 2]</a>")]
    public async Task CdataSection_WhitespaceOnly_IsPreservedUnderStrip(string query, string expected) =>
        await Assert.That(Eval(query).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a><![CDATA[ ]]></a>", "<a>[ ]</a>")]
    [Arguments("<a> <![CDATA[ ]]> </a>", "<a>[   ]</a>")]
    public async Task CdataSection_WhitespaceOnly_IsPreservedUnderPreserve(string query, string expected) =>
        await Assert.That(Eval(query, Preserving()).Value).IsEqualTo(expected);

    // Whitespace between a comment or a processing instruction and its neighbors is boundary whitespace like any other constructor.
    [Test]
    [Arguments("<a> <!--c--> </a>", "<a><!--c--></a>")]
    [Arguments("<a> <?t?> <b/> </a>", "<a><?t ?><b></b></a>")]
    public async Task Whitespace_AroundCommentAndProcessingInstruction_IsBoundaryUnderStrip(
        string query,
        string expected
    ) => await Assert.That(Eval(query).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a> <!--c--> </a>", "<a>[ ]<!--c-->[ ]</a>")]
    public async Task Whitespace_AroundComment_IsKeptUnderPreserve(string query, string expected) =>
        await Assert.That(Eval(query, Preserving()).Value).IsEqualTo(expected);

    // The grammar rules out `--` in a comment, a target of `xml` in any case, and a missing separator; they are syntax errors (XPST0003).
    [Test]
    [Arguments("<!-- a -- b -->")]
    [Arguments("<!--a--->")]
    [Arguments("<!-- a ---->")]
    [Arguments("<!--a")]
    [Arguments("<!--a-")]
    [Arguments("<!--a--")]
    [Arguments("<!-")]
    [Arguments("<!")]
    [Arguments("<!x>")]
    [Arguments("<a><!-- a -- b --></a>")]
    [Arguments("<a><!--a--->")]
    [Arguments("<a><!--a</a>")]
    [Arguments("<?xml x?>")]
    [Arguments("<?XML x?>")]
    [Arguments("<?xMl?>")]
    [Arguments("<a><?xml x?></a>")]
    [Arguments("<?t")]
    [Arguments("<?t x")]
    [Arguments("<?t x?")]
    [Arguments("<?tx?>>")]
    [Arguments("<?t:u x?>")]
    [Arguments("<? x?>")]
    [Arguments("<?1 x?>")]
    [Arguments("<?tx?")]
    [Arguments("<?tcontent")]
    [Arguments("<a><?t x</a>")]
    [Arguments("<a><![CDATA[x</a>")]
    [Arguments("<a><![CDATA[x]]</a>")]
    [Arguments("<a><![CDATA[")]
    [Arguments("<a><![CDATA]]></a>")]
    [Arguments("<a><![cdata[x]]></a>")]
    [Arguments("<a><![x[x]]></a>")]
    [Arguments("<a><!x></a>")]
    [Arguments("<![CDATA[x]]>")]
    [Arguments("<a b=\"<!--c-->\"/>")]
    [Arguments("<a b=\"<![CDATA[c]]>\"/>")]
    public async Task MalformedConstructor_IsASyntaxError(string query) =>
        await Assert.That(Eval(query).Code).IsEqualTo("XPST0003");

    // A hyphen ending the content, `--`, and `?>` are errors of the content (XQDY0072, XQDY0026) and a target of xml is XQDY0064 for the
    // computed constructors; the direct ones state them as syntax. The computed ones keep raising the dynamic errors.
    [Test]
    [Arguments("comment { '-- ' }", "XQDY0072")]
    [Arguments("comment { 'a-' }", "XQDY0072")]
    [Arguments("processing-instruction t { 'a?>b' }", "XQDY0026")]
    [Arguments("processing-instruction XmL { 'a' }", "XQDY0064")]
    public async Task ComputedConstructors_KeepTheDynamicErrors(string query, string code) =>
        await Assert.That(Eval(query).Code).IsEqualTo(code);

    // The less-than sign still means a comparison where an operator is expected, and `<!`, `<?` open nothing there.
    [Test]
    [Arguments("1 < 2", "true")]
    [Arguments("(1) <(2)", "true")]
    [Arguments("let $a := 1 return $a<2", "true")]
    public async Task LessThan_AtAnOperatorPosition_IsStillAComparison(string query, string expected) =>
        await Assert.That(Eval(query).Value).IsEqualTo(expected);

    [Test]
    public async Task Constructor_EveryEvaluation_CreatesANewNode() =>
        await Assert.That(Eval("for $i in 1 to 2 return <!--a--> is <!--a-->").Value).IsEqualTo("false false");

    [Test]
    public async Task ParentlessCommentAndProcessingInstruction_HaveNoBaseUri() =>
        await Assert.That(Eval("count((base-uri(<!--a-->), base-uri(<?t?>)))").Value).IsEqualTo("0");

    [Test]
    public async Task EvalNode_Comment_IsAParentlessNode()
    {
        var (node, code) = EvalNode("<!--c-->");
        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.Kind).IsEqualTo(NetEvolve.Schemas.Xml.Contracts.XmlNodeKind.Comment);
    }

    [Test]
    [Arguments("map{'a':<z>4</z>, 'b':<z>6</z>} ! (?a <?b and ?a treat as node()?>>?a)")]
    public async Task ProcessingInstruction_StartingRightAfterAnOperand_IsXPST0003(string query) =>
        await Assert
            .That(XQueryCompiler.TryCompile(query, version: XQueryVersion.V40).Diagnostic.Code)
            .IsEqualTo("XPST0003");

    [Test]
    public async Task ComparisonWithALookup_AfterAnOperand_IsUnchangedUnderVersion31() =>
        await Assert
            .That(XQueryCompiler.TryCompile("map{'a':1} ! (?a <?a)", version: XQueryVersion.V31).Success)
            .IsTrue();
}
