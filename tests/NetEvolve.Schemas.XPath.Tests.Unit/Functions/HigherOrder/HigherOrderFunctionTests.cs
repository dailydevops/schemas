namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow.ArrowFixture;

/// <summary>The higher-order functions of the <c>fn</c> namespace (Functions and Operators 3.1, 16) and <c>fn:sort</c>.</summary>
public class HigherOrderFunctionTests
{
    [Test]
    [Arguments("for-each(1 to 3, function($x) { $x * 2 })", "integer:2, integer:4, integer:6")]
    [Arguments("for-each((), function($x) { $x })", "()")]
    [Arguments("for-each(1 to 2, function($x) { ($x, $x) })", "integer:1, integer:1, integer:2, integer:2")]
    [Arguments("for-each(1 to 3, function($x) { () })", "()")]
    [Arguments("for-each(('a', 'b'), upper-case#1)", "string:A, string:B")]
    [Arguments("fn:for-each(1 to 2, function($x) { $x })", "integer:1, integer:2")]
    public async Task ForEach_ConcatenatesTheResultsInOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("filter(1 to 6, function($x) { $x mod 2 = 0 })", "integer:2, integer:4, integer:6")]
    [Arguments("filter((), function($x) { true() })", "()")]
    [Arguments("filter(1 to 3, function($x) { false() })", "()")]
    [Arguments("filter(('a', 'bb', 'c'), function($s) { string-length($s) = 1 })", "string:a, string:c")]
    public async Task Filter_KeepsTheItemsForWhichTheCallbackIsTrue(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("filter(1 to 4, function($x) { xs:untypedAtomic(string($x mod 2)) })", "integer:1, integer:3")]
    [Arguments("filter(1 to 3, function($x) { xs:untypedAtomic('true') })", "integer:1, integer:2, integer:3")]
    [Arguments("filter(1 to 3, function($x) { [xs:untypedAtomic('false')] })", "()")]
    public async Task Filter_AnUntypedResultOfTheCallback_IsCastToBoolean(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("filter(1 to 3, function($x) { xs:untypedAtomic('maybe') })", "FORG0001")]
    [Arguments("filter(1 to 3, function($x) { (xs:untypedAtomic('true'), xs:untypedAtomic('false')) })", "XPTY0004")]
    public async Task Filter_AnUntypedResultThatIsNoBooleanOrNotASingleValue_RaisesAnError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo(code);
    }

    [Test]
    [Arguments("filter(1 to 3, function($x) { 1 })")]
    [Arguments("filter(1 to 3, function($x) { () })")]
    [Arguments("filter(1 to 3, function($x) { (true(), false()) })")]
    [Arguments("filter(1 to 3, function($x) { 'true' })")]
    public async Task Filter_WhenTheCallbackIsNotASingleBoolean_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("fold-left(1 to 4, '', function($a, $x) { concat($a, $x) })", "string:1234")]
    [Arguments("fold-left(1 to 3, 0, function($a, $x) { $a - $x })", "integer:-6")]
    [Arguments("fold-left((), 5, function($a, $x) { $a + $x })", "integer:5")]
    [Arguments("fold-left(1 to 3, (), function($a, $x) { ($a, $x) })", "integer:1, integer:2, integer:3")]
    [Arguments("fold-right(1 to 4, '', function($x, $a) { concat($a, $x) })", "string:4321")]
    [Arguments("fold-right(1 to 3, 0, function($x, $a) { $x - $a })", "integer:2")]
    [Arguments("fold-right((), 5, function($x, $a) { $x + $a })", "integer:5")]
    [Arguments("fold-right(1 to 3, (), function($x, $a) { ($a, $x) })", "integer:3, integer:2, integer:1")]
    public async Task Folds_FollowTheirOrderWithANonCommutativeFunction(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for-each-pair(1 to 3, 10 to 20, function($a, $b) { $a + $b })", "integer:11, integer:13, integer:15")]
    [Arguments("for-each-pair(('a', 'b'), ('x', 'y', 'z'), concat#2)", "string:ax, string:by")]
    [Arguments("for-each-pair((), 1 to 3, function($a, $b) { $a })", "()")]
    [Arguments(
        "for-each-pair(1 to 2, 1 to 2, function($a, $b) { ($a, $b) })",
        "integer:1, integer:1, integer:2, integer:2"
    )]
    public async Task ForEachPair_StopsAtTheShorterSequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for-each(1 to 3, function() { 1 })")]
    [Arguments("for-each((), function($a, $b) { 1 })")]
    [Arguments("filter((), function() { true() })")]
    [Arguments("fold-left(1 to 3, 0, function($a) { $a })")]
    [Arguments("fold-right((), 0, function($a) { $a })")]
    [Arguments("for-each-pair(1, 2, function($a) { $a })")]
    [Arguments("for-each(1, 2)")]
    [Arguments("for-each(1, ())")]
    public async Task ACallbackOfTheWrongArityOrKind_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("sort((3, 1, 2))", "integer:1, integer:2, integer:3")]
    [Arguments("sort(('b', 'c', 'a'))", "string:a, string:b, string:c")]
    [Arguments("sort(())", "()")]
    [Arguments("sort((2, xs:double('NaN'), 1))", "double:NaN, integer:1, integer:2")]
    [Arguments("sort(('b', 'a'), 'http://www.w3.org/2005/xpath-functions/collation/codepoint')", "string:a, string:b")]
    [Arguments("sort(('b', 'a'), ())", "string:a, string:b")]
    [Arguments("sort(1 to 3, (), function($x) { -$x })", "integer:3, integer:2, integer:1")]
    [Arguments("sort(('bb', 'a', 'cc', 'd'), (), string-length#1)", "string:a, string:d, string:bb, string:cc")]
    [Arguments(
        "sort(('bb', 'a', 'cc', 'd'), (), function($s) { string-length($s) })",
        "string:a, string:d, string:bb, string:cc"
    )]
    [Arguments("sort(('b', 'a', 'c'), (), function($s) { () })", "string:b, string:a, string:c")]
    [Arguments("sort((1, 2, 3), (), function($x) { ($x mod 2, $x) })", "integer:2, integer:1, integer:3")]
    public async Task Sort_OrdersAscendingAndStably(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("sort((1, 'a'))", "XPTY0004")]
    [Arguments("sort((1, 2), 'http://example.org/no-such-collation')", "FOCH0002")]
    [Arguments("sort((1, 2), (), 5)", "XPTY0004")]
    [Arguments("sort((1, 2), (), function() { 1 })", "XPTY0004")]
    [Arguments("sort((1, 2), 5)", "XPTY0004")]
    public async Task Sort_ReportsItsErrors(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo(code);
    }

    [Test]
    [Arguments("apply(concat#3, ['a', 'b', 'c'])", "string:abc")]
    [Arguments("apply(function() { 7 }, [])", "integer:7")]
    [Arguments("apply(function($a) { count($a) }, [(1, 2, 3)])", "integer:3")]
    [Arguments("apply(function($a, $b) { $a - $b }, [10, 4])", "integer:6")]
    public async Task Apply_CallsTheFunctionWithTheMembersAsArguments(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("apply(concat#3, ['a', 'b'])", "FOAP0001")]
    [Arguments("apply(function() { 7 }, [1])", "FOAP0001")]
    [Arguments("apply(function($a) { $a }, [])", "FOAP0001")]
    [Arguments("apply(1, [])", "XPTY0004")]
    [Arguments("apply(concat#3, 1)", "XPTY0004")]
    [Arguments("apply(concat#3, map{})", "XPTY0004")]
    public async Task Apply_ReportsItsErrors(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo(code);
    }

    [Test]
    public async Task ForEachFilterAndFolds_AreAvailableInXPath30(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Diagnose("fn:for-each(1 to 2, function($x) { $x })", XPathVersion.V30).QName.LocalName)
            .IsNotEqualTo("XPST0017");
        await Assert
            .That(Diagnose("fn:fold-left(1 to 2, 0, function($a, $x) { $a + $x })", XPathVersion.V30).QName.LocalName)
            .IsNotEqualTo("XPST0017");
    }

    [Test]
    [Arguments("fn:sort((1, 2))")]
    [Arguments("fn:apply(function() { 1 }, ())")]
    public async Task SortAndApply_AreUnknownBeforeXPath31(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression, XPathVersion.V30).QName.LocalName).IsEqualTo("XPST0017");
    }
}
