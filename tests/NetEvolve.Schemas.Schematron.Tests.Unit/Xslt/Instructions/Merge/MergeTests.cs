namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Merge;

using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:merge</c> with <c>current-merge-group</c> and <c>current-merge-key</c> (XSLT 3.0 section 15), run through the whole pipeline
/// with the <c>xslt3</c> binding: a function merges the sequences it receives and the rule asserts on the text the merge action writes.
/// </summary>
public class MergeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Functions =
        // Two integer sources, one key; the action writes key:count-in-a/count-in-b per group.
        "<xsl:function name=\"f:two\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source name=\"a\" select=\"$a\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-source name=\"b\" select=\"$b\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(current-merge-key(), ':', count(current-merge-group('a')), '/', count(current-merge-group('b')))\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // Descending keys, and sort-before-merge on the first source.
        + "<xsl:function name=\"f:down\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\"><xsl:merge-key select=\".\" order=\"descending\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"$b\"><xsl:merge-key select=\".\" order=\"descending\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:presort\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\" sort-before-merge=\"yes\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"$b\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // Items are words; the key is the first letter; the action lists the whole group in merge order.
        + "<xsl:function name=\"f:words\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\"><xsl:merge-key select=\"substring(., 1, 1)\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"$b\"><xsl:merge-key select=\"substring(., 1, 1)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(current-merge-key(), '=', string-join(for $i in current-merge-group() return string($i), '+'))\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // Every item of the sets is a merge input of its own.
        + "<xsl:function name=\"f:each\" as=\"xs:string*\"><xsl:param name=\"sets\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source for-each-item=\"$sets\" select=\"for $t in tokenize(., ',') return xs:integer($t)\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // for-each-source: every URI is a document and a merge input of its own; the action lists the keys.
        + "<xsl:function name=\"f:files\" as=\"xs:string*\"><xsl:param name=\"uris\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source for-each-source=\"$uris\" streamable=\"yes\" select=\"list/i\"><xsl:merge-key select=\"xs:integer(.)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(current-merge-key(), ':', count(current-merge-group()))\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // data-type number: '9' sorts before '10' although the text order is the other one.
        + "<xsl:function name=\"f:numbers\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\"><xsl:merge-key select=\".\" data-type=\"number\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"$b\"><xsl:merge-key select=\".\" data-type=\"number\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        // Two keys.
        + "<xsl:function name=\"f:pairs\" as=\"xs:string*\"><xsl:param name=\"a\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\"><xsl:merge-key select=\"substring(., 1, 1)\"/><xsl:merge-key select=\"substring(., 2, 1)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(string-join(for $k in current-merge-key() return string($k), '.'), '=', count(current-merge-group()))\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:badkey\" as=\"item()*\"><xsl:merge><xsl:merge-source select=\"(1)\"><xsl:merge-key select=\"1 idiv 0\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action></xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:badselect\" as=\"item()*\"><xsl:merge><xsl:merge-source select=\"1 idiv 0\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action></xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:badeach\" as=\"item()*\"><xsl:merge><xsl:merge-source for-each-item=\"1 idiv 0\" select=\".\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action></xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:badeachselect\" as=\"item()*\"><xsl:merge><xsl:merge-source for-each-item=\"(1)\" select=\"1 idiv 0\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\".\"/></xsl:merge-action></xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:fallback\" as=\"xs:string*\"><xsl:merge><xsl:merge-source select=\"(1)\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:fallback/><xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action></xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:outside\" as=\"item()*\"><xsl:sequence select=\"current-merge-group()\"/></xsl:function>"
        + "<xsl:function name=\"f:outside-key\" as=\"item()*\"><xsl:sequence select=\"current-merge-key()\"/></xsl:function>"
        + "<xsl:function name=\"f:unknown\" as=\"item()*\"><xsl:param name=\"a\"/>"
        + "<xsl:merge><xsl:merge-source select=\"$a\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"current-merge-group('nope')\"/></xsl:merge-action></xsl:merge></xsl:function>"
        // 500,000 empty inputs and one input of $n items: every group scans all the heads.
        + "<xsl:function name=\"f:sparse\" as=\"xs:string*\"><xsl:param name=\"n\"/>"
        + "<xsl:merge><xsl:merge-source for-each-item=\"1 to 500000\" select=\"()\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"1 to $n\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action></xsl:merge></xsl:function>"
        // Two sources of $n inputs each, every input empty.
        + "<xsl:function name=\"f:empties\" as=\"xs:string*\"><xsl:param name=\"n\"/>"
        + "<xsl:merge><xsl:merge-source for-each-item=\"1 to $n\" select=\"()\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-source for-each-item=\"1 to $n\" select=\"()\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-key())\"/></xsl:merge-action></xsl:merge></xsl:function>"
        // A function called from the action sees no merge key.
        + "<xsl:function name=\"f:nested\" as=\"item()*\"><xsl:param name=\"a\"/>"
        + "<xsl:merge><xsl:merge-source select=\"$a\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"f:outside-key()\"/></xsl:merge-action></xsl:merge></xsl:function>"
        // A nested merge ends, and the outer action sees its own key again.
        + "<xsl:function name=\"f:outer\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge><xsl:merge-source select=\"$a\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:variable name=\"k\" select=\"string(current-merge-key())\"/>"
        + "<xsl:merge><xsl:merge-source select=\"$b\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat($k, '/', string(current-merge-key()))\"/></xsl:merge-action></xsl:merge>"
        + "<xsl:sequence select=\"concat('end', string(current-merge-key()))\"/></xsl:merge-action></xsl:merge></xsl:function>";

    private static ISchematronValidator Inline(string test, IResourceResolver? resolver = null) =>
        Builder(
                Wrap(
                    "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                        + Functions
                        + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
                ),
                "file:///schemas/merge.sch"
            )
            .WithResolver(resolver ?? DenyAllResourceResolver.Instance)
            .BuildNow();

    private static async Task Holds(string test)
    {
        var result = Validate(Inline(test), "<doc/>");

        await Assert.That(result.IsValid).IsTrue().Because(test);
    }

    private static async Task Fails(string test)
    {
        var result = Validate(Inline(test), "<doc/>");

        await Assert.That(result.IsValid).IsFalse().Because(test);
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    private static InMemoryResourceResolver Lists() =>
        new InMemoryResourceResolver()
            .Add("file:///schemas/a.xml", Encoding.UTF8.GetBytes("<list><i>1</i><i>3</i></list>"))
            .Add("file:///schemas/b.xml", Encoding.UTF8.GetBytes("<list><i>2</i><i>3</i><i>10</i></list>"));

    [Test]
    public async Task Merge_ForEachSource_LoadsEveryUriAsOneInput()
    {
        var result = Validate(
            Inline("string-join(f:files(('a.xml', 'file:///schemas/b.xml')), ',') = '1:1,2:1,3:2,10:1'", Lists()),
            "<doc/>"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Merge_ForEachSource_WithNoUri_NeverRunsTheAction()
    {
        var result = Validate(Inline("count(f:files(())) = 0", Lists()), "<doc/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Merge_ForEachSource_UnderTheDefaultResolver_IsAnEvaluationError() =>
        await Fails("count(f:files('a.xml')) = 0");

    [Test]
    public async Task Merge_ForEachSource_OfAnUnknownDocument_IsAnEvaluationError()
    {
        var result = Validate(Inline("count(f:files('missing.xml')) = 0", Lists()), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    [Test]
    public async Task Merge_ForEachSource_WithAFailingExpression_IsAnEvaluationError() =>
        await Fails("count(f:files(1 idiv 0)) = 0");

    [Test]
    public async Task Merge_ForEachSource_MoreUrisThanTheSequenceLimit_IsTheCodedLimitError()
    {
        var result = Validate(
            Inline($"count(f:files(1 to {XsltFrame.DefaultMaxSequenceLength + 1})) = 0", Lists()),
            "<doc/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Merge_ItemsOverAllInputs_AboveTheSequenceLimit_IsTheCodedLimitError()
    {
        // 1,100 inputs of 1,000 items: each input is below the limit, the sum of them is not.
        var result = Validate(
            Inline(
                "count(f:each(for $i in 1 to 1100 return string-join(for $j in 1 to 1000 return string($j), ','))) = 0"
            ),
            "<doc/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Merge_InputsOverAllSources_AboveTheSequenceLimit_IsTheCodedLimitError()
    {
        var half = (XsltFrame.DefaultMaxSequenceLength / 2) + 1;
        var result = Validate(Inline($"count(f:empties({half})) = 0"), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Merge_ManyHeadsWithManyGroups_IsStoppedByTheWorkBudget()
    {
        // 2,500 groups scan 500,001 heads each: more than the budget of a run, although neither count is over a limit.
        var result = Validate(Inline("count(f:sparse(2500)) = 0"), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Merge_DataTypeNumber_OrdersByNumericValue() =>
        await Holds("string-join(f:numbers(('9', '10'), ('9.5', '11')), ',') = '9,9.5,10,11'");

    [Test]
    public async Task Merge_TwoSources_InterleavesByKeyAndGroupsEqualKeys() =>
        await Holds("string-join(f:two((1, 3, 5), (2, 3, 6)), ',') = '1:1/0,2:0/1,3:1/1,5:1/0,6:0/1'");

    [Test]
    public async Task Merge_DuplicateKeysInOneSource_FormOneGroup() =>
        await Holds("string-join(f:two((1, 1, 2), (1)), ',') = '1:2/1,2:1/0'");

    [Test]
    public async Task Merge_OneEmptySource_ContributesNothing() =>
        await Holds("string-join(f:two((), (4, 5)), ',') = '4:0/1,5:0/1'");

    [Test]
    public async Task Merge_OnlyEmptySources_NeverRunTheAction() => await Holds("count(f:two((), ())) = 0");

    [Test]
    public async Task Merge_Group_ListsTheItemsBySourceThenByPosition() =>
        await Holds("string-join(f:words(('a1', 'a2', 'b1'), ('a3', 'b2')), ',') = 'a=a1+a2+a3,b=b1+b2'");

    [Test]
    public async Task Merge_DescendingKeys_MergeFromTheLargestKey() =>
        await Holds("string-join(f:down((5, 3, 1), (4, 3)), ',') = '5,4,3,1'");

    [Test]
    public async Task Merge_UnsortedInput_IsTheDynamicErrorXtde2220() => await Fails("count(f:two((3, 1), (2))) = 3");

    [Test]
    public async Task Merge_SortBeforeMerge_SortsTheInputFirst() =>
        await Holds("string-join(f:presort((3, 1, 2), (2, 5)), ',') = '1,2,3,5'");

    [Test]
    public async Task Merge_ForEachItem_MakesEveryItemAnInputOfItsOwn() =>
        await Holds("string-join(f:each(('1,4', '2,3,5')), ',') = '1,2,3,4,5'");

    [Test]
    public async Task Merge_TwoKeys_CompareInTurnAndCurrentMergeKeyHoldsBoth() =>
        await Holds("string-join(f:pairs(('a1', 'a1', 'a2', 'b1')), ',') = 'a.1=2,a.2=1,b.1=1'");

    [Test]
    public async Task Merge_CurrentMergeGroup_OutsideTheAction_IsTheDynamicError() =>
        await Fails("count(f:outside()) = 0");

    [Test]
    public async Task Merge_CurrentMergeKey_OutsideTheAction_IsTheDynamicError() =>
        await Fails("count(f:outside-key()) = 0");

    [Test]
    public async Task Merge_CurrentMergeGroup_OfAnUnknownSource_IsTheDynamicError() =>
        await Fails("count(f:unknown((1))) = 0");

    [Test]
    public async Task Merge_FunctionCalledFromTheAction_SeesNoMergeKey() => await Fails("count(f:nested((1))) = 0");

    [Test]
    public async Task Merge_NestedMerge_GivesTheOuterActionItsOwnKeyAgain() =>
        await Holds("string-join(f:outer((1, 2), (7, 8)), ',') = '1/7,1/8,end1,2/7,2/8,end2'");

    [Test]
    public async Task Merge_KeysOfTypesThatDoNotCompare_AreTheDynamicError() =>
        await Fails("count(f:two(('a'), (1))) = 0");

    [Test]
    public async Task Merge_KeysOfOneInputThatDoNotCompare_AreTheDynamicError() =>
        await Fails("count(f:two(('a', 1), ())) = 0");

    [Test]
    public async Task Merge_SortBeforeMergeOfKeysThatDoNotCompare_IsTheDynamicError() =>
        await Fails("count(f:presort(('a', 1), ())) = 0");

    [Test]
    [Arguments("f:badkey()")]
    [Arguments("f:badselect()")]
    [Arguments("f:badeach()")]
    [Arguments("f:badeachselect()")]
    public async Task Merge_ExpressionThatFails_IsTheDynamicError(string call) => await Fails($"count({call}) = 0");

    [Test]
    public async Task Merge_FallbackChild_IsIgnored() => await Holds("string-join(f:fallback(), ',') = '1'");
}
