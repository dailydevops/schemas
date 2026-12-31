namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// XPath 4.0: the target of a dynamic function call, an arrow, and a method call can be a sequence of function items, which are
/// called in order with the same arguments, or the empty sequence, which gives the empty sequence. XPath 3.1 and lower are unchanged.
/// </summary>
public class DynamicCallSequenceTargetTests
{
    [Test]
    [Arguments("()('two')", "string:")]
    [Arguments("let $f := (abs#1, abs#1, abs#1, abs#1) return $f[5](23.7)", "string:")]
    [Arguments("let $f := () return $f(1, 2, 3)", "string:")]
    [Arguments("let $f := (abs#1, round#1, floor#1, ceiling#1) return $f(23.7)", "string:23.7,24,23,24")]
    [Arguments(
        "(concat('one ', ?, ' three'), substring-before('one two three', ?))('two')",
        "string:one two three,one "
    )]
    [Arguments("('London' => (upper-case#1, lower-case#1, string-length#1)())", "string:LONDON,london,6")]
    [Arguments("() => ()()", "string:")]
    [Arguments("let $f := (abs#1, ceiling#1) return (-1.5, 2.5) ! $f(.)", "string:1.5,-1,2.5,3")]
    [Arguments(
        "let $r := { 'h': 3, 'w': 4, 'size': (fn($m) { $m?h }, fn($m) { $m?w }) } return $r =?> size()",
        "string:3,4"
    )]
    [Arguments("let $r := { 'h': 3 } return $r =?> perimeter()", "string:")]
    public async Task ASequenceOrTheEmptySequence_AsTheTarget_IsCalledItemByItem_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(Wrap(expression), XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("()('two')")]
    [Arguments("(abs#1, abs#1)(1)")]
    [Arguments("let $f := (abs#1, abs#1) return $f(1)")]
    [Arguments("'London' => (upper-case#1, lower-case#1)()")]
    public async Task ASequenceOrTheEmptySequence_AsTheTarget_IsXPTY0004_BeforeVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V31)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("(abs#1, 1)(1)")]
    [Arguments("(abs#1, 'f')(1)")]
    [Arguments("(abs#1, concat#2)(1)")]
    [Arguments("(abs#1, abs#1)(1, 2)")]
    [Arguments("(abs#1, abs#1)('x')")]
    public async Task ANonFunctionItemOrAWrongArityInTheSequence_IsXPTY0004_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task TheArgumentsAreEvaluatedOnce_ForASequenceOfFunctions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // An empty target calls nothing, so its arguments are not evaluated.
        await Assert.That(MapFixture.Run("()(1 idiv 0)", XPathVersion.V40)).IsEqualTo("()");
        await Assert.That(MapFixture.Code("(abs#1, abs#1)(1 idiv 0)", XPathVersion.V40)).IsEqualTo("FOAR0001");
    }

    private static string Wrap(string expression) => $"string-join(({expression}) ! string(), ',')";

    [Test]
    [Arguments("fn:regex('xyz')?MATCHES('xyz')")]
    [Arguments("fn:divide-decimals(5, 2)?remainder2(1)")]
    public async Task ACallOfAKeyThatALabeledRecordDoesNotDeclare_IsStillXPTY0004_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(expression, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }
}
