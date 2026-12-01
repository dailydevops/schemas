namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:sort</c> under <c>xsl:for-each</c> (XSLT 2.0 section 13, design #150 EP-8): the keys are atomized and compared by the XPath
/// rules, the order is stable in both directions, and the codepoint collation is the only one.
/// </summary>
public class SortTests
{
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static FlowHarness Loop(string select, XmlElem[] keys, string body = ".", params string[] variables)
    {
        var content = new object[keys.Length + 1];
        for (var i = 0; i < keys.Length; i++)
        {
            content[i] = keys[i];
        }

        content[keys.Length] = ValueOf(body, null, 90);
        return new FlowHarness(ForEach(select, 10, content), variables);
    }

    private static async Task<string> Output(FlowHarness harness)
    {
        var status = harness.Execute();
        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        return harness.Sink.Joined();
    }

    [Test]
    public async Task Sort_WithoutSelect_SortsOnTheItemItself_Ascending()
    {
        var harness = Loop("(3, 1, 2)", [Sort(null, null, 11)]);

        await Assert.That(await Output(harness)).IsEqualTo("123");
    }

    [Test]
    public async Task Sort_Ascending_AndDescending_ByNumber()
    {
        var ascending = Loop("(10, 9, 100)", [Sort(".", "ascending", 11)]);
        var descending = Loop("(10, 9, 100)", [Sort(".", "descending", 11)]);

        await Assert.That(await Output(ascending)).IsEqualTo("910100");
        await Assert.That(await Output(descending)).IsEqualTo("100109");
    }

    [Test]
    public async Task Sort_Strings_AreOrderedByCodepoint()
    {
        var harness = Loop("('b', 'A', 'a', 'B')", [Sort(".", null, 11)]);

        await Assert.That(await Output(harness)).IsEqualTo("ABab");
    }

    [Test]
    public async Task Sort_Strings_SupplementaryCharacterFollowsTheEndOfTheBasicPlane()
    {
        var smile = char.ConvertFromUtf32(0x1F600);
        var harness = Loop($"('{smile}', '�')", [Sort(".", null, 11)]);

        await Assert.That(await Output(harness)).IsEqualTo($"�{smile}");
    }

    [Test]
    public async Task Sort_EqualKeys_KeepTheInputOrder_InBothDirections()
    {
        const string items = "(11, 21, 12, 22, 13)";
        var ascending = Loop(items, [Sort(". mod 10", "ascending", 11)]);
        var descending = Loop(items, [Sort(". mod 10", "descending", 11)]);

        await Assert.That(await Output(ascending)).IsEqualTo("1121122213");
        await Assert.That(await Output(descending)).IsEqualTo("1312221121");
    }

    [Test]
    public async Task Sort_TwoKeys_ThePrimaryDecidesAndTheSecondBreaksTies()
    {
        var harness = Loop(
            "('b1', 'a2', 'a1', 'b2')",
            [Sort("substring(., 1, 1)", null, 11), Sort("substring(., 2, 1)", "descending", 12)]
        );

        await Assert.That(await Output(harness)).IsEqualTo("a2a1b2b1");
    }

    [Test]
    public async Task Sort_EmptyKey_SortsBeforeEveryValue_AndEmptyKeysAreEqual()
    {
        var ascending = Loop("(3, 2, 4, 1)", [Sort("if(. = 2 or . = 4) then () else .", null, 11)]);
        var descending = Loop("(3, 2, 4, 1)", [Sort("if(. = 2 or . = 4) then () else .", "descending", 11)]);

        await Assert.That(await Output(ascending)).IsEqualTo("2413");
        await Assert.That(await Output(descending)).IsEqualTo("3124");
    }

    [Test]
    public async Task Sort_NaN_IsEqualToItselfAndLessThanAnyOtherNumber()
    {
        const string select = "if(. = 1 or . = 4) then $nan else if(. = 2) then $two else $one";
        var ascending = Loop("(1, 2, 3, 4)", [Sort(select, null, 11)], ".", "nan", "two", "one");
        var descending = Loop("(1, 2, 3, 4)", [Sort(select, "descending", 11)], ".", "nan", "two", "one");
        foreach (var harness in new[] { ascending, descending })
        {
            harness.Bind("nan", XdmSequence.Create(XdmItem.FromDouble(double.NaN)));
            harness.Bind("two", XdmSequence.Create(XdmItem.FromDouble(2)));
            harness.Bind("one", XdmSequence.Create(XdmItem.FromDouble(1)));
        }

        await Assert.That(await Output(ascending)).IsEqualTo("1432");
        await Assert.That(await Output(descending)).IsEqualTo("2314");
    }

    [Test]
    public async Task Sort_IntegersAndDoubles_CompareAsNumbers()
    {
        var harness = Loop(
            "(1, 2, 3)",
            [Sort("if(. = 1) then 2 else if(. = 2) then $half else 1", null, 11)],
            ".",
            "half"
        );
        harness.Bind("half", XdmSequence.Create(XdmItem.FromDouble(1.5)));

        await Assert.That(await Output(harness)).IsEqualTo("321");
    }

    [Test]
    public async Task Sort_BooleansOrderFalseBeforeTrue()
    {
        var harness = Loop("(1, 2, 3)", [Sort(". = 2", null, 11)]);

        await Assert.That(await Output(harness)).IsEqualTo("132");
    }

    [Test]
    public async Task Sort_NodeKeys_AreComparedByTheirStringValue()
    {
        var harness = Loop("$nodes", [Sort(".", null, 11)], ".", "nodes");
        harness.Bind(
            "nodes",
            XdmSequence.Create([SinkTestSupport.Element("a", "b"), SinkTestSupport.Element("a", "a")])
        );

        await Assert.That(await Output(harness)).IsEqualTo("ab");
    }

    [Test]
    public async Task Sort_KeysOfMixedTypes_AreXtde1030()
    {
        var harness = Loop("(1, 2)", [Sort("if(. = 1) then 'a' else 1", null, 11)]);

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(problem.Constraint).IsEqualTo("XTDE1030");
        await Assert.That(problem.Location.Line).IsEqualTo(11);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Sort_DateKeys_AreXtde1030UntilTheXPathComparisonOfDatesExists()
    {
        var harness = Loop("$dates", [Sort(".", null, 11)], ".", "dates");
        var later = XsdDateTime.Parse("2020-01-02", XsdDateTimeKind.Date, XsdVersion.V10).Value;
        var earlier = XsdDateTime.Parse("2020-01-01", XsdDateTimeKind.Date, XsdVersion.V10).Value;
        harness.Bind("dates", XdmSequence.Create([XdmItem.FromDateTime(later), XdmItem.FromDateTime(earlier)]));

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Constraint).IsEqualTo("XTDE1030");
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Sort_KeyOfMoreThanOneItem_IsXtte1020()
    {
        var harness = Loop("(1, 2)", [Sort("(., .)", null, 11)]);

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Constraint).IsEqualTo("XTTE1020");
    }

    [Test]
    public async Task Sort_FailingKey_ReturnsTheProblemOfTheRun()
    {
        var harness = Loop("(1, 2)", [Sort("1 idiv 0", null, 11)]);

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task Sort_KeyIsEvaluatedWithTheFocusOfTheInitialSequence()
    {
        var harness = Loop("(7, 8, 9)", [Sort("position()", "descending", 11)], "concat(., ':', last())");

        var output = await Output(harness);

        await Assert.That(output).IsEqualTo("9:38:37:3");
        await Assert.That(harness.Run.Focuses[1].Position).IsEqualTo(1);
        await Assert.That(harness.Run.Focuses[3].Position).IsEqualTo(3);
    }

    [Test]
    public async Task Sort_BodyFocus_HasThePositionInTheSortedSequence()
    {
        var harness = Loop("(1, 2, 3)", [Sort(".", "descending", 11)], "concat(position(), '/', last(), ':', .)");

        await Assert.That(await Output(harness)).IsEqualTo("1/3:32/3:23/3:1");
    }

    [Test]
    public async Task Sort_DataTypeText_ComparesTheStringsOfTheValues()
    {
        var harness = Loop("(10, 9, 100)", [Sort(".", null, 11, null, "text")]);

        await Assert.That(await Output(harness)).IsEqualTo("10100" + "9");
    }

    [Test]
    public async Task Sort_StableAttribute_IsOnlyAllowedOnTheFirstSort()
    {
        var first = Loop("(1, 2)", [Sort(".", null, 11, "no"), Sort(".", null, 12)]);
        var second = Loop("(1, 2)", [Sort(".", null, 11), Sort(".", null, 12, "yes")]);

        await Assert.That(first.CompileCodes).IsEqualTo(string.Empty);
        await Assert.That(await Output(first)).IsEqualTo("12");
        await Assert.That(second.Executable).IsNull();
        await Assert.That(second.CompileCodes).IsEqualTo("NES3006/XTSE1017");
    }

    [Test]
    [Arguments("order", "sideways")]
    [Arguments("stable", "maybe")]
    public async Task Sort_InvalidValue_IsStaticErrorXtse0020(string attribute, string value)
    {
        var sort = string.Equals(attribute, "order", System.StringComparison.Ordinal)
            ? Sort(".", value, 11)
            : Sort(".", null, 11, value);
        var harness = Loop("(1, 2)", [sort]);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3006/XTSE0020");
    }

    [Test]
    [Arguments("descending", "cba")]
    [Arguments("ascending", "abc")]
    public async Task Sort_OrderTemplate_IsEvaluatedAtRunTime(string value, string expected)
    {
        var harness = Loop("('b', 'c', 'a')", [Sort(".", "{$d}", 11)], ".", "d");
        harness.Bind("d", XdmSequence.Create(XdmItem.FromString(value)));

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(await Output(harness)).IsEqualTo(expected);
    }

    [Test]
    public async Task Sort_OrderTemplate_UsesTheFocusOfTheEnclosingInstruction()
    {
        var inner = ForEach("('b', 'c', 'a')", 20, Sort(".", "{.}", 21), ValueOf(".", null, 22));
        var harness = new FlowHarness(ForEach("('ascending', 'descending')", 10, inner));

        _ = harness.Execute();

        await Assert.That(harness.Sink.Joined()).IsEqualTo("abccba");
    }

    [Test]
    [Arguments("order", "sideways")]
    [Arguments("stable", "maybe")]
    [Arguments("case-order", "middle-first")]
    [Arguments("data-type", "bogus")]
    public async Task Sort_TemplateWithInvalidEffectiveValue_IsXtde0030(string attribute, string value)
    {
        var sort = attribute switch
        {
            "order" => Sort(".", "{$v}", 11),
            "stable" => Sort(".", null, 11, "{$v}"),
            "case-order" => Sort(".", null, 11, null, null, Codepoint, null, "{$v}"),
            _ => Sort(".", null, 11, null, "{$v}"),
        };
        var harness = Loop("(1, 2)", [sort], ".", "v");
        harness.Bind("v", XdmSequence.Create(XdmItem.FromString(value)));

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Constraint).IsEqualTo("XTDE0030");
        await Assert.That(problem.Location.Line).IsEqualTo(11);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Sort_TemplatesOfTheSupportedValues_Run()
    {
        var harness = Loop(
            "('b', 'a')",
            [Sort(".", "{$v}", 11, "{$s}", "{$t}", "{$c}", "{$l}", "{$o}")],
            ".",
            "v",
            "s",
            "t",
            "c",
            "l",
            "o"
        );
        harness.Bind("v", XdmSequence.Create(XdmItem.FromString("ascending")));
        harness.Bind("s", XdmSequence.Create(XdmItem.FromString("yes")));
        harness.Bind("t", XdmSequence.Create(XdmItem.FromString("text")));
        harness.Bind("c", XdmSequence.Create(XdmItem.FromString(Codepoint)));
        harness.Bind("l", XdmSequence.Create(XdmItem.FromString("de")));
        harness.Bind("o", XdmSequence.Create(XdmItem.FromString("upper-first")));

        await Assert.That(await Output(harness)).IsEqualTo("ab");
    }

    [Test]
    [Arguments("collation", "urn:other")]
    [Arguments("lang", "de")]
    public async Task Sort_TemplateWithAnUnsupportedValue_FailsAtRunTime(string attribute, string value)
    {
        var sort = attribute switch
        {
            "collation" => Sort(".", null, 11, null, null, "{$v}"),
            _ => Sort(".", null, 11, null, null, null, "{$v}"),
        };
        var harness = Loop("(1, 2)", [sort], ".", "v");
        harness.Bind("v", XdmSequence.Create(XdmItem.FromString(value)));

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(problem.Location.Line).IsEqualTo(11);
    }

    [Test]
    public async Task Sort_DataTypeTemplateWithNumber_SortsNumerically()
    {
        var harness = Loop("('10', '9', '100')", [Sort(".", null, 11, null, "{$t}")], ".", "t");
        harness.Bind("t", XdmSequence.Create(XdmItem.FromString("number")));

        await Assert.That(await Output(harness)).IsEqualTo("910100");
    }

    [Test]
    public async Task Sort_TemplateSlots_AreReported()
    {
        var harness = Loop("(1, 2)", [Sort(".", "{$b}", 11)], ".", "a", "b");
        var each = (IXsltSlotReader)harness.Executable!;

        await Assert.That(each.ReferencedSlots.ToArray()).Contains(1);
    }

    [Test]
    public async Task Sort_BracketErrorsInAnAttribute_AreStaticErrors()
    {
        var open = Loop("(1, 2)", [Sort(".", "a{b", 11)]);
        var close = Loop("(1, 2)", [Sort(".", "a}b", 11)]);

        await Assert.That(open.CompileCodes).IsEqualTo("NES3006/XTSE0350");
        await Assert.That(close.CompileCodes).IsEqualTo("NES3006/XTSE0370");
    }

    [Test]
    public async Task Sort_DataTypeNumber_ComparesNumericStringsAsNumbers()
    {
        var number = Loop("('10', '9', '100')", [Sort(".", null, 11, null, "number")]);
        var text = Loop("('10', '9', '100')", [Sort(".", null, 12)]);

        await Assert.That(await Output(number)).IsEqualTo("910100");
        await Assert.That(await Output(text)).IsEqualTo("101009");
    }

    [Test]
    public async Task Sort_DataTypeNumber_DescendingAndWhiteSpaceAreHandled()
    {
        var harness = Loop("(' 2 ', '10', '1.5')", [Sort(".", "descending", 11, null, "number")]);

        await Assert.That(await Output(harness)).IsEqualTo("10 2 1.5");
    }

    [Test]
    public async Task Sort_DataTypeNumber_NaNAndEmptyKeysSortFirst_AndKeepTheirOrder()
    {
        var nan = Loop("('b', '2', 'a', '1')", [Sort(".", null, 11, null, "number")]);
        var empty = Loop("(3, 2, 1)", [Sort("if (. = 2) then () else .", null, 11, null, "number")]);

        await Assert.That(await Output(nan)).IsEqualTo("ba12");
        await Assert.That(await Output(empty)).IsEqualTo("213");
    }

    [Test]
    public async Task Sort_DataTypeNumber_SecondKeyBreaksTies()
    {
        var harness = Loop(
            "('1b', '1a', '2c')",
            [Sort("substring(., 1, 1)", null, 11, null, "number"), Sort("substring(., 2)", "descending", 12)]
        );

        await Assert.That(await Output(harness)).IsEqualTo("1b1a2c");
    }

    [Test]
    public async Task Sort_ContentKey_IsEvaluatedPerItemWithTheFocusOfTheItem()
    {
        var harness = Loop("(3, 1, 2)", [Sort(null, null, 11, null, null, null, null, null, Seq("-.", 12))]);

        await Assert.That(await Output(harness)).IsEqualTo("321");
    }

    [Test]
    public async Task Sort_ContentKeyWithDataTypeNumber_AndSelectKey_AreCombined()
    {
        var harness = Loop(
            "('10b', '9a', '10a')",
            [
                Sort(
                    null,
                    null,
                    11,
                    null,
                    "number",
                    null,
                    null,
                    null,
                    Seq("substring(., 1, string-length(.) - 1)", 12)
                ),
                Sort("substring(., string-length(.))", null, 13),
            ]
        );

        await Assert.That(await Output(harness)).IsEqualTo("9a10a10b");
    }

    [Test]
    public async Task Sort_ContentKeyWithMoreThanOneItem_IsTypeErrorXtte1020()
    {
        var harness = Loop("(1, 2)", [Sort(null, null, 11, null, null, null, null, null, Seq("(1, 2)", 12))]);

        await Assert.That(harness.Execute()).IsEqualTo(QueryStatus.Problem);
    }

    [Test]
    [Arguments("t:custom")]
    public async Task Sort_DataTypeOtherThanTextAndNumber_IsUnsupported(string dataType)
    {
        var harness = Loop("(1, 2)", [Sort(".", null, 11, null, dataType)]);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Sort_Collation_OnlyTheCodepointCollationIsKnown()
    {
        var known = Loop("('b', 'a')", [Sort(".", null, 11, null, null, Codepoint)]);
        var other = Loop("('b', 'a')", [Sort(".", null, 11, null, null, "urn:other")]);

        await Assert.That(await Output(known)).IsEqualTo("ab");
        await Assert.That(other.Executable).IsNull();
        await Assert.That(other.CompileCodes).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Sort_LangAndCaseOrder_AreIgnoredWithACollation_AndUnsupportedWithout()
    {
        var with = Loop("('b', 'a')", [Sort(".", null, 11, null, null, Codepoint, "de", "upper-first")]);
        var lang = Loop("('b', 'a')", [Sort(".", null, 11, null, null, null, "de")]);
        var caseOrder = Loop("('b', 'a')", [Sort(".", null, 11, null, null, null, null, "upper-first")]);

        await Assert.That(await Output(with)).IsEqualTo("ab");
        await Assert.That(lang.CompileCodes).IsEqualTo("NES3204");
        await Assert.That(caseOrder.CompileCodes).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Sort_SelectAndContent_IsStaticErrorXtse1015()
    {
        var harness = Loop("(1, 2)", [Sort(".", null, 11, null, null, null, null, null, Seq("1", 12))]);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE1015");
    }

    [Test]
    public async Task Sort_AfterOtherContent_IsMisplaced()
    {
        var harness = new FlowHarness(ForEach("(1, 2)", 10, ValueOf(".", null, 11), Sort(".", null, 12)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Sort_OutsideForEach_IsMisplaced()
    {
        var harness = new FlowHarness(Sort(".", null, 10));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Sort_InvalidSelect_ReportsTheExpressionProblem()
    {
        var harness = Loop("(1, 2)", [Sort("1 +", null, 11)]);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3202/XPST0003");
    }
}
