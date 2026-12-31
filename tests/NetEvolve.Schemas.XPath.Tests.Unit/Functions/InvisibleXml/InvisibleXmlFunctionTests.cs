namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.InvisibleXml;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary><c>fn:invisible-xml</c> (Functions and Operators 4.0, draft; Invisible XML 1.0).</summary>
public class InvisibleXmlFunctionTests
{
    private const string LimitError = "error:{urn:netevolve:schemas:xpath}XP0011";
    private const string State = "Q{http://invisiblexml.org/NS}state";
    private const string DateGrammar = """
        date = year, -'-', month, -'-', day .
        year = d, d, d, d .
        month = '0', d | '1', ['0'|'1'|'2'] .
        day = ['0'|'1'|'2'], d | '3', ['0'|'1'] .
        -d = ['0'-'9'] .
        """;

    private static string Run(string expression) => DocumentsHarness.Run(expression, version: XPathVersion.V40);

    // An XPath string literal for any text.
    private static string Q(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    // The serialization of the parse result of an input, without the XML declaration.
    private static string Parse(string grammar, string input, string options = "map{}") =>
        Run($"serialize(invisible-xml({Q(grammar)}, {options})({Q(input)}), map{{'omit-xml-declaration': true()}})");

    private static string StateOf(string grammar, string input, string options = "map{}") =>
        Run($"invisible-xml({Q(grammar)}, {options})({Q(input)})/*/@{State} ! string()");

    [Test]
    public async Task Function_IsUnknownBeforeXPath40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(DocumentsHarness.Run("invisible-xml('s = \"a\".')", version: XPathVersion.V31))
            .IsEqualTo("error:XPST0017");
    }

