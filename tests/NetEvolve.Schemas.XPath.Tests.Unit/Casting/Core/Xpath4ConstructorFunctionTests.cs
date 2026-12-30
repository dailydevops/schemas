namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The XPath 4.0 signatures of the xs constructor functions (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15):
/// <c>xs:T($value as xs:anyAtomicType? := .) as xs:T?</c>, so a call may leave the argument out (the context value) or name it
/// <see langword="value"/>, and <c>xs:error</c> is callable. XPath 3.1 and lower keep the one-argument form.
/// </summary>
public class Xpath4ConstructorFunctionTests
{
    // The zero-argument form takes the context value, which goes through the same conversion as an explicit argument.
    [Test]
    [Arguments("'0' ! xs:nonPositiveInteger()", "integer:0")]
    [Arguments("'-1' ! xs:negativeInteger() instance of xs:negativeInteger", "True")]
    [Arguments("'12' ! xs:integer() + 1", "13")]
    [Arguments("'2024-01-02' ! xs:date() ! string()", "2024-01-02")]
    [Arguments("'a  b' ! xs:token() ! string()", "a b")]
    [Arguments("'x' ! xs:NMTOKENS() ! string()", "x")]
    [Arguments("'5' ! xs:numeric() instance of xs:double", "True")]
    [Arguments("parse-xml('<a>7</a>')/a ! xs:integer()", "7")]
    [Arguments("[ '8' ] ! xs:integer()", "8")]
    [Arguments("xs:QName(value := 'p')  ! string()", "p")]
    [Arguments("() ! xs:integer() => count()", "0")]
    public async Task ZeroArguments_CastTheContextValue(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("xs:integer()", "XPDY0002")]
    [Arguments("'x' ! xs:integer()", "FORG0001")]
    [Arguments("(1, 2) ! xs:integer(value := (1, 2))", "XPTY0004")]
    public async Task ZeroArguments_ReportTheErrorOfTheCast(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("xs:integer(value := '5') + 1", "6")]
    [Arguments("xs:nonPositiveInteger(value := '0') instance of xs:nonPositiveInteger", "True")]
    [Arguments("xs:date(value := '2024-01-02') ! string()", "2024-01-02")]
    [Arguments("'4' ! xs:integer(value := .) + 1", "5")]
    [Arguments("xs:integer(value := ()) => count()", "0")]
    [Arguments("xs:NMTOKENS(value := 'a b') => count()", "2")]
    public async Task KeywordValue_NamesTheArgument(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("xs:integer(input := '5')")]
    [Arguments("xs:integer('5', value := '6')")]
    public async Task KeywordOtherThanValue_IsAnUnknownFunction(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPST0017");
    }

    [Test]
    [Arguments("let $f := '9' ! xs:integer#0 return $f() + 1")]
    [Arguments("let $f := '9' ! function-lookup(xs:QName('xs:integer'), 0) return $f() + 1")]
    public async Task FunctionItem_OfArityZero_ReadsTheFocusOfItsCreation(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains("10");
    }

    // XPath 3.1 and lower are unchanged: one argument, no xs:error (keyword arguments are no syntax before XPath 4.0).
    [Test]
    [Arguments("xs:integer()", XPathVersion.V31)]
    [Arguments("xs:integer()", XPathVersion.V30)]
    [Arguments("xs:integer()", XPathVersion.V20)]
    [Arguments("xs:error()", XPathVersion.V31)]
    [Arguments("xs:error(())", XPathVersion.V31)]
    public async Task EarlierVersions_AreUnchanged(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version)).IsEqualTo("XPST0017");
    }

    [Test]
    [Arguments("xs:integer('1')", XPathVersion.V31)]
    [Arguments("xs:integer('1')", XPathVersion.V20)]
    public async Task EarlierVersions_KeepTheOneArgumentForm(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version)).IsEqualTo(string.Empty);
    }

    // xs:error($value as xs:anyAtomicType? := .) as xs:error?: the empty sequence gives the empty sequence, any value is FORG0001.
    [Test]
    [Arguments("xs:error()", "XPDY0002")]
    [Arguments("23 ! xs:error()", "FORG0001")]
    [Arguments("xs:error(())", "")]
    [Arguments("xs:error(1)", "FORG0001")]
    [Arguments("xs:error(1.0)", "FORG0001")]
    [Arguments("xs:error(1e0)", "FORG0001")]
    [Arguments("xs:error('')", "FORG0001")]
    [Arguments("xs:error(xs:untypedAtomic(''))", "FORG0001")]
    [Arguments("xs:error(value := 1)", "FORG0001")]
    [Arguments("xs:error((), ())", "XPST0017")]
    [Arguments("xs:error#2", "XPST0017")]
    [Arguments("let $f := 23 ! xs:error#0 return $f()", "FORG0001")]
    public async Task Error_IsCallable(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("exists(xs:error#1)", "True")]
    [Arguments("xs:error(()) => count()", "0")]
    [Arguments("() ! xs:error() => count()", "0")]
    public async Task Error_ReturnsTheEmptySequenceForAnEmptyValue(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }
}
