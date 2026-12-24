namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binding;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// Keyword arguments by the parameter names of Functions and Operators 4.0 (qt4cg/qtspecs commit f0c99407, 2026-12-15), one group of
/// built-in functions per test: strings, numerics, sequences, maps, arrays, higher-order functions, and nodes.
/// </summary>
public class KeywordArgumentGroupTests
{
    [Test]
    // strings
    [Arguments("string-join(('a', 'b'), separator := ',')", "a,b")]
    [Arguments("string-join(separator := '-', values := ('a', 'b'))", "a-b")]
    [Arguments("substring('abc', 2, length := 1)", "b")]
    [Arguments("substring(value := 'abcd', start := 2)", "bcd")]
    [Arguments("concat('a', 'b')", "ab")]
    [Arguments("upper-case(value := 'ab')", "AB")]
    [Arguments("replace('abc', pattern := 'b', replacement := 'x')", "axc")]
    [Arguments("tokenize('a b', pattern := ' ')", "a|b")]
    [Arguments("translate(value := 'abc', replace := 'a', with := 'x')", "xbc")]
    [Arguments("normalize-unicode(value := 'a', form := 'NFC')", "a")]
    [Arguments("string-length(value := 'abc')", "3")]
    // numerics
    [Arguments("string(round(value := 2.567, precision := 1))", "2.6")]
    [Arguments("abs(value := -3)", "3")]
    [Arguments("string(number(value := '4'))", "4")]
    [Arguments("string(math:pow(x := 2, y := 3))", "8")]
    [Arguments("format-integer(value := 5, picture := '000')", "005")]
    // sequences
    [Arguments("subsequence((1, 2, 3, 4), start := 2, length := 2)", "2|3")]
    [Arguments("subsequence(input := (1, 2, 3), start := 3)", "3")]
    [Arguments("index-of(input := (1, 2, 1), target := 1)", "1|3")]
    [Arguments("insert-before(input := (1, 3), position := 2, insert := 2)", "1|2|3")]
    [Arguments("remove(input := (1, 2, 3), positions := 2)", "1|3")]
    [Arguments("reverse(input := (1, 2))", "2|1")]
    [Arguments("distinct-values(values := (1, 1, 2))", "1|2")]
    [Arguments("head(input := (1, 2))", "1")]
    [Arguments("tail(input := (1, 2))", "2")]
    [Arguments("count(input := (1, 2))", "2")]
    [Arguments("sum(values := (1, 2), zero := 0)", "3")]
    [Arguments("deep-equal(input1 := 1, input2 := 1)", "true")]
    // higher-order
    [Arguments("for-each(input := (1, 2), action := fn($x) { $x * 2 })", "2|4")]
    [Arguments("filter(input := (1, 2, 3), predicate := fn($x) { $x > 1 })", "2|3")]
    [Arguments("fold-left(input := (1, 2, 3), init := 0, action := fn($a, $b) { $a + $b })", "6")]
    [Arguments("sort(input := (3, 1, 2))", "1|2|3")]
    // maps
    [Arguments("map:get(map := map { 'a': 1 }, key := 'a')", "1")]
    [Arguments("map:contains(map := map { 'a': 1 }, key := 'a')", "true")]
    [Arguments("map:size(map := map { 'a': 1 })", "1")]
    [Arguments("map:put(map := map {}, key := 'a', value := 2)?a", "2")]
    [Arguments("map:remove(map := map { 'a': 1 }, keys := 'a') => map:size()", "0")]
    [Arguments("map:merge(maps := (map { 'a': 1 }, map { 'b': 2 })) => map:size()", "2")]
    // arrays
    [Arguments("array:size(array := [1, 2])", "2")]
    [Arguments("array:get(array := [1, 2], position := 2)", "2")]
    [Arguments("array:append(array := [1], member := 2) => array:size()", "2")]
    [Arguments("array:subarray(array := [1, 2, 3], start := 2, length := 1)?1", "2")]
    [Arguments("array:reverse(array := [1, 2])?1", "2")]
    [Arguments("array:join(arrays := ([1], [2])) => array:size()", "2")]
    // nodes
    [Arguments("name(node := parse-xml('<a/>')/a)", "a")]
    [Arguments("local-name(node := parse-xml('<a/>')/a)", "a")]
    [Arguments("string(value := 5)", "5")]
    [Arguments("data(input := 5)", "5")]
    [Arguments("root(node := parse-xml('<a/>')/a) instance of document-node()", "true")]
    [Arguments("path(node := parse-xml('<a/>')/a)", "/Q{}a[1]")]
    [Arguments("has-children(node := parse-xml('<a><b/></a>')/a)", "true")]
    public async Task KeywordArguments_BindByTheNamesOfTheDraft(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = Compile(query, out var diagnostic)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();

        await Assert.That(Delta3Harness.Show(compiled.Evaluate(context))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string-join(('a'), seperator := ',')")]
    [Arguments("substring('abc', 2, start := 1)")]
    [Arguments("round(2.5, nope := 1)")]
    [Arguments("remove((1, 2), position := 1)")]
    [Arguments("count(items := (1, 2))")]
    [Arguments("map:get(map {}, k := 1)")]
    [Arguments("array:size(arr := [])")]
    [Arguments("name(n := ())")]
    [Arguments("for-each((1), act := fn($x) { $x })")]
    public async Task KeywordArguments_WithAnUnknownOrRepeatedName_AreStaticErrors(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = Compile(query, out var diagnostic);

        await Assert.That(compiled).IsNull();
        await Assert.That(diagnostic.QName.LocalName).IsEqualTo("XPST0017");
    }

    private static CompiledExpression Compile(string query, out XPathDiagnostic diagnostic)
    {
        _ = XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out diagnostic);
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .WithNamespace("math", "http://www.w3.org/2005/xpath-functions/math")
            .Build();
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            query,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled!;
    }
}
