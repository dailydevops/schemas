namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The higher-order functions that Functions and Operators 4.0 adds to the <c>fn</c> namespace (qt4cg/qtspecs commit f0c99407, 2026-12-15).
/// Each one is visible in XPath 4.0 only; the changed signatures of the existing functions are covered by
/// <see cref="Xpath4ChangedSignatureTests"/>.
/// </summary>
public class Xpath4HigherOrderFunctionTests
{
    [Test]
    [Arguments("while-do", 3, 3)]
    [Arguments("do-until", 3, 3)]
    [Arguments("every", 1, 2)]
    [Arguments("some", 1, 2)]
    [Arguments("index-where", 2, 2)]
    [Arguments("take-while", 2, 2)]
    [Arguments("drop-while", 2, 2)]
    [Arguments("partition", 2, 2)]
    [Arguments("scan", 3, 3)]
    [Arguments("highest", 1, 3)]
    [Arguments("lowest", 1, 3)]
    [Arguments("sort-by", 2, 2)]
    [Arguments("sort-with", 2, 2)]
    [Arguments("partial-apply", 2, 2)]
    [Arguments("op", 1, 1)]
    [Arguments("transitive-closure", 2, 2)]
    [Arguments("function-annotations", 1, 1)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 5; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V20)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V30)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
            await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("while-do(1, function($x) { false() }, function($x) { $x })")]
    [Arguments("do-until(1, function($x) { $x }, function($x) { true() })")]
    [Arguments("every((1, 2))")]
    [Arguments("some((1, 2))")]
    [Arguments("index-where((1, 2), boolean#1)")]
    [Arguments("take-while((1, 2), boolean#1)")]
    [Arguments("drop-while((1, 2), boolean#1)")]
    [Arguments("partition((1, 2), function($p, $n) { true() })")]
    [Arguments("scan((1, 2), 0, op('+'))")]
    [Arguments("highest((1, 2))")]
    [Arguments("lowest((1, 2))")]
    [Arguments("sort-by((2, 1), map {})")]
    [Arguments("sort-with((2, 1), op('-'))")]
    [Arguments("partial-apply(concat#2, map {})")]
    [Arguments("op('+')")]
    [Arguments("transitive-closure((), function($n) { () })")]
    [Arguments("function-annotations(concat#2)")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("while-do(2, fn { . <= 100 }, fn { . * . })", "integer:256")]
    [Arguments("while-do(1, function($n, $pos) { $pos <= 10 }, function($n, $pos) { $n * $pos })", "integer:3628800")]
    [Arguments(
        "string-join(while-do(1 to 9, function($v) { head($v) < 5 }, function($v) { tail($v) }) ! string(), ',')",
        "string:5,6,7,8,9"
    )]
    [Arguments("while-do(7, function($x) { false() }, function($x) { $x + 1 })", "integer:7")]
    [Arguments("while-do(7, function($x) { () }, function($x) { $x + 1 })", "integer:7")]
    [Arguments("while-do(0, function($n) { $n < 3 }, function() { 3 })", "integer:3")]
    public async Task WhileDo_RepeatsTheActionWhileThePredicateHolds(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "string-join(do-until((), function($v, $pos) { $v, $pos * $pos }, function($v) { foot($v) > 50 }) ! string(), ',')",
        "string:1,4,9,16,25,36,49,64"
    )]
    [Arguments("do-until(1, function($x) { $x + 1 }, function($x) { true() })", "integer:2")]
    [Arguments("do-until(0, function($x) { $x + 1 }, function($x) { if ($x ge 3) then true() else () })", "integer:3")]
    [Arguments("do-until(0, function($x, $pos) { $x + $pos }, function($x, $pos) { $pos = 4 })", "integer:10")]
    public async Task DoUntil_RunsTheActionBeforeTheFirstTest(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("while-do(1, function($x) { true() }, function($x) { $x })")]
    [Arguments("do-until(1, function($x) { $x }, function($x) { false() })")]
    public async Task Loops_ThatNeverEnd_StopAtTheWorkBudget(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = MapFixture.TryCompile(expression, out _, XPathVersion.V40)!;
        using var context = new XPathEvaluationContext();
        context.WorkBudget = new XPathWorkBudget(1000);
        string code;
        try
        {
            _ = compiled.Evaluate(context);
            code = string.Empty;
        }
        catch (XPathException exception)
        {
            code = exception.Diagnostic.Code;
        }

        await Assert.That(code).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    [Arguments("filter(1 to 4, function($i) { xs:untypedAtomic(string($i mod 2)) })", "integer:1, integer:3")]
    [Arguments("every((1, 2), function($i) { xs:untypedAtomic('true') })", "boolean:True")]
    [Arguments("some((1, 2), function($i) { [xs:untypedAtomic('false')] })", "boolean:False")]
    [Arguments("take-while(1 to 4, function($i) { xs:untypedAtomic(string($i lt 3)) })", "integer:1, integer:2")]
    [Arguments("index-where((5, 6, 7), function($i) { xs:untypedAtomic(string($i = 6)) })", "integer:2")]
    [Arguments("array:index-where([5, 6, 7], function($i) { xs:untypedAtomic(string($i = 7)) })", "integer:3")]
    public async Task Predicate_AnUntypedResultOfTheCallback_IsCastToBoolean(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("filter(1 to 3, function($i) { xs:untypedAtomic('maybe') })", "FORG0001")]
    [Arguments("filter(1 to 3, function($i) { 'true' })", "XPTY0004")]
    [Arguments("every(1 to 3, function($i) { (true(), false()) })", "XPTY0004")]
    public async Task Predicate_ABadResultOfTheCallback_RaisesAnError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("every(())", "boolean:True")]
    [Arguments("every((1 = 1, 2 = 2, 3 = 4))", "boolean:False")]
    [Arguments("every((), boolean#1)", "boolean:True")]
    [Arguments("every((1, 3, 7), fn { . mod 2 = 1 })", "boolean:True")]
    [Arguments("every(-5 to +5, fn { . ge 0 })", "boolean:False")]
    [Arguments("every((1, 2, 3), function($i, $p) { $p <= 3 })", "boolean:True")]
    [Arguments("every((1, 2), function($i) { () })", "boolean:False")]
    [Arguments("some(())", "boolean:False")]
    [Arguments("some((1 = 1, 2 = 2, 3 = 4))", "boolean:True")]
    [Arguments("some((0, 1))", "boolean:True")]
    [Arguments("some((1, 3, 7), fn { . mod 2 = 0 })", "boolean:False")]
    [Arguments("some((5, 6), function($i, $p) { $p = 2 })", "boolean:True")]
    [Arguments("some((1, 2), function($i) { () })", "boolean:False")]
    public async Task EveryAndSome_TestThePredicate_WithTheDefaultBoolean(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("every((1, 2), function($i) { 'yes' })")]
    [Arguments("some((1, 2), function($i, $p, $q) { true() })")]
    [Arguments("every((1, 2), 3)")]
    public async Task EveryAndSome_WhenThePredicateIsWrong_RaiseXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("index-where((), boolean#1)", "()")]
    [Arguments("index-where((0, 4, 9), boolean#1) ! string()", "string:2, string:3")]
    [Arguments(
        "index-where(1 to 10, fn { . mod 2 = 0 }) ! string()",
        "string:2, string:4, string:6, string:8, string:10"
    )]
    [Arguments("index-where(('a', 'b', 'c'), function($i, $p) { $p = 2 })", "integer:2")]
    [Arguments("take-while(10 to 20, fn { . le 12 }) ! string()", "string:10, string:11, string:12")]
    [Arguments("count(take-while(10 to 20, fn { . lt 100 }))", "integer:11")]
    [Arguments("take-while((), boolean#1)", "()")]
    [Arguments("take-while(1 to 9, function($i, $p) { $p le 3 }) ! string()", "string:1, string:2, string:3")]
    [Arguments("take-while(1 to 5, function($i) { if ($i < 3) then true() else () }) ! string()", "string:1, string:2")]
    [Arguments("drop-while(10 to 15, fn { . le 12 }) ! string()", "string:13, string:14, string:15")]
    [Arguments("count(drop-while(10 to 20, fn { . lt 100 }))", "integer:0")]
    [Arguments("count(drop-while(10 to 20, fn { . gt 100 }))", "integer:11")]
    [Arguments("drop-while((), boolean#1)", "()")]
    [Arguments("drop-while(1 to 5, function($i, $p) { $p le 2 }) ! string()", "string:3, string:4, string:5")]
    public async Task IndexWhereTakeWhileAndDropWhile_FollowThePredicate(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "partition(('Anita', 'Anne', 'Barbara', 'Catherine', 'Christine'), function($p, $n) { substring(head($p), 1, 1) ne substring($n, 1, 1) }) ! array:size(.)",
        "integer:2, integer:1, integer:2"
    )]
    [Arguments("partition((), function($p, $n) { true() })", "()")]
    [Arguments("partition((1, 2, 3), function($p, $n) { false() }) ! array:size(.)", "integer:3")]
    [Arguments(
        "partition(1 to 7, function($p, $n, $pos) { $pos mod 3 = 1 }) ! array:size(.)",
        "integer:3, integer:3, integer:1"
    )]
    [Arguments("partition((1, 2, 3), function($p, $n) { true() }) ! array:size(.)", "integer:1, integer:1, integer:1")]
    [Arguments("partition((1, 2, 3, 4), function($p, $n) { $n = 3 })[2]?* ! string()", "string:3, string:4")]
    [Arguments("partition((1, 2, 3), function($p, $n) { () }) ! array:size(.)", "integer:3")]
    public async Task Partition_SplitsTheInputIntoArrays(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "scan((150, -60, -40, 300, -25), 0, op('+'))?1 ! string()",
        "string:0, string:150, string:90, string:50, string:350, string:325"
    )]
    [Arguments("count(scan((), 'x', op('||')))", "integer:1")]
    [Arguments("scan((), 'x', op('||'))?*", "string:x")]
    [Arguments(
        "scan(1 to 2, (), function($a, $i) { $a, $i }) ! count(array:get(., 1))",
        "integer:0, integer:1, integer:2"
    )]
    [Arguments(
        "scan(('usr', 'local'), '', function($path, $step) { $path || '/' || $step })?1 ! string()",
        "string:, string:/usr, string:/usr/local"
    )]
    [Arguments(
        "scan(('a', 'b'), 0, function($acc, $item, $pos) { $acc + $pos })?1 ! string()",
        "string:0, string:1, string:3"
    )]
    public async Task Scan_ReturnsOneSingleMemberArrayPerStep(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("highest(('red', 'green', 'blue'), (), string-length#1)", "string:green")]
    [Arguments("highest(('a', 'bb', 'cc'), (), string-length#1)", "string:bb, string:cc")]
    [Arguments("highest(())", "()")]
    [Arguments("highest((1, 3, 2, 3)) ! string()", "string:3, string:3")]
    [Arguments("highest(1 to 3, (), fn { -. })", "integer:1")]
    [Arguments("highest(('a', 'b'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint')", "string:b")]
    [Arguments("highest((xs:untypedAtomic('9'), xs:untypedAtomic('10'))) ! string()", "string:10")]
    [Arguments("lowest(('red', 'green', 'blue'), (), string-length#1)", "string:red")]
    [Arguments("lowest((2, 1, 3, 1)) ! string()", "string:1, string:1")]
    [Arguments("lowest(())", "()")]
    [Arguments("lowest((xs:untypedAtomic('9'), xs:untypedAtomic('10'))) ! string()", "string:9")]
    [Arguments("lowest(('b', 'a'))", "string:a")]
    public async Task HighestAndLowest_ReturnTheItemsWithTheExtremeKey(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("sort((xs:untypedAtomic('9'), xs:untypedAtomic('10')))[last()] ! string()", "string:9")]
    public async Task Sort_StillOrdersUntypedKeysAsStrings_ThoughHighestOrdersThemAsNumbers(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("highest((1, 'a'))")]
    [Arguments("lowest((1, 'a'))")]
    public async Task HighestAndLowest_WhenTheKeysCannotBeCompared_RaiseXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("string-join(sort-by((3, 1, 2), map { 'order': 'descending' }) ! string(), ',')", "string:3,2,1")]
    [Arguments("string-join(sort-by((3, 1, 2), ()) ! string(), ',')", "string:1,2,3")]
    [Arguments("string-join(sort-by((3, 1, 2), map {}) ! string(), ',')", "string:1,2,3")]
    [Arguments("string-join(sort-by(('bb', 'a', 'ccc'), map { 'key': string-length#1 }), ',')", "string:a,bb,ccc")]
    [Arguments(
        "string-join(sort-by(('ab', 'aa', 'b'), (map { 'key': fn { substring(., 1, 1) } }, map { 'key': fn { substring(., 2, 1) } })), ',')",
        "string:aa,ab,b"
    )]
    [Arguments(
        "string-join(sort-by(('a', 'B'), map { 'collation': 'http://www.w3.org/2005/xpath-functions/collation/codepoint' }), ',')",
        "string:B,a"
    )]
    [Arguments(
        "string-join(sort-by((1, -2, 3), map { 'key': abs#1, 'order': 'descending' }) ! string(), ',')",
        "string:3,-2,1"
    )]
    [Arguments("sort-by((), map {})", "()")]
    public async Task SortBy_OrdersByTheSortKeyDefinitions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("sort-by((1, 2), map { 'order': 'sideways' })")]
    [Arguments("sort-by((1, 2), 3)")]
    [Arguments("sort-by((1, 'a'), map {})")]
    public async Task SortBy_WhenADefinitionIsWrong_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments(
        "string-join(sort-with((1, 4, 6, 5, 3), function($a, $b) { $a - $b }) ! string(), ',')",
        "string:1,3,4,5,6"
    )]
    [Arguments("string-join(sort-with((1, 4, 6, 5, 3), op('-')) ! string(), ',')", "string:1,3,4,5,6")]
    [Arguments(
        "string-join(sort-with((1, 4, 6, 5, 3), function($a, $b) { $b - $a }) ! string(), ',')",
        "string:6,5,4,3,1"
    )]
    [Arguments(
        "string-join(sort-with(('b2', 'a2', 'a1'), (function($a, $b) { compare(substring($a, 1, 1), substring($b, 1, 1)) }, compare#2)), ',')",
        "string:a1,a2,b2"
    )]
    [Arguments(
        "string-join(sort-with((1, -2, 5, 10, -12, 8), function($a, $b) { abs($a) - abs($b) }) ! string(), ',')",
        "string:1,-2,5,8,10,-12"
    )]
    [Arguments("sort-with((), op('-'))", "()")]
    public async Task SortWith_OrdersByTheComparators(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("sort-with((1, 2), ())")]
    [Arguments("sort-with((1, 2), function($a, $b) { 'x' })")]
    [Arguments("sort-with((1, 2), function($a, $b, $c) { 0 })")]
    public async Task SortWith_WhenTheComparatorsAreWrong_RaiseXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("partial-apply(concat#3, map { 2: '-' })('a', 'b')", "string:a-b")]
    [Arguments("partial-apply(concat#2, map {})('a', 'b')", "string:ab")]
    [Arguments("partial-apply(concat#2, map { 0: 'x', 3: 'y', 1: 'a' })('b')", "string:ab")]
    [Arguments("partial-apply(upper-case#1, map { 1: 'a' })()", "string:A")]
    [Arguments("function-arity(partial-apply(concat#3, map { 2: '-' }))", "integer:2")]
    [Arguments("function-arity(partial-apply(concat#3, map { 1: 'a', 2: 'b', 3: 'c' }))", "integer:0")]
    [Arguments("empty(function-name(partial-apply(concat#3, map { 2: '-' })))", "boolean:True")]
    [Arguments(
        "partial-apply(dateTime#2, map { 2: xs:time('00:00:00') })(xs:date('2025-03-01')) ! string()",
        "string:2025-03-01T00:00:00"
    )]
    [Arguments("partial-apply(function($a, $b) { $a - $b }, map { 1: 10 })(3)", "integer:7")]
    public async Task PartialApply_BindsTheNamedArguments(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("partial-apply(concat#3, 'x')")]
    [Arguments("partial-apply(upper-case#1, map { 1: 3 })()")]
    public async Task PartialApply_WhenAnArgumentIsWrong_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("op('+')(1, 2)", "integer:3")]
    [Arguments("op('-')(5, 2)", "integer:3")]
    [Arguments("op('*')(5, 2)", "integer:10")]
    [Arguments("op('div')(7, 2)", "decimal:3.5")]
    [Arguments("op('idiv')(7, 2)", "integer:3")]
    [Arguments("op('mod')(7, 2)", "integer:1")]
    [Arguments("op('=')(1, (1, 2))", "boolean:True")]
    [Arguments("op('!=')(1, 1)", "boolean:False")]
    [Arguments("op('<')(1, 2)", "boolean:True")]
    [Arguments("op('<=')(2, 2)", "boolean:True")]
    [Arguments("op('>')(1, 2)", "boolean:False")]
    [Arguments("op('>=')(1, 2)", "boolean:False")]
    [Arguments("op('eq')(1, 1)", "boolean:True")]
    [Arguments("op('ne')(1, 1)", "boolean:False")]
    [Arguments("op('lt')(1, 2)", "boolean:True")]
    [Arguments("op('le')(3, 2)", "boolean:False")]
    [Arguments("op('gt')(3, 2)", "boolean:True")]
    [Arguments("op('ge')(3, 2)", "boolean:True")]
    [Arguments("op('and')(true(), false())", "boolean:False")]
    [Arguments("op('or')(true(), false())", "boolean:True")]
    [Arguments("op('||')('a', 'b')", "string:ab")]
    [Arguments("op(',')(1, 2)", "integer:1, integer:2")]
    [Arguments("op('but with')(parts-of-dateTime(xs:date('2026-09-13')), map { 'year': 3000 })?year", "integer:3000")]
    [Arguments("op('but with')(parts-of-dateTime(xs:date('2026-09-13')), map { 'year': 3000 })?month", "integer:9")]
    [Arguments("op('to')(1, 3) ! string()", "string:1, string:2, string:3")]
    [Arguments("op('otherwise')((), 3)", "integer:3")]
    [Arguments("op('union')(1 to 0, ()) ! string()", "()")]
    [Arguments(
        "for-each-pair(21 to 25, 1 to 5, op('+')) ! string()",
        "string:22, string:24, string:26, string:28, string:30"
    )]
    [Arguments(
        "for-each-pair(21 to 25, 1 to 5, op('-')) ! string()",
        "string:20, string:20, string:20, string:20, string:20"
    )]
    public async Task Op_ReturnsTheFunctionOfTheOperator(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('is')($d/b, $d/b)", "boolean:True")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('is-not')($d/b, $d/c)", "boolean:True")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('<<')($d/b, $d/c)", "boolean:True")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('>>')($d/b, $d/c)", "boolean:False")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('precedes')($d/b, $d/c)", "boolean:True")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('follows')($d/b, $d/c)", "boolean:False")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('precedes-or-is')($d/b, $d/b)", "boolean:True")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return op('follows-or-is')($d/b, $d/c)", "boolean:False")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return count(op('|')($d/b, $d/c))", "integer:2")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return count(op('union')($d/b, $d/c))", "integer:2")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return count(op('except')($d/*, $d/c))", "integer:1")]
    [Arguments("let $d := parse-xml('<a><b/><c/></a>')/a return count(op('intersect')($d/*, $d/c))", "integer:1")]
    public async Task Op_ReturnsTheFunctionOfTheNodeOperators(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("op('plus')")]
    [Arguments("op('')")]
    [Arguments("op(1)")]
    public async Task Op_WhenTheOperatorIsNotSupported_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("op('but with')(1, map { })")]
    [Arguments("op('but with')(map { 'a': 1 }, map { 'a': 3 })")]
    [Arguments("op('but with')(map { }, ())")]
    [Arguments("op('but with')((map { }, map { }), map { })")]
    public async Task Op_ButWithOfAnOperandThatIsNoSingleMap_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("function-arity(op('+'))", "integer:2")]
    public async Task Op_ReturnsAFunctionOfArityTwo(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "let $d := parse-xml('<r><p><q><s/></q><t/></p></r>')/r return string-join(transitive-closure($d/p, function($n) { $n/* }) ! name(), ',')",
        "string:q,s,t"
    )]
    [Arguments(
        "let $d := parse-xml('<r><p><q/></p></r>')/r return string-join(transitive-closure($d, function($n) { $n/* }) ! name(), ',')",
        "string:p,q"
    )]
    [Arguments("count(transitive-closure((), function($n) { () }))", "integer:0")]
    [Arguments(
        "let $d := parse-xml('<r><a/><b/></r>')/r return count(transitive-closure($d/a, function($n) { $n/parent::*/* }))",
        "integer:2"
    )]
    [Arguments(
        "let $d := parse-xml('<r><p/></r>')/r return string-join(transitive-closure($d/p, function($n) { $n/parent::*, $n/parent::* }) ! name(), ',')",
        "string:r"
    )]
    [Arguments(
        "let $d := parse-xml('<r><p/></r>')/r return count(transitive-closure($d/p, function($n) { $n/parent::*/p, $n/parent::* }))",
        "integer:2"
    )]
    public async Task TransitiveClosure_ReturnsTheNodesReachableInDocumentOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("let $d := parse-xml('<a><b/></a>')/a return transitive-closure($d, function($n) { 1 })")]
    [Arguments("transitive-closure(1, function($n) { () })")]
    public async Task TransitiveClosure_WhenAStepOrTheStartIsNoNode_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("count(function-annotations(concat#2))", "integer:0")]
    [Arguments("count(function-annotations(function($a) { $a }))", "integer:0")]
    public async Task FunctionAnnotations_OfAFunctionWithoutAnnotations_IsEmpty(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("highest(('a', 'bb', 'cc'), key := string-length#1)", "string:bb, string:cc")]
    [Arguments("lowest(input := ('a', 'bb'), key := string-length#1)", "string:a")]
    [Arguments("every((1, 2), predicate := function($i) { $i > 0 })", "boolean:True")]
    [Arguments("some(input := (1, 2), predicate := function($i) { $i > 1 })", "boolean:True")]
    [Arguments("for-each(input := 1 to 2, action := function($i, $p) { $i + $p })", "integer:2, integer:4")]
    [Arguments("filter(input := 1 to 4, predicate := function($i, $p) { $p > 2 })", "integer:3, integer:4")]
    [Arguments("fold-left(input := 1 to 3, init := 0, action := op('+'))", "integer:6")]
    [Arguments(
        "while-do(input := 1, predicate := function($x) { $x < 5 }, action := function($x) { $x + 1 })",
        "integer:5"
    )]
    [Arguments(
        "do-until(input := 1, action := function($x) { $x + 1 }, predicate := function($x) { $x >= 5 })",
        "integer:5"
    )]
    [Arguments("count(partition(input := 1 to 4, split-when := function($p, $i) { $i = 3 }))", "integer:2")]
    [Arguments("sort-by(input := (2, 1), keys := map { 'order': 'ascending' }) ! string()", "string:1, string:2")]
    [Arguments(
        "sort-with(input := (1, 2), comparators := function($a, $b) { $b - $a }) ! string()",
        "string:2, string:1"
    )]
    [Arguments("partial-apply(function := concat#2, arguments := map { 1: 'a' })('b')", "string:ab")]
    [Arguments("op(operator := '+')(1, 2)", "integer:3")]
    [Arguments("map:get(map := map { 'a': 1 }, key := 'b', default := 5)", "integer:5")]
    public async Task KeywordArguments_UseTheParameterNamesOfTheDraft(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }
}
