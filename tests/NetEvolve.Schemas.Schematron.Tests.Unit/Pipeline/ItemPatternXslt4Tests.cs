namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Item type, map, and array patterns in template rules under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Patterns", #2914,
/// design #51). Every case applies the templates to a sequence of synthetic items and reads the labels of the rules that ran.
/// </summary>
public class ItemPatternXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private const string Run =
        "<xsl:function name=\"f:run\"><xsl:param name=\"items\"/><xsl:apply-templates select=\"$items\"/></xsl:function>";

    // Matches everything that no other rule takes, below every default priority.
    private const string Other = "<xsl:template match=\".\" priority=\"-2\">o</xsl:template>";

    private static string Tpl(string match, string label, string attributes = "") =>
        "<xsl:template match=\"" + match + "\"" + attributes + ">" + label + "</xsl:template>";

    private static string Principal(string binding, string templates, string items, string expected) =>
        Wrap(
            Ns
                + templates
                + Run
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:run("
                + items
                + "), '') = '"
                + expected
                + "'\">Got: <value-of select=\"string-join(f:run("
                + items
                + "), '')\"/></assert></rule></pattern>",
            " queryBinding=\"" + binding + "\" schematronEdition=\"2025\" " + Xsl + " xmlns:f=\"urn:f\""
        );

    private const string Instance = "<a><b>x</b><doc/></a>";

    private static async Task AssertLabels(string templates, string items, string expected, string binding = "xslt4")
    {
        var result = Validate(Build(Principal(binding, templates, items, expected)), Instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertRejected(string match, string mention, string binding = "xslt4")
    {
        var failure = BuildFailure(Principal(binding, Tpl(match, "x"), "1", "x"));
        var text = string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}"));

        await Assert.That(text.Contains(mention, StringComparison.Ordinal)).IsTrue().Because(text);
    }

    // ---- atomic patterns

    [Test]
    public async Task Atomic_MatchesItemsOfTheTypeAndDerivedTypes() =>
        await AssertLabels(
            Tpl("atomic(xs:integer)", "I") + Tpl("atomic(xs:string)", "S") + Other,
            "(1, 'a', 2.5, xs:int(3), true())",
            "ISoIo"
        );

    [Test]
    public async Task Atomic_WithAlternatives_MatchesEither() =>
        await AssertLabels(Tpl("atomic(xs:integer | xs:string)", "A") + Other, "(1, 'a', 2.5)", "AAo");

    [Test]
    public async Task Atomic_AnyAtomicType_MatchesEveryAtomicItemAndNoNode() =>
        await AssertLabels(Tpl("atomic(xs:anyAtomicType)", "A") + Other, "(1, 'a', map{}, b)", "AAoo");

    [Test]
    public async Task Atomic_WithAnUnknownType_IsRejectedNamingIt() =>
        await AssertRejected("atomic(xs:nonesuch)", "nonesuch");

    [Test]
    public async Task Atomic_WithANonAtomicType_IsRejectedNamingIt() =>
        await AssertRejected("atomic(xs:ENTITIES)", "ENTITIES");

    [Test]
    public async Task Atomic_PriorityGrowsWithTheDepthOfTheType() =>
        await AssertLabels(
            Tpl("atomic(xs:integer)", "I") + Tpl("atomic(xs:decimal)", "D") + Tpl("atomic(xs:anyAtomicType)", "A"),
            "(1, 2.5, 'a')",
            "IDA"
        );

    [Test]
    public async Task Atomic_DeeperTypeWinsWhateverTheOrder() =>
        await AssertLabels(Tpl("atomic(xs:int)", "N") + Tpl("atomic(xs:integer)", "I"), "(xs:int(1), 2)", "NI");

    [Test]
    public async Task Atomic_PriorityOfAlternativesIsTheMinimum() =>
        await AssertLabels(
            Tpl("atomic(xs:integer | xs:double)", "U") + Tpl("atomic(xs:integer)", "I", " priority=\"0.1\""),
            "(1)",
            "I"
        );

    [Test]
    public async Task ContextItem_HasTheLowestPriorityAgainstAnAtomicPattern() =>
        await AssertLabels(Other + Tpl("atomic(xs:anyAtomicType)", "A"), "(1)", "A");

    [Test]
    public async Task Atomic_WithAPredicate_HasThePriorityOneHalf() =>
        await AssertLabels(
            Tpl("atomic(xs:integer)[. gt 5]", "P") + Tpl("atomic(xs:integer)", "I", " priority=\"0.4\""),
            "(7, 3)",
            "PI"
        );

    [Test]
    public async Task Atomic_WithAPredicate_ThatFails_IsNoMatch() =>
        await AssertLabels(Tpl("atomic(xs:string)[. lt 1]", "P") + Other, "('a', 1)", "oo");

    [Test]
    public async Task Atomic_PredicateSeesTheItemAsASingletonFocus() =>
        await AssertLabels(Tpl("atomic(xs:integer)[position() = 1 and last() = 1]", "P") + Other, "(1, 2)", "PP");

    [Test]
    public async Task Atomic_ElementNamedAtomic_StillMatchesNodes() =>
        await AssertLabels(Tpl("atomic", "E") + Tpl("atomic(xs:integer)", "I") + Other, "(1)", "I");

    [Test]
    public async Task Atomic_Xslt3_IsRejected() => await AssertRejected("atomic(xs:integer)", "", "xslt3");

    [Test]
    [Arguments("atomic(map(*))")]
    [Arguments("atomic(item())")]
    [Arguments("atomic(xs:integer+)")]
    [Arguments("atomic(xs:integer xs:string)")]
    [Arguments("atomic()")]
    [Arguments("atomic(xs:integer |)")]
    public async Task Atomic_WithSomethingOtherThanTypeNames_IsRejected(string pattern) =>
        await AssertRejected(pattern, "atomic");

    [Test]
    public async Task Atomic_TypeNameWithAComment_HasThePriorityOfTheType() =>
        await AssertLabels(Tpl("atomic(xs:integer (: c :))", "I") + Tpl("atomic(xs:decimal)", "D"), "(1)", "I");

    [Test]
    public async Task Atomic_InAUnionOfItemPatterns_IsRejected() =>
        await AssertRejected("atomic(xs:integer) | atomic(xs:string)", "atomic");

    // ---- context item pattern with predicates matches any item

    [Test]
    public async Task ContextItemWithPredicate_MatchesNonNodeItems() =>
        await AssertLabels(Tpl(".[. instance of map(*)]", "M") + Other, "(map{}, 1)", "Mo");

    [Test]
    public async Task ContextItemWithPredicate_MatchesAnAtomicItem() =>
        await AssertLabels(Tpl(".[. gt 1]", "G") + Other, "(1, 2)", "oG");

    [Test]
    public async Task ContextItemWithPredicate_Xslt3_DoesNotMatchAnAtomicItem()
    {
        var result = Validate(Build(Principal("xslt3", Tpl(".[true()]", "M") + Other, "1", "o")), Instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task ContextItemInAUnion_StaysANodePattern() =>
        await AssertLabels(Tpl(".[@k] | b", "U") + Other, "(b, 1)", "Uo");

    // ---- map patterns

    [Test]
    public async Task Map_Empty_MatchesAnEmptyMapOnly() =>
        await AssertLabels(Tpl("{}", "E") + Other, "(map{}, map{'a':1}, 1)", "Eoo");

    [Test]
    public async Task Map_Wildcard_MatchesAnyMap() =>
        await AssertLabels(Tpl("{*}", "W") + Other, "(map{}, map{'a':1}, [1], 1)", "WWoo");

    [Test]
    public async Task Map_WithTheKeywordMap_MeansTheSame() =>
        await AssertLabels(Tpl("map {*}", "W") + Tpl("map{}", "E") + Other, "(map{}, map{'a':1})", "EW");

    [Test]
    public async Task Map_ClosedKeys_MatchTheExactSetOfKeys() =>
        await AssertLabels(
            Tpl("{'a', 'b'}", "K") + Other,
            "(map{'a':1, 'b':2}, map{'a':1}, map{'a':1, 'b':2, 'c':3}, map{'a':1, 'c':3})",
            "Kooo"
        );

    [Test]
    public async Task Map_OpenKeys_AllowOtherEntries() =>
        await AssertLabels(Tpl("{'a', 'b', *}", "K") + Other, "(map{'a':1, 'b':2, 'c':3}, map{'a':1})", "Ko");

    [Test]
    public async Task Map_RepeatedKeys_CountOnce() =>
        await AssertLabels(Tpl("{'a', 'a'}", "K") + Other, "(map{'a':1}, map{'a':1, 'b':2})", "Ko");

    [Test]
    public async Task Map_NumericKeys_AreComparedByValue() =>
        await AssertLabels(Tpl("{1, 2.0}", "K") + Other, "(map{1:'x', 2:'y'}, map{1:'x'})", "Ko");

    [Test]
    public async Task Map_HexadecimalAndSeparatedKeys_AreConstants() =>
        await AssertLabels(Tpl("{0x10, 1_0, - 1}", "K") + Other, "(map{16:'a', 10:'b', -1:'c'}, map{16:'a'})", "Ko");

    [Test]
    public async Task Map_BooleanAndNegativeKeys_AreConstants() =>
        await AssertLabels(
            Tpl("{true(), false(), -1}", "K") + Other,
            "(map{true():1, false():2, -1 : 3}, map{true():1})",
            "Ko"
        );

    [Test]
    public async Task Map_QNameKeys_AreConstants() =>
        await AssertLabels(
            Tpl("{#f:first, #f:second}", "K") + Other,
            "(map{#f:first : 1, #f:second : 2}, map{'a':1})",
            "Ko"
        );

    [Test]
    public async Task Map_EntryWithAPattern_MatchesTheValue() =>
        await AssertLabels(
            Tpl("{'first': atomic(xs:string)+, 'last': .[. = ('Smith', 'Smyth')], *}", "K") + Other,
            "(map{'first':('a','b'), 'last':'Smyth'}, map{'first':(), 'last':'Smith'}, map{'first':'a', 'last':'Jones'})",
            "Koo"
        );

    [Test]
    public async Task Map_EntryWithoutAnOccurrenceIndicator_NeedsExactlyOneItem() =>
        await AssertLabels(
            Tpl("{'a': atomic(xs:integer)}", "K") + Other,
            "(map{'a':1}, map{'a':(1,2)}, map{'a':()})",
            "Koo"
        );

    [Test]
    public async Task Map_EntryWithEmptySequence_MatchesAnEmptyValue() =>
        await AssertLabels(Tpl("{'a': empty-sequence()}", "K") + Other, "(map{'a':()}, map{'a':1})", "Ko");

    [Test]
    public async Task Map_NestedMap_MatchesRecursively() =>
        await AssertLabels(
            Tpl("{'name', 'address': {'city', 'postcode', *}}", "K") + Other,
            "(map{'name':'n', 'address':map{'city':'c', 'postcode':'p', 'x':1}}, map{'name':'n', 'address':map{'city':'c'}})",
            "Ko"
        );

    [Test]
    public async Task Map_EntryWithANodePattern_MatchesNodes() =>
        await AssertLabels(
            Tpl("{'root': doc, 'all': **, *}", "K") + Other,
            "(map{'root': doc, 'all': (b, doc)}, map{'root': b, 'all': ()}, map{'root': doc, 'all': 1})",
            "Koo"
        );

    [Test]
    public async Task Map_PredicateOnThePattern_SeesTheMap() =>
        await AssertLabels(Tpl("{'x', 'y'}[?x = ?y]", "K") + Other, "(map{'x':1, 'y':1}, map{'x':1, 'y':2})", "Ko");

    [Test]
    public async Task Map_PredicateError_IsNoMatch() =>
        await AssertLabels(Tpl("{*}[?x + 1 gt 0]", "K") + Other, "(map{'x':'s'}, map{'x':1})", "oK");

    [Test]
    public async Task Map_PredicateThatReadsAVariable_IsBound() =>
        await AssertLabels(
            "<xsl:variable name=\"limit\" select=\"3\"/>" + Tpl("{'a': atomic(xs:integer)[. gt $limit]}", "K") + Other,
            "(map{'a':5}, map{'a':2})",
            "Ko"
        );

    [Test]
    public async Task Map_ElementNamedMap_StillMatchesNodes() =>
        await AssertLabels(Tpl("map", "E") + Tpl("{*}", "M") + Other, "(map{})", "M");

    [Test]
    public async Task Map_Priorities_FollowTheDraft() =>
        await AssertLabels(
            Tpl("{*}", "W") + Tpl("{'a'}", "K") + Tpl("{'a': atomic(xs:integer)}", "S") + Tpl("{}", "E"),
            "(map{}, map{'a':1}, map{'a':'x'}, map{'b':1})",
            "ESKW"
        );

    [Test]
    public async Task Map_EntryPriority_BeatsKeyOnly() =>
        await AssertLabels(Tpl("{'a'}", "K") + Tpl("{'a': .}", "S"), "(map{'a':1})", "S");

    [Test]
    public async Task Map_WithAPredicate_HasThePriorityOneHalf() =>
        await AssertLabels(Tpl("{}", "E", " priority=\"0.4\"") + Tpl("{*}[true()]", "P"), "(map{})", "P");

    [Test]
    public async Task Map_Xslt3_IsRejected() => await AssertRejected("{*}", "", "xslt3");

    [Test]
    public async Task Map_WithANonConstantKey_IsRejected() => await AssertRejected("{$k}", "map");

    [Test]
    public async Task Map_Unclosed_IsRejected() => await AssertRejected("{'a'", "map");

    // ---- array patterns

    [Test]
    public async Task Array_OfAtomicType_MatchesMembersOfThatType() =>
        await AssertLabels(Tpl("array(atomic(xs:integer))", "A") + Other, "([1, 2], [], [1, 'a'], [[1]], 1)", "AAooo");

    [Test]
    public async Task Array_AnyMembers_MatchesEveryArray() =>
        await AssertLabels(Tpl("array(.*)", "A") + Other, "([1, (2, 3)], [], map{}, 1)", "AAoo");

    [Test]
    public async Task Array_SingletonMembers_RejectsSequenceMembers() =>
        await AssertLabels(Tpl("array(.)", "A") + Other, "([1, 2], [(1, 2)], [()], [])", "AooA");

    [Test]
    public async Task Array_MembersWithAnOccurrenceIndicator_MatchSequences() =>
        await AssertLabels(Tpl("array(atomic(xs:integer)*)", "A") + Other, "([(1, 2), ()], [(1, 'a')])", "Ao");

    [Test]
    public async Task Array_MembersWithPlus_RejectEmptyMembers() =>
        await AssertLabels(Tpl("array(atomic(xs:integer)+)", "A") + Other, "([(1, 2)], [()])", "Ao");

    [Test]
    public async Task Array_MembersWithOptional_AllowAtMostOne() =>
        await AssertLabels(Tpl("array(atomic(xs:integer)?)", "A") + Other, "([1, ()], [(1, 2)])", "Ao");

    [Test]
    public async Task Array_OfEmptySequence_MatchesEmptyMembers() =>
        await AssertLabels(Tpl("array(empty-sequence())", "A") + Other, "([()], [], [1])", "AAo");

    [Test]
    public async Task Array_OfArrays_MatchesRecursively() =>
        await AssertLabels(
            Tpl("array(array(atomic(xs:integer)))", "A") + Other,
            "([[1], [2, 3]], [[1], ['a']], [1])",
            "Aoo"
        );

    [Test]
    public async Task Array_OfMaps_MatchesMaps() =>
        await AssertLabels(
            Tpl("array({'first', 'last', *})", "A") + Other,
            "([map{'first':1, 'last':2, 'x':3}], [map{'first':1}], [1])",
            "Aoo"
        );

    [Test]
    public async Task Array_OfElements_MatchesNodes() =>
        await AssertLabels(Tpl("array(*)", "A") + Other, "([b, doc], [b, 1], [(b, doc)])", "Aoo");

    [Test]
    public async Task Array_Predicate_SeesTheArray() =>
        await AssertLabels(Tpl("array(.)[count(?*) = 3]", "A") + Other, "([1, 2, 3], [1, 2])", "Ao");

    [Test]
    public async Task Array_Priorities_FollowTheContainedPattern() =>
        await AssertLabels(
            Tpl("array(.*)", "G") + Tpl("array(atomic(xs:integer))", "I") + Tpl("array(empty-sequence())", "E"),
            "([], [1], ['a'], [()])",
            "EIGE"
        );

    [Test]
    public async Task Array_PriorityIgnoresTheOccurrenceIndicator() =>
        await AssertLabels(
            Tpl("array(atomic(xs:integer)*)", "A") + Tpl("array(atomic(xs:integer))", "B", " priority=\"0.1\""),
            "([1])",
            "A"
        );

    [Test]
    public async Task Array_ElementNamedArray_StillMatchesNodes() =>
        await AssertLabels(Tpl("array", "E") + Tpl("array(.*)", "A") + Other, "([1])", "A");

    [Test]
    public async Task Array_Xslt3_IsRejected() => await AssertRejected("array(.*)", "", "xslt3");

    [Test]
    public async Task Array_WithoutAPattern_IsRejected() => await AssertRejected("array()", "array");

    // ---- the occurrence indicator of a node pattern is told from the pattern itself

    [Test]
    public async Task Sequence_StarAlone_IsTheElementPatternWithExactlyOne() =>
        await AssertLabels(Tpl("{'x': *, *}", "K") + Other, "(map{'x': b}, map{'x': (b, doc)}, map{'x': ()})", "Koo");

    [Test]
    public async Task Sequence_DoubleStar_IsTheElementPatternWithZeroOrMore() =>
        await AssertLabels(Tpl("{'x': **, *}", "K") + Other, "(map{'x': (b, doc)}, map{'x': ()}, map{'x': 1})", "KKo");

    [Test]
    public async Task Sequence_NameWithAnIndicator_IsTheNamePatternWithTheIndicator() =>
        await AssertLabels(
            Tpl("{'x': b*, *}", "K") + Other,
            "(map{'x': b}, map{'x': ()}, map{'x': (b, b)}, map{'x': doc})",
            "KKKo"
        );

    [Test]
    public async Task Sequence_UnionWithAnIndicator_AppliesTheIndicatorToTheUnion() =>
        await AssertLabels(Tpl("{'x': b | doc +, *}", "K") + Other, "(map{'x': (b, doc)}, map{'x': ()})", "Ko");

    [Test]
    public async Task Sequence_PathStar_IsAPathNotAnIndicator() =>
        await AssertLabels(Tpl("{'x': a/*, *}", "K") + Other, "(map{'x': b}, map{'x': (b, doc)})", "Ko");

    [Test]
    public async Task Sequence_NamespaceWildcard_IsAPattern() =>
        await AssertLabels(Tpl("{'x': f:*, *}", "K") + Other, "(map{'x': b})", "o");

    [Test]
    public async Task Sequence_DotWithAnIndicator_MatchesAnyItems() =>
        await AssertLabels(Tpl("{'x': .+, *}", "K") + Other, "(map{'x': (1, 'a')}, map{'x': ()})", "Ko");

    // ---- the scanner knows strings and comments

    [Test]
    public async Task Map_KeyWithBracesAndCommas_IsOneString() =>
        await AssertLabels(Tpl("{'}', 'a,b', 'q''q'}", "K") + Other, "(map{'}':1, 'a,b':2, 'q''q':3})", "K");

    [Test]
    public async Task Map_WithComments_IsRead() =>
        await AssertLabels(
            Tpl("map (: m :) { 'a' (: key :) : (: v :) atomic(xs:integer) (: end :) }", "K") + Other,
            "(map{'a':1})",
            "K"
        );

    [Test]
    public async Task Map_PredicateWithStringsAndBrackets_IsNotCutShort() =>
        await AssertLabels(
            Tpl("{'a'}[?a = ']' and (1, 2)[. = 2] = 2]", "K") + Other,
            "(map{'a':']'}, map{'a':'b'})",
            "Ko"
        );

    // ---- rejected and rarely used forms

    [Test]
    [Arguments("{'a': b c}")]
    [Arguments("{'a': atomic(xs:nonesuch)}")]
    [Arguments("{'a': atomic(xs:integer) x}")]
    [Arguments("{'a'}[1 +]")]
    [Arguments("{'a'}[")]
    [Arguments("{'a'} x")]
    [Arguments("atomic(xs:integer)[bad(]")]
    [Arguments("array(b c)")]
    [Arguments("array(atomic(xs:nonesuch))")]
    [Arguments(".[1 +]")]
    [Arguments("{'a', #nope:x}")]
    public async Task Malformed_IsRejected(string pattern) => await AssertRejected(pattern, "");

    [Test]
    public async Task Atomic_ThatIsNoAtomicType_IsRejectedNamingIt() =>
        await AssertRejected("atomic(xs:anySimpleType)", "anySimpleType");

    [Test]
    public async Task Atomic_Numeric_MatchesEveryNumber() =>
        await AssertLabels(Tpl("atomic(xs:numeric)", "N") + Other, "(1, 2.5, 1e0, 'a')", "NNNo");

    [Test]
    public async Task ContextItemWithANumericPredicate_IsAPositionTest() =>
        await AssertLabels(Tpl(".[1]", "P") + Other, "(1, 'a')", "PP");

    [Test]
    public async Task NextMatch_OnAMapWithoutAFurtherRule_IsXTTE0510()
    {
        var result = Validate(Build(Principal("xslt4", Tpl("{*}", "<xsl:next-match/>"), "(map{})", "")), Instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(string.Join("|", result.Issues.Select(i => i.Message)).Contains("XTTE0510", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task Array_WithAMemberPatternThatRaisesAnError_IsNoMatch() =>
        await AssertLabels(Tpl("array(atomic(xs:string)[. lt 1])", "A") + Other, "(['a'], [])", "oA");

    // ---- other templates and forms

    [Test]
    public async Task NextMatch_OnAMap_ContinuesWithTheLowerRule() =>
        await AssertLabels(
            Tpl("{'a'}", "<xsl:text>1</xsl:text><xsl:next-match/>") + Tpl("{*}", "2<xsl:next-match/>") + Other,
            "(map{'a':1})",
            "12o"
        );

    [Test]
    public async Task NextMatch_OnAnAtomicItem_ContinuesWithTheLowerRule() =>
        await AssertLabels(Tpl("atomic(xs:integer)", "<xsl:next-match/>I") + Other, "(1)", "oI");

    [Test]
    public async Task ApplyImports_OnAnAtomicItem_CallsTheImportedRule()
    {
        var resolver = new InMemoryResourceResolver();
        _ = resolver.Add(
            "file:///lib.xsl",
            Encoding.UTF8.GetBytes(
                "<xsl:stylesheet version=\"3.0\" " + Xsl + ">" + Tpl("atomic(xs:integer)", "lib") + "</xsl:stylesheet>"
            )
        );
        var principal = Principal(
            "xslt4",
            "<xsl:import href=\"lib.xsl\"/>" + Tpl("atomic(xs:integer)", "[<xsl:apply-imports/>]"),
            "(1)",
            "[lib]"
        );

        var result = Validate(Builder(principal).WithResolver(resolver).BuildNow(), Instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // A circular variable read in a pattern is an error, not a non-match (draft, "Errors in Patterns"); an ordinary error is a non-match.
    [Test]
    [Arguments("XTDE0640", false, true)]
    [Arguments("XPTY0004", false, false)]
    [Arguments(null, false, false)]
    [Arguments("XPTY0004", true, true)]
    public async Task Absorb_MasksAnOrdinaryErrorOnly(string? constraint, bool uncatchable, bool passedOn)
    {
        var problem = new SchematronProblem(
            SchematronDiagnosticCodes.EvaluationFailed,
            "failed",
            default,
            constraint,
            uncatchable: uncatchable
        );
        using var run = new ProblemRun(problem);

        var status = ItemPatternAlternative.Absorb(run, QueryStatus.Problem, out var matched);

        await Assert.That(status).IsEqualTo(passedOn ? QueryStatus.Problem : QueryStatus.Ok);
        await Assert.That(matched).IsFalse();
    }

    private sealed class ProblemRun(SchematronProblem problem) : IQueryRun
    {
        public QueryStatus TryEvaluateBoolean(QueryExpression expression, in QueryFocus focus, out bool value) =>
            throw new NotSupportedException();

        public QueryStatus TryEvaluate(QueryExpression expression, in QueryFocus focus, ISequenceSink sink) =>
            throw new NotSupportedException();

        public QueryStatus TryBindVariable(int slot, QueryExpression value, in QueryFocus focus) =>
            throw new NotSupportedException();

        public void BindVariable(int slot, string value) => throw new NotSupportedException();

        public SchematronProblem GetProblem() => problem;

        public void Dispose() { }
    }

    [Test]
    public async Task Item_WithoutAMatchingRule_IsXTTE0520()
    {
        var result = Validate(Build(Principal("xslt4", Tpl("atomic(xs:integer)", "I"), "('a')", "")), Instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(string.Join("|", result.Issues.Select(i => i.Message)).Contains("XTTE0520", StringComparison.Ordinal))
            .IsTrue();
    }

    [Test]
    public async Task ItemPatterns_DoNotMatchNodes() =>
        await AssertLabels(
            Tpl("atomic(xs:anyAtomicType)", "A") + Tpl("{*}", "M") + Tpl("array(.*)", "R") + Other,
            "(b)",
            "o"
        );

    [Test]
    public async Task NodePatterns_StillMatchNodesAlongsideItemPatterns() =>
        await AssertLabels(Tpl("b", "B") + Tpl("atomic(xs:integer)", "I") + Other, "(b, 1)", "BI");

    private const string Point =
        "<xsl:record-type name=\"f:point\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>";

    private const string Point3 =
        "<xsl:record-type name=\"f:point3\" extends=\"f:point\"><xsl:field name=\"z\" as=\"xs:integer\"/></xsl:record-type>";

    private const string Other2 =
        "<xsl:record-type name=\"f:other\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>";

    [Test]
    public async Task Record_MatchesLabeledRecordsOfTheTypeOnly() =>
        await AssertLabels(
            Point + Other2 + Tpl("record(f:point)", "P") + Other,
            "(f:point(1), f:other(1), map{'x': 1}, 1)",
            "Pooo"
        );

    [Test]
    public async Task Record_MatchesSubtypes() =>
        await AssertLabels(Point + Point3 + Tpl("record(f:point)", "P") + Other, "(f:point3(1, 2))", "P");

    [Test]
    public async Task Record_DoesNotMatchNodes() =>
        await AssertLabels(Point + Tpl("record(f:point)", "P") + Other, "(b)", "o");

    [Test]
    public async Task Record_WithAPredicate_Filters() =>
        await AssertLabels(
            Point + Tpl("record(f:point)[?x gt 1]", "big") + Tpl("record(f:point)", "P"),
            "(f:point(1), f:point(2))",
            "Pbig"
        );

    [Test]
    public async Task Record_Priority_PrefersTheMoreDerivedType() =>
        await AssertLabels(
            Point + Point3 + Tpl("record(f:point3)", "3") + Tpl("record(f:point)", "P") + Other,
            "(f:point3(1, 2), f:point(1))",
            "3P"
        );

    [Test]
    public async Task Record_Priority_IsZeroForARootTypeAndQuarterForItsSubtype() =>
        await AssertLabels(
            Point
                + Point3
                + Tpl("record(f:point)", "P")
                + Tpl("record(f:point3)", "3")
                + Tpl("{*}", "M", " priority=\"0.1\""),
            "(f:point3(1, 2), f:point(1))",
            "3M"
        );

    [Test]
    public async Task Record_InAMapEntry_Nests() =>
        await AssertLabels(
            Point + Tpl("{'p': record(f:point)}", "N") + Other,
            "(map{'p': f:point(1)}, map{'p': map{'x': 1}})",
            "No"
        );

    private const string Point4 =
        "<xsl:record-type name=\"f:point4\" extends=\"f:point3\"><xsl:field name=\"w\" as=\"xs:integer\"/></xsl:record-type>";

    [Test]
    public async Task Record_Priority_GrowsWithEachLevelOfExtension() =>
        await AssertLabels(
            Point
                + Point3
                + Point4
                + Tpl("record(f:point4)", "4")
                + Tpl("record(f:point3)", "3")
                + Tpl("{*}", "M", " priority=\"0.3\""),
            "(f:point4(1, 2, 3), f:point3(1, 2))",
            "4M"
        );

    [Test]
    public async Task Record_NameWithoutAPrefix_IsRejectedWhenNotInScope() =>
        await AssertRejected("record(point)", "point");

    [Test]
    public async Task Record_NameWithAnUnboundPrefix_IsRejectedNamingIt() =>
        await AssertRejected("record(zz:point)", "zz:point");

    [Test]
    public async Task Record_WithAnInvalidPredicate_IsRejected()
    {
        var failure = BuildFailure(Principal("xslt4", Point + Tpl("record(f:point)[?x gt ]", "x"), "1", "x"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Record_InAKey_IsRejectedNamingIt()
    {
        var schema = Wrap(
            Ns
                + Point
                + "<xsl:key name=\"k\" match=\"record(f:point)\" use=\"1\"/><pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">t</assert></rule></pattern>",
            " queryBinding=\"xslt4\" schematronEdition=\"2025\" " + Xsl + " xmlns:f=\"urn:f\""
        );
        var text = string.Join("|", BuildFailure(schema).Issues.Select(i => i.Message));

        await Assert.That(text.Contains("record", StringComparison.Ordinal)).IsTrue().Because(text);
    }

    [Test]
    public async Task Record_UnknownType_IsRejectedNamingIt() => await AssertRejected("record(f:nothing)", "f:nothing");

    [Test]
    public async Task Record_OfAnItemTypeThatIsNotARecord_IsRejected() =>
        await AssertRejected("record(xs:integer)", "record");

    // ---- jnode patterns

    private const string Tree = "jtree(map{'code': 'x', 'n': 1, 'list': [1, 2], 'tags': ['a']})";

    // One child JNode of the tree by key.
    private static string Child(string key) => Tree + "/*[jkey() = '" + key + "']";

    [Test]
    public async Task JNode_ConstantSelector_MatchesTheKeyAndTheValueType() =>
        await AssertLabels(
            Tpl("jnode('code', atomic(xs:string))", "C") + Tpl("jnode('n', atomic(xs:string))", "N") + Other,
            "(" + Child("code") + ", " + Child("n") + ", " + Child("list") + ")",
            "Coo"
        );

    [Test]
    public async Task JNode_WildcardSelector_MatchesAnyKey() =>
        await AssertLabels(
            Tpl("jnode(*, atomic(xs:integer))", "I") + Tpl("jnode(*, array(atomic(xs:integer)))", "A") + Other,
            "(" + Child("code") + ", " + Child("n") + ", " + Child("list") + ", " + Child("tags") + ")",
            "oIAo"
        );

    [Test]
    public async Task JNode_SequencePatternWithOccurrence_MatchesEveryItemOfTheValue() =>
        await AssertLabels(
            Tpl("jnode(*, atomic(xs:integer)+)", "P") + Other,
            "(" + Child("code") + ", " + Child("n") + ")",
            "oP"
        );

    [Test]
    public async Task JNode_EmptySequence_MatchesAJNodeWithoutValue() =>
        await AssertLabels(
            Tpl("jnode('none', empty-sequence())", "E") + Other,
            "(jtree(map{'none': ()})/*, jtree(map{'none': 1})/*)",
            "Eo"
        );

    [Test]
    public async Task JNode_MatchesNoOtherItem() =>
        await AssertLabels(
            Tpl("jnode(*, .*)", "J") + Other,
            "(1, 'a', map{'code': 'x'}, [1], b, " + Child("n") + ")",
            "oooooJ"
        );

    [Test]
    public async Task JNode_ConstantSelector_NeverMatchesTheRoot() =>
        await AssertLabels(Tpl("jnode('code', .*)", "C") + Other, Tree, "o");

    [Test]
    public async Task JNode_Predicate_IsEvaluatedWithTheJNodeAsContext() =>
        await AssertLabels(
            Tpl("jnode(*, atomic(xs:anyAtomicType))[jkey() = 'n']", "N") + Other,
            "(" + Child("code") + ", " + Child("n") + ")",
            "oN"
        );

    [Test]
    public async Task JNode_PredicateError_IsNoMatch() =>
        await AssertLabels(Tpl("jnode(*, .*)[xs:integer(jkey()) = 1]", "J") + Other, "jtree(map{'a': 1})/*", "o");

    [Test]
    public async Task JNode_DefaultPriority_ConstantSelectorBeatsWildcard() =>
        await AssertLabels(
            Tpl("jnode(*, atomic(xs:string))", "W") + Tpl("jnode('code', atomic(xs:string))", "K"),
            Child("code"),
            "K"
        );

    [Test]
    public async Task JNode_DefaultPriority_PredicateWins() =>
        await AssertLabels(
            Tpl("jnode('code', atomic(xs:string))", "K") + Tpl("jnode(*, atomic(xs:string))[true()]", "P"),
            Child("code"),
            "P"
        );

    [Test]
    public async Task JNode_Nested_MatchesAMapValue() =>
        await AssertLabels(
            Tpl("jnode(*, {'a', *})", "M") + Other,
            "(jtree(map{'x': map{'a': 1}, 'y': map{'b': 1}})/*[jkey() = 'x'], jtree(map{'x': map{'a': 1}, 'y': map{'b': 1}})/*[jkey() = 'y'])",
            "Mo"
        );

    [Test]
    public async Task JNode_NumericSelector_MatchesAnArrayPosition() =>
        await AssertLabels(
            Tpl("jnode(2, atomic(xs:integer))", "T") + Other,
            "(jtree([5, 6])/*[jkey() = 1], jtree([5, 6])/*[jkey() = 2])",
            "oT"
        );

    [Test]
    public async Task JNode_BooleanSelector_MatchesTheKey() =>
        await AssertLabels(
            Tpl("jnode(true(), .*)", "T") + Other,
            "(jtree(map{true(): 1})/*, jtree(map{false(): 1})/*)",
            "To"
        );

    [Test]
    public async Task JNode_ValueOfTheWrongShape_IsNoMatch() =>
        await AssertLabels(
            Tpl("jnode(*, {'a'})", "M") + Tpl("jnode(*, atomic(xs:integer))", "I") + Other,
            "(" + Child("n") + ", " + Child("list") + ", " + Child("code") + ")",
            "Ioo"
        );

    [Test]
    public async Task JNode_WithSeveralValues_FailsTheSingleOccurrence() =>
        await AssertLabels(
            Tpl("jnode(*, atomic(xs:integer))", "I") + Tpl("jnode(*, atomic(xs:integer)*)", "S") + Other,
            "(" + Child("list") + ")",
            "o"
        );

    [Test]
    [Arguments("jnode(*, atomic(xs:nonesuch))", "nonesuch")]
    [Arguments("jnode(*, .*)[", "jnode")]
    [Arguments("jnode(*, .*)[$nope]", "XPST0008")]
    [Arguments("jnode(*, {$k})", "map")]
    [Arguments("jnode(*, a | atomic(xs:integer))", "atomic")]
    public async Task JNode_WithAnInvalidPart_IsRejected(string match, string mention) =>
        await AssertRejected(match, mention);

    [Test]
    public async Task JNode_OutsideOfAMatchAttribute_IsRejected()
    {
        var schema = Wrap(
            Ns
                + "<xsl:key name=\"k\" match=\"jnode(*, .)\" use=\"1\"/><pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">t</assert></rule></pattern>",
            " queryBinding=\"xslt4\" schematronEdition=\"2025\" " + Xsl + " xmlns:f=\"urn:f\""
        );
        var text = string.Join("|", BuildFailure(schema).Issues.Select(i => i.Message));

        await Assert.That(text.Contains("jnode", StringComparison.Ordinal)).IsTrue().Because(text);
    }

    [Test]
    public async Task JNode_Xslt3_IsRejected() => await AssertRejected("jnode(*, .)", "", "xslt3");

    [Test]
    [Arguments("jnode(*)")]
    [Arguments("jnode(a, .)")]
    [Arguments("jnode(*, )")]
    public async Task JNode_Malformed_IsRejected(string match) => await AssertRejected(match, "jnode");

    [Test]
    public async Task ItemPattern_InAKey_IsRejectedNamingIt()
    {
        var schema = Wrap(
            Ns
                + "<xsl:key name=\"k\" match=\"{*}\" use=\"1\"/><pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">t</assert></rule></pattern>",
            " queryBinding=\"xslt4\" schematronEdition=\"2025\" " + Xsl + " xmlns:f=\"urn:f\""
        );
        var failure = BuildFailure(schema);
        var text = string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}"));

        await Assert.That(text.Contains("map", StringComparison.Ordinal)).IsTrue().Because(text);
    }
}