    [Test]
    public async Task Signature_IsOneStringToItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml() instance of fn(xs:string) as item()")).IsEqualTo("true");
        await Assert.That(Run("invisible-xml(()) instance of function(*)")).IsEqualTo("true");
        await Assert.That(Run("function-arity(invisible-xml('s = \"a\".'))")).IsEqualTo("1");
    }

    [Test]
    public async Task SpecExample_SingleLetter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Parse("S=A. A='a'.", "a")).IsEqualTo("<S><A>a</A></S>");
    }

    [Test]
    public async Task SpecExample_Failure_HasTheFailedState(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"let $r := invisible-xml('S=A. A=\"a\".')('b') return $r/*/@{State} = 'failed'"))
            .IsEqualTo("true");
    }

    [Test]
    public async Task SpecExample_FailOnError_RaisesFOIX0002(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("invisible-xml('S=A. A=\"a\".', map{'fail-on-error': true()})('b')"))
            .IsEqualTo("error:FOIX0002");
    }

    [Test]
    public async Task DateGrammar_ParsesADate(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Parse(DateGrammar, "2023-10-31"))
            .IsEqualTo("<date><year>2023</year><month>10</month><day>31</day></date>");
    }

    [Test]
    public async Task DateGrammar_RejectsAnImpossibleDay(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(StateOf(DateGrammar, "2023-10-32")).IsEqualTo("failed");
    }

    [Test]
    public async Task XmlGrammar_AnElementIsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar =
            "<ixml><rule name='date'><alt><nonterminal name='year'/><literal tmark='-' string='-'/><nonterminal name='month'/></alt></rule>"
            + "<rule name='year'><alt><nonterminal name='d'/><nonterminal name='d'/></alt></rule>"
            + "<rule name='month'><alt><literal string='0'/><nonterminal name='d'/></alt><alt><literal string='1'/><inclusion><member string='0'/><member string='1'/></inclusion></alt></rule>"
            + "<rule mark='-' name='d'><alt><inclusion><member from='0' to='9'/></inclusion></alt></rule></ixml>";

        await Assert
            .That(
                Run(
                    $"serialize(invisible-xml(parse-xml({Q(grammar)})/ixml)('23-10'), map{{'omit-xml-declaration': true()}})"
                )
            )
            .IsEqualTo("<date><year>23</year><month>10</month></date>");
    }

    [Test]
    public async Task XmlGrammar_ARuleWithoutAnAlt_IsInvalid(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("invisible-xml(parse-xml(\"<ixml><rule name='s'/></ixml>\"))('')"))
            .IsEqualTo("error:FOIX0001");
    }

    [Test]
    public async Task XmlGrammar_AnEmptyAlt_ParsesTheEmptyInput(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    "serialize(invisible-xml(parse-xml(\"<ixml><rule name='s'><alt/></rule></ixml>\")/*)(''), map{'omit-xml-declaration': true()})"
                )
            )
            .IsEqualTo("<s/>");
    }

    [Test]
    public async Task IxmlGrammar_IsParsedByTheEmptyGrammarArgument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml()('s = \"a\".')//rule/@name ! string()")).IsEqualTo("s");
        await Assert
            .That(Run("deep-equal(invisible-xml()('s = \"a\".'), invisible-xml(())('s = \"a\".'))"))
            .IsEqualTo("true");
        await Assert.That(Run($"invisible-xml()('not a grammar')/*/@{State} ! string()")).IsEqualTo("failed");
    }

    [Test]
    [Arguments("(((((", "false")]
    [Arguments("(((((", "true")]
    public async Task BadGrammar_IsFOIX0001(string grammar, string failOnError, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"invisible-xml({Q(grammar)}, map{{'fail-on-error': {failOnError}()}})"))
            .IsEqualTo("error:FOIX0001");
    }

    [Test]
    [Arguments("S: T.")] // undefined nonterminal
    [Arguments("S: 'a'. S: 'b'.")] // duplicate rule
    [Arguments("S: ['z'-'a'].")] // empty range
    [Arguments("S: #110000.")] // not a character
    [Arguments("S: [Xx].")] // unknown class
    [Arguments("")] // no rule
    public async Task StaticGrammarErrors_AreFOIX0001(string grammar, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"invisible-xml({Q(grammar)})")).IsEqualTo("error:FOIX0001");
    }

    [Test]
    [Arguments("S:.", "-", "failed")]
    public async Task BadInput_ReturnsTheFailedDocument(
        string grammar,
        string input,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(StateOf(grammar, input)).IsEqualTo(expected);
        await Assert.That(StateOf(grammar, input, "map{'fail-on-error': false()}")).IsEqualTo(expected);
    }

    [Test]
    public async Task BadInput_WithFailOnError_IsFOIX0002(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml('S:.', map{'fail-on-error': true()})('-')")).IsEqualTo("error:FOIX0002");
    }

    [Test]
    [Arguments("'maybe'")]
    [Arguments("()")]
    [Arguments("(true(), false())")]
    public async Task FailOnError_MustBeOneBoolean(string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"invisible-xml('S:.', map{{'fail-on-error': {value}}})('-')"))
            .IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task UnknownOption_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml('S:.', map{'nope': 1})")).IsEqualTo("error:XPTY0004");
    }

    [Test]
    [Arguments("S: 'a', B. -B: 'b'.", "ab", "<S>ab</S>")] // a hidden nonterminal keeps its text
    [Arguments("S: A. ^A: 'a'.", "a", "<S><A>a</A></S>")]
    [Arguments("S: -A. A: 'a'.", "a", "<S>a</S>")] // a mark on the reference
    [Arguments("S: ^A, -B. A: 'a'. B: 'b'.", "ab", "<S><A>a</A>b</S>")]
    [Arguments("S: @A. A: 'a'.", "a", "<S A=\"a\"/>")]
    [Arguments("S: @A, B. A: 'a'. B: 'b'.", "ab", "<S A=\"a\"><B>b</B></S>")]
    [Arguments("S: -'a', 'b'.", "ab", "<S>b</S>")] // a hidden literal
    [Arguments("S: ^'a', 'b'.", "ab", "<S>ab</S>")]
    [Arguments("S: 'a'.", "a", "<S>a</S>")]
    [Arguments("S: \"a\", 'b'.", "ab", "<S>ab</S>")]
    [Arguments("S: #61, #62.", "ab", "<S>ab</S>")] // hex characters
    [Arguments("S: [L]+.", "abc", "<S>abc</S>")] // a Unicode category
    [Arguments("S: ~['a'; 'b']+.", "xyz", "<S>xyz</S>")] // an exclusion
    [Arguments("S: ['a'-'c'; #64]+.", "abdc", "<S>abdc</S>")] // a range and a hex member
    [Arguments("S: 'a'*.", "", "<S/>")]
    [Arguments("S: 'a'*.", "aaa", "<S>aaa</S>")]
    [Arguments("S: 'a'?, 'b'.", "b", "<S>b</S>")]
    [Arguments("S: ('a'; 'b'), 'c'.", "bc", "<S>bc</S>")] // a group and the ; alternative
    [Arguments("S = 'a' | 'b' .", "b", "<S>b</S>")]
    [Arguments("S: A++-','. -A: ['0'-'9'].", "1,2,3", "<S>123</S>")] // a separator, hidden
    [Arguments("S: (A, ',')**(' ', -'#'). A: ['0'-'9'].", "", "<S/>")]
    [Arguments("S: +'x', 'a'.", "a", "<S>xa</S>")] // an insertion
    [Arguments("S: 'a', +'x'.", "a", "<S>ax</S>")]
    [Arguments("S: -'a', +'x'.", "a", "<S>x</S>")]
    [Arguments("S: A. A: +'x'.", "", "<S><A>x</A></S>")] // a nullable rule with content
    [Arguments("{ a comment } S: 'a'.", "a", "<S>a</S>")]
    [Arguments("S: 'a'.\nT: 'b'.", "a", "<S>a</S>")] // the first rule is the start rule
    [Arguments("S: 'a&''b'.", "a&'b", "<S>a&amp;'b</S>")] // a doubled quote, and escaping on output
    [Arguments("S: 'a<'.", "a<", "<S>a&lt;</S>")]
    [Arguments("S: ['\U0001F600']+.", "\U0001F600\U0001F600", "<S>\U0001F600\U0001F600</S>")] // astral characters
    [Arguments("S: ~[]+.", "\U0001F600a", "<S>\U0001F600a</S>")]
    [Arguments("S: A. A: 'a', A | .", "aaa", "<S><A>a<A>a<A>a<A/></A></A></A></S>")] // a right recursion
    public async Task Grammar_ProducesTheDocumentOfThePrefix(
        string grammar,
        string input,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Parse(grammar, input)).IsEqualTo(expected);
    }

    [Test]
    public async Task Ambiguity_IsMarkedOnTheRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar = "S: A | B. A: 'a'. B: 'a'.";

        await Assert.That(StateOf(grammar, "a")).IsEqualTo("ambiguous");
        await Assert.That(Run($"count(invisible-xml({Q(grammar)})('a')/S/*)")).IsEqualTo("1");
    }

    [Test]
    public async Task AnUnambiguousParse_HasNoState(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(StateOf("S: A. A: 'a'.", "a")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ADuplicateAttribute_IsAFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar = "S: @A, @A. A: 'a'.";

        await Assert.That(StateOf(grammar, "aa")).IsEqualTo("failed");
        await Assert
            .That(Run($"invisible-xml({Q(grammar)}, map{{'fail-on-error': true()}})('aa')"))
            .IsEqualTo("error:FOIX0002");
    }

    [Test]
    public async Task ACharacterThatXmlCannotHold_IsAFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The insertion of U+0001 is no XML character.
        await Assert.That(StateOf("S: +#1.", string.Empty)).IsEqualTo("failed");
    }

    [Test]
    public async Task WhitespaceCharacters_AreKept_AndLineEndsAreNormalized(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    $"string(invisible-xml({Q("S: ~[]+.")})({Q("a\tb\nc\rd")})) = codepoints-to-string((97, 9, 98, 10, 99, 10, 100))"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    $"string(invisible-xml({Q("S: @A. A: ~[]+.")})({Q("a\tb\nc\rd")})/S/@A) = codepoints-to-string((97, 9, 98, 10, 99, 10, 100))"
                )
            )
            .IsEqualTo("true");
    }

    [Test]
    public async Task ACyclicGrammar_Terminates(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"string(invisible-xml({Q("S: S | 'a'.")})('a')/S)")).IsEqualTo("a");
        await Assert.That(StateOf("S: S | 'a'.", "a")).IsEqualTo("ambiguous");
        await Assert.That(Parse("S: S, 'a' | .", "aa")).IsEqualTo("<S><S><S/>a</S>a</S>");
    }

    [Test]
    public async Task NestedSeparatedRepetitions_DoNotExplode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar =
            "S: ((((((((((('a'++'b')++'c')++'d')++'e')++'f')++'g')++'h')++'i')++'j')++'k')++'l')++'m'.";

        await Assert.That(StateOf(grammar, new string('a', 200))).IsEqualTo("failed");
        await Assert.That(StateOf(grammar, "abababab")).IsEqualTo("failed");
        await Assert.That(StateOf(grammar, "a")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ADeepRightRecursion_ThatFits_Parses(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"count(invisible-xml({Q("S: 'a', S | 'a'.")})({Q(new string('a', 200))})//S)"))
            .IsEqualTo("200");
    }

    [Test]
    public async Task ADeepRecursion_BeyondTheDepthLimit_IsALimitError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"invisible-xml({Q("S: 'a', S | 'a'.")})({Q(new string('a', 300))})"))
            .IsEqualTo(LimitError);
        await Assert
            .That(Run($"invisible-xml({Q("S: 'a', S | 'a'.")})({Q(new string('a', 20_000))})"))
            .IsEqualTo(LimitError);
    }

    [Test]
    public async Task AHighlyAmbiguousGrammar_EndsInALimitError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"invisible-xml({Q("S: S, S | 'a' | .")})({Q(new string('a', 1_500))})"))
            .IsEqualTo(LimitError);
        await Assert
            .That(
                Run(
                    $"invisible-xml({Q("S: S, S | 'a' | .")}, map{{'fail-on-error': false()}})({Q(new string('a', 1_500))})"
                )
            )
            .IsEqualTo(LimitError);
    }

    [Test]
    public async Task ALimitBreach_IsNotAParseFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The input matches the grammar, so a "failed" document or FOIX0002 would be wrong.
        await Assert
            .That(
                Run(
                    $"invisible-xml({Q("S: S, S | 'a' | .")}, map{{'fail-on-error': true()}})({Q(new string('a', 1_500))})"
                )
            )
            .IsEqualTo(LimitError);
    }

    [Test]
    public async Task ParsingFunctions_AreIndependent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    $"let $p := invisible-xml({Q("S: ['a'-'z']+.")}) return string-join(('ab', 'cd', 'x1') ! string(($p(.)/*/@{State}, $p(.)/S)[1]), '|')"
                )
            )
            .IsEqualTo("ab|cd|failed");
    }

    [Test]
    public async Task SystemProperty_ReportsTheSupport(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("system-properties()?(#supports-invisible-xml)")).IsEqualTo("true");
    }

    [Test]
    public async Task TheWorkBudgetOfTheContext_IsCharged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(500) };

        await Assert
            .That(
                DocumentsHarness.Run(
                    $"invisible-xml({Q("S: 'a'+.")})({Q(new string('a', 5_000))})",
                    context,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("error:{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    public async Task ACanceledEvaluation_StopsTheParse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert
            .That(() =>
                DocumentsHarness.Run(
                    $"invisible-xml({Q("S: 'a'+.")})({Q(new string('a', 50_000))})",
                    context,
                    XPathVersion.V40
                )
            )
            .Throws<OperationCanceledException>();
    }

    // A0: A1, A1. A1: A2, A2. ... : the chart shares the empty items, but the derivation that it stands for has 2^40 nodes.
    private static string Doubling(string mark)
    {
        var grammar = new System.Text.StringBuilder("A0: A1, A1.\n");
        for (var i = 1; i < 40; i++)
        {
            _ = grammar
                .Append(mark)
                .Append('A')
                .Append(i)
                .Append(": A")
                .Append(i + 1)
                .Append(", A")
                .Append(i + 1)
                .Append(".\n");
        }

        return grammar.Append(mark).Append("A40: +'x'.").ToString();
    }

    [Test]
    [Arguments("")]
    [Arguments("-")]
    public async Task AnExponentialDerivation_EndsInALimitError(string mark, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"invisible-xml({Q(Doubling(mark))})('')")).IsEqualTo(LimitError);
    }

    [Test]
    public async Task InsertionsThatMultiply_EndInALimitError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var grammar = "S: (~[], +'" + new string('x', 100_000) + "')*.";

        await Assert.That(Run($"invisible-xml({Q(grammar)})({Q(new string('a', 5_000))})")).IsEqualTo(LimitError);
    }

    [Test]
    public async Task ALargeCharacterSet_IsMatchedByBinarySearch(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var members = new System.Text.StringBuilder();
        for (var i = 0; i < 100_000; i++)
        {
            _ = members.Append(char.ConvertFromUtf32(0x20000 + (2 * i)));
        }

        var grammar = "S: ['" + members + "']+.";
        var input = members.ToString();

        await Assert.That(Run($"string-length(string(invisible-xml({Q(grammar)})({Q(input)})))")).IsEqualTo("100000");
        await Assert.That(StateOf(grammar, char.ConvertFromUtf32(0x20001))).IsEqualTo("failed");
    }

    [Test]
    public async Task ARootNamedFail_IsAResult_NotAFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar = "fail: @a, 'b'. a: 'x'.";

        await Assert.That(Parse(grammar, "xb", "map{'fail-on-error': true()}")).IsEqualTo("<fail a=\"x\">b</fail>");
        await Assert
            .That(Parse("fail: A | B. A: 'a'. B: 'a'.", "a", "map{'fail-on-error': true()}"))
            .Contains("ixml:state=\"ambiguous\"");
    }

    [Test]
    public async Task AmbiguityThroughEmptyProductions_IsReported(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(StateOf("S: A. A: | B. B: .", string.Empty)).IsEqualTo("ambiguous");
    }

    [Test]
    public async Task AnAttributeNamedXmlns_IsAFailure(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(StateOf("S: @xmlns. xmlns: 'a'.", "a")).IsEqualTo("failed");
    }

    [Test]
    public async Task ThePrologAndDottedNames_AreAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Parse("ixml version \"1.0\". S: 'a'.", "a")).IsEqualTo("<S>a</S>");
        await Assert.That(Parse("ixml: 'a'.", "a")).IsEqualTo("<ixml>a</ixml>");
        await Assert.That(Parse("S: a.b. a.b: 'x'.", "x")).IsEqualTo("<S><a.b>x</a.b></S>");
    }

    [Test]
    [Arguments("S: ['a';].")] // a set does not end with a separator
    [Arguments("S: 'a'.T: 'b'.")] // rules are separated by spacing
    [Arguments("S: #fdd0.")] // a noncharacter
    [Arguments("S: #d800.")] // a surrogate
    public async Task MoreStaticGrammarErrors_AreFOIX0001(string grammar, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"invisible-xml({Q(grammar)})")).IsEqualTo("error:FOIX0001");
    }

    [Test]
    public async Task TheNotationParser_WritesTheXmlRepresentation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml()('s: [Lu].')//member/@code ! string()")).IsEqualTo("Lu");
        await Assert
            .That(Run("invisible-xml()('s: [#41-#5a; \"a\"-\"c\"].')//member/@from ! string()"))
            .IsEqualTo("#41|a");
        await Assert.That(Run("invisible-xml()('s: -t. t: #61.')//literal/@hex ! string()")).IsEqualTo("61");
        await Assert.That(StateOf("s: 'a'?.", string.Empty, "map{}")).IsEqualTo(string.Empty);
        await Assert.That(Run($"invisible-xml()('')/*/@{State} ! string()")).IsEqualTo("failed");
    }

    // The notation parser writes the XML representation; a grammar read back from it must parse like the text.
    [Test]
    [Arguments("S: 'a', B. -B: 'b'.", "ab")]
    [Arguments("S: ^A, -B. A: 'a'. B: 'b'.", "ab")]
    [Arguments("S: @A, B. A: 'a'. B: 'b'.", "ab")]
    [Arguments("S: -'a', ^'b'.", "ab")]
    [Arguments("S: #61, #62.", "ab")]
    [Arguments("S: [L]+.", "abc")]
    [Arguments("S: ~['a'; 'b']+.", "xyz")]
    [Arguments("S: ['a'-'c'; #64; #65-#66; Lu]+.", "abdfE")]
    [Arguments("S: ['\"'; '&'; '<'; #1-#8]+.", "\"&<")]
    [Arguments("S: 'a'*, 'b'?.", "aab")]
    [Arguments("S: ('a'; 'b'), 'c'.", "bc")]
    [Arguments("S: A++-','. -A: ['0'-'9'].", "1,2,3")]
    [Arguments("S: (A, ',')**(' ', -'#'). A: ['0'-'9'].", "")]
    [Arguments("S: +'x', 'a', +#79.", "a")]
    [Arguments("S: 'a&\"<>'.", "a&\"<>")]
    public async Task XmlRepresentation_RoundTrips(string grammar, string input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expected = Parse(grammar, input);
        var roundTrip = Run(
            $"serialize(invisible-xml(invisible-xml()({Q(grammar)})/ixml)({Q(input)}), map{{'omit-xml-declaration': true()}})"
        );

        await Assert.That(roundTrip).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<ixml xmlns='urn:x'><rule name='s'><alt/></rule></ixml>")] // not the ixml element
    [Arguments("<ixml><thing/></ixml>")]
    [Arguments("<ixml>text</ixml>")]
    [Arguments("<ixml><rule><alt/></rule></ixml>")] // no name
    [Arguments("<ixml><rule name='s' mark='x'><alt/></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><nonterminal name='s'/></rule></ixml>")] // a term outside an alt
    [Arguments("<ixml><rule name='s'><alt><nonterminal/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><literal/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><literal hex='110000'/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><literal hex='zz'/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><thing/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><option/></alt></rule></ixml>")]
    [Arguments(
        "<ixml><rule name='s'><alt><option><literal string='a'/><literal string='b'/></option></alt></rule></ixml>"
    )]
    [Arguments("<ixml><rule name='s'><alt><inclusion><thing/></inclusion></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><inclusion><member/></inclusion></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><inclusion><member from='ab' to='c'/></inclusion></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><inclusion><member from='z' to='a'/></inclusion></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><inclusion><member code='Xx'/></inclusion></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><alts><thing/></alts></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><alts/></alt></rule></ixml>")]
    [Arguments("<ixml><rule name='s'><alt><literal tmark='@' string='a'/></alt></rule></ixml>")]
    public async Task InvalidXmlGrammar_IsFOIX0001(string grammar, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"invisible-xml(parse-xml({Q(grammar)})/*)")).IsEqualTo("error:FOIX0001");
    }

    [Test]
    public async Task XmlGrammar_AcceptsEveryTermAndIgnoresComments(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar =
            "<ixml><comment>c</comment><!-- x --><?pi?><rule name='s' mark='^'><alt>"
            + "<repeat1><literal string='a'/><sep><literal hex='2c'/></sep></repeat1>"
            + "<option><nonterminal name='t' mark='-'/></option>"
            + "<repeat0><inclusion tmark='-'><member string='z'/><member hex='7a'/></inclusion></repeat0>"
            + "<alts><alt><insertion string='!'/></alt><alt><insertion hex='3f'/></alt></alts>"
            + "</alt></rule><rule name='t'><alt><literal tmark='^' string='b'/></alt></rule></ixml>";

        await Assert
            .That(
                Run(
                    $"serialize(invisible-xml(parse-xml({Q(grammar)})/ixml)('a,abzz'), map{{'omit-xml-declaration': true()}})"
                )
            )
            .Contains(">a,ab!</s>");
    }

    [Test]
    public async Task ANonXmlGrammarType_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("invisible-xml(1)")).IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run("invisible-xml(xs:untypedAtomic(\"S: 'a'.\"))('a') instance of document-node()"))
            .IsEqualTo("true");
    }

    [Test]
    [Arguments("S: 'a")] // a string is not closed
    [Arguments("S: 'a\nb'.")] // a line break in a string
    [Arguments("S: { open 'a'.")] // a comment is not closed
    [Arguments("S 'a'.")] // no colon
    [Arguments("S: 'a'")] // no end of rule
    [Arguments("S: 'a',.")] // a term is missing
    [Arguments("S: @'a'.")] // an attribute mark on a literal
    [Arguments("S: +.")] // an insertion without a string
    [Arguments("S: ['a'-].")] // a range without an end
    [Arguments("S: ['a'-'bc'].")] // a range end that is no character
    [Arguments("S: ['ab'-'c'].")] // a range start that is no character
    [Arguments("S: [+].")] // a bad member
    [Arguments("S: ['a' 'b'].")] // no separator
    [Arguments("S: #.")] // no hex digits
    [Arguments("S: #1100000.")] // beyond the range
    [Arguments("S: ('a'.")] // no closing parenthesis
    [Arguments("S: ~'a'.")] // an exclusion without a set
    [Arguments("ixml version \"1.0\" S: 'a'.")] // the prolog needs a period
    [Arguments("1: 'a'.")] // no name
    public async Task SyntaxErrors_AreFOIX0001(string grammar, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"invisible-xml({Q(grammar)})")).IsEqualTo("error:FOIX0001");
    }

    [Test]
    public async Task DeeplyNestedGroups_AreALimitError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var grammar = "S: " + new string('(', 150) + "'a'" + new string(')', 150) + ".";

        await Assert.That(Run($"invisible-xml({Q(grammar)})")).IsEqualTo(LimitError);
    }

    [Test]
    public async Task FailureDocument_HoldsThePosition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string grammar = "S: 'a', 'b'.";

        await Assert.That(Run($"invisible-xml({Q(grammar)})('ax')/*/pos ! string()")).IsEqualTo("1");
        await Assert.That(Run($"invisible-xml({Q(grammar)})('a')/*/message ! exists(.)")).IsEqualTo("true");
        await Assert.That(Run($"invisible-xml({Q("S: 'a', #a, 'b'.")})('a\nx')/*/line ! string()")).IsEqualTo("2");
        await Assert.That(Run($"invisible-xml({Q(grammar)})('\ud800')")).IsEqualTo("doc");
    }
}
