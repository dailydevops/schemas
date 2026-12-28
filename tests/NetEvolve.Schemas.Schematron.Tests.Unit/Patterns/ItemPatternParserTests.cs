namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Patterns;

/// <summary>The reader of the item pattern forms of XSLT 4.0 (#2914): what it accepts, where it ends, and what it rejects.</summary>
public class ItemPatternParserTests
{
    private static string Text(string text) => text ?? throw new System.ArgumentNullException(nameof(text));

    [Test]
    [Arguments(".", "AnyItem")]
    [Arguments(" .[1]", "AnyItem")]
    [Arguments("{}", "Map")]
    [Arguments("map{}", "Map")]
    [Arguments("map (: c :) {*}", "Map")]
    [Arguments("atomic(xs:integer)", "Atomic")]
    [Arguments("array (.)", "Array")]
    [Arguments("record(p:r)", "Record")]
    [Arguments("jnode(*, .)", "JNode")]
    public async Task Classify_RecognizesTheForm(string text, string expected)
    {
        var found = ItemPatternParser.TryClassify(text, 0, out var kind);

        await Assert.That(found).IsTrue();
        await Assert.That(kind.ToString()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("a/b")]
    [Arguments("map")]
    [Arguments("array")]
    [Arguments("atomic")]
    [Arguments("p:atomic(xs:integer)")]
    [Arguments("other(1)")]
    [Arguments("./a")]
    [Arguments(". | a")]
    [Arguments("1")]
    public async Task Classify_LeavesNodePatternsAlone(string text) =>
        await Assert.That(ItemPatternParser.TryClassify(text, 0, out _)).IsFalse();

    [Test]
    [Arguments("{}")]
    [Arguments("{*}")]
    [Arguments("{'a'}")]
    [Arguments("{'a', *}")]
    [Arguments("{'a': .}")]
    [Arguments("{'a': empty-sequence()}")]
    [Arguments("{'a': atomic(xs:integer)+, 'b': array(.*), *}")]
    [Arguments("{1, -2, 3.5, .5, 1e3, 1.5E-2, 0x1F, 0b101, 1_000, - 7}")]
    [Arguments("{#a, #p:b, #Q{urn:x}c, true(), false( )}")]
    [Arguments("{\"it's\", 'say \"hi\"', 'it''s'}")]
    [Arguments("atomic(xs:integer)")]
    [Arguments("atomic ( xs:integer | Q{urn:x}t (: c :) | t )")]
    [Arguments("array(.*)[count(?*) = 1][. instance of array(*)]")]
    [Arguments(".[. = 'a]']")]
    [Arguments("record(p:r)")]
    [Arguments("jnode(*, .)")]
    public async Task Parse_AcceptsTheForm(string text)
    {
        var ok = ItemPatternParser.TryParse(Text(text), 0, out var syntax, out var message, out _);

        await Assert.That(ok).IsTrue().Because(message);
        await Assert.That(syntax.End).IsEqualTo(Text(text).Length);
    }

    [Test]
    [Arguments("{")]
    [Arguments("{'a'")]
    [Arguments("{'a' 'b'}")]
    [Arguments("{*, 'a'}")]
    [Arguments("{, 'a'}")]
    [Arguments("{'a',}")]
    [Arguments("{'a': }")]
    [Arguments("{$k}")]
    [Arguments("{'unclosed}")]
    [Arguments("{#}")]
    [Arguments("{#1a}")]
    [Arguments("{#Q{urn:x}}")]
    [Arguments("{#Q{urn:x}")]
    [Arguments("{-}")]
    [Arguments("{1e}")]
    [Arguments("{1e+}")]
    [Arguments("{0x}")]
    [Arguments("{0b}")]
    [Arguments("{tru()}")]
    [Arguments("{true(}")]
    [Arguments("{true}")]
    [Arguments("atomic(")]
    [Arguments("atomic()")]
    [Arguments("atomic(xs:integer xs:string)")]
    [Arguments("atomic(xs:integer |)")]
    [Arguments("atomic(1)")]
    [Arguments("array(")]
    [Arguments("array()")]
    [Arguments("array(.) [")]
    [Arguments("array(.*) [1")]
    [Arguments("record(")]
    [Arguments("jnode(")]
    [Arguments("jnode(*)")]
    [Arguments("jnode(a, .)")]
    [Arguments("jnode(*, )")]
    [Arguments("jnode(*, .) [")]
    public async Task Parse_RejectsWhatIsNotTheForm(string text) =>
        await Assert.That(ItemPatternParser.TryParse(text, 0, out _, out _, out _)).IsFalse();

    [Test]
    [Arguments("jnode(*, .)", true, "")]
    [Arguments("jnode( 'code' , atomic(xs:string)+ )", false, "'code'")]
    [Arguments("jnode(-1, empty-sequence())", false, "-1")]
    [Arguments("jnode(#p:k, {'a', *})[1]", false, "#p:k")]
    public async Task Parse_JNode_ReadsSelectorAndValuePattern(string text, bool wildcard, string selector)
    {
        var parsed = ItemPatternParser.TryParse(Text(text), 0, out var syntax, out _, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(syntax.Wildcard).IsEqualTo(wildcard);
        await Assert.That(syntax.Selector?.Text ?? string.Empty).IsEqualTo(selector);
        await Assert.That(syntax.Member).IsNotNull();
        await Assert.That(syntax.End).IsEqualTo(Text(text).Length);
    }

    [Test]
    public async Task Parse_NotAnItemPattern_IsRejected() =>
        await Assert.That(ItemPatternParser.TryParse("a/b", 0, out _, out _, out _)).IsFalse();

    [Test]
    public async Task Parse_StopsAfterThePredicates()
    {
        const string Text = "atomic(xs:integer)[. gt 1] | b";

        var ok = ItemPatternParser.TryParse(Text, 0, out var syntax, out _, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(Text.Substring(syntax.End).Trim()).IsEqualTo("| b");
        await Assert.That(syntax.Predicates.Count).IsEqualTo(1);
        await Assert.That(syntax.Predicates[0].Text).IsEqualTo(". gt 1");
    }

    [Test]
    public async Task Parse_MapEntries_KeepKeysValuesAndTheWildcard()
    {
        const string Text = "{'a': atomic(xs:integer)+, #p:b, 'c': **, *}";

        var ok = ItemPatternParser.TryParse(Text, 0, out var syntax, out _, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(syntax.Wildcard).IsTrue();
        await Assert.That(syntax.Entries.Count).IsEqualTo(3);
        await Assert.That(syntax.Entries[0].Key.Text).IsEqualTo("'a'");
        await Assert.That(syntax.Entries[0].Value!.Occurrence).IsEqualTo('+');
        await Assert.That(syntax.Entries[1].Key.Text).IsEqualTo("#p:b");
        await Assert.That(syntax.Entries[1].Value).IsNull();
        await Assert.That(syntax.Entries[2].Value!.IsSplit).IsFalse();
        await Assert.That(syntax.Entries[2].Value!.Pattern.Text).IsEqualTo("**");
    }

    [Test]
    [Arguments("empty-sequence()", true, "", '\0')]
    [Arguments(" empty-sequence ( ) ", true, "", '\0')]
    [Arguments("b*", false, "b*", '\0')]
    [Arguments("atomic(xs:integer)", false, "atomic(xs:integer)", '\0')]
    [Arguments("atomic(xs:integer) ?", false, "atomic(xs:integer)", '?')]
    [Arguments(".+", false, ".", '+')]
    [Arguments("{'a'}[?a] *", false, "{'a'}[?a]", '*')]
    public async Task ParseSequence_SplitsTheIndicatorOfAnItemPattern(
        string text,
        bool empty,
        string pattern,
        char occurrence
    )
    {
        var ok = ItemPatternParser.TryParseSequence(
            Text(text),
            0,
            text.Length,
            out var sequence,
            out var message,
            out _
        );

        await Assert.That(ok).IsTrue().Because(message);
        await Assert.That(sequence.IsEmpty).IsEqualTo(empty);
        await Assert.That(sequence.Pattern.Text ?? string.Empty).IsEqualTo(pattern);
        await Assert.That(sequence.Occurrence).IsEqualTo(occurrence);
    }

    [Test]
    [Arguments("")]
    [Arguments("  ")]
    [Arguments("atomic(xs:integer) x")]
    [Arguments("atomic(xs:integer)+ x")]
    [Arguments("atomic(xs:integer)+ +")]
    [Arguments("atomic(")]
    public async Task ParseSequence_RejectsWhatIsNotOne(string text) =>
        await Assert
            .That(ItemPatternParser.TryParseSequence(Text(text), 0, text.Length, out _, out _, out _))
            .IsFalse();

    [Test]
    [Arguments("(a [)", 0, -1)]
    [Arguments("(a)", 0, 2)]
    [Arguments("[(: ) :) ]", 0, 9)]
    [Arguments("{')'}", 0, 4)]
    [Arguments("(]", 0, -1)]
    [Arguments("(", 0, -1)]
    [Arguments("('a)", 0, -1)]
    [Arguments("(: x", 0, -1)]
    public async Task FindClosing_SkipsStringsAndComments(string text, int open, int expected) =>
        await Assert.That(ItemPatternParser.FindClosing(text, open)).IsEqualTo(expected);
}
