namespace NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The type <c>xs:error</c> (XPath 4.0, qt4cg/qtspecs commit f0c99407): it has no value, so <c>xs:error?</c> and <c>xs:error*</c> are
/// <c>empty-sequence()</c>, and <c>xs:error</c> and <c>xs:error+</c> match nothing. A cast to it never succeeds for a value, and XPath 3.1 and lower
/// do not know the name.
/// </summary>
public class ErrorTypeTests
{
    [Test]
    [Arguments("() instance of xs:error?", "True")]
    [Arguments("() instance of xs:error*", "True")]
    [Arguments("() instance of xs:error", "False")]
    [Arguments("() instance of xs:error+", "False")]
    [Arguments("1 instance of xs:error?", "False")]
    [Arguments("(1, 2) instance of xs:error*", "False")]
    [Arguments("'a' instance of xs:error", "False")]
    [Arguments("xs:error(()) instance of xs:error?", "True")]
    [Arguments("(() instance of (xs:error | xs:integer)?)", "True")]
    [Arguments("1 instance of (xs:error | xs:integer)", "True")]
    public async Task InstanceOf_MatchesOnlyTheEmptySequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("() treat as xs:error?", "0")]
    [Arguments("() treat as xs:error*", "0")]
    public async Task TreatAs_AcceptsTheEmptySequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"count({expression})")).Contains(expected);
    }

    [Test]
    [Arguments("1 treat as xs:error", "XPDY0050")]
    [Arguments("1 treat as xs:error?", "XPDY0050")]
    [Arguments("() treat as xs:error", "XPDY0050")]
    [Arguments("() treat as xs:error+", "XPDY0050")]
    [Arguments("fn:error() treat as xs:error", "FOER0000")]
    public async Task TreatAs_RaisesForAnyOtherValue(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("xs:error#1 instance of function(xs:anyAtomicType?) as xs:error?", "True")]
    [Arguments("xs:error#1 instance of function(xs:anyAtomicType?) as empty-sequence()", "True")]
    [Arguments("xs:error#1 instance of function(xs:anyAtomicType?) as xs:error", "False")]
    [Arguments("function() as empty-sequence() { () } instance of function() as xs:error?", "True")]
    [Arguments("function() as empty-sequence() { () } instance of function() as xs:error*", "True")]
    [Arguments("function() as xs:error? { () } instance of function() as empty-sequence()", "True")]
    [Arguments("function() as xs:error? { () } instance of function() as xs:integer?", "True")]
    [Arguments("function() as xs:integer { 1 } instance of function() as xs:error?", "False")]
    [Arguments("function() as xs:error { fn:error() } instance of function() as xs:integer", "True")]
    public async Task FunctionTypes_TreatTheErrorTypeAsTheEmptySequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("let $x as xs:error? := () return count($x)", "0")]
    [Arguments("let $x as xs:error* := () return count($x)", "0")]
    [Arguments("(function($x as xs:error?) as xs:error? { $x })(()) => count()", "0")]
    public async Task VariablesAndParameters_AcceptTheEmptySequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("let $x as xs:error? := 1 return $x", "XPTY0004")]
    [Arguments("let $x as xs:error := () return $x", "XPTY0004")]
    [Arguments("(function($x as xs:error) { 1 })(())", "XPTY0004")]
    [Arguments("(function($x as xs:error?) { 1 })(1)", "XPTY0004")]
    [Arguments("(function() as xs:error? { 1 })()", "XPTY0004")]
    public async Task VariablesAndParameters_RejectAnyValue(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("() cast as xs:error?", "0")]
    public async Task CastAs_GivesTheEmptySequenceForAnEmptyOperand(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"count({expression})")).Contains(expected);
    }

    [Test]
    [Arguments("() cast as xs:error", "XPTY0004")]
    [Arguments("(1, 2) cast as xs:error", "XPTY0004")]
    [Arguments("(1, 2) cast as xs:error?", "XPTY0004")]
    [Arguments("1 cast as xs:error", "FORG0001")]
    [Arguments("1 cast as xs:error?", "FORG0001")]
    [Arguments("'boo' cast as xs:error", "FORG0001")]
    [Arguments("xs:untypedAtomic('x') cast as xs:error", "FORG0001")]
    [Arguments("xs:error(1) cast as xs:error", "FORG0001")]
    [Arguments("xs:error(()) cast as xs:error", "XPTY0004")]
    [Arguments("fn:error() cast as xs:error", "FOER0000")]
    public async Task CastAs_RaisesForAValueAndForAMissingOperand(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("() castable as xs:error?", "True")]
    [Arguments("() castable as xs:error", "False")]
    [Arguments("xs:error(()) castable as xs:error", "False")]
    [Arguments("xs:error(()) castable as xs:error?", "True")]
    [Arguments("1 castable as xs:error", "False")]
    [Arguments("1 castable as xs:error?", "False")]
    [Arguments("'x' castable as xs:error?", "False")]
    [Arguments("(1, 2) castable as xs:error?", "False")]
    public async Task CastableAs_IsTrueOnlyForTheEmptySequenceWithTheOptionalMarker(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).Contains(expected);
    }

    [Test]
    [Arguments("xs:error(1) castable as xs:error", "FORG0001")]
    [Arguments("fn:error() castable as xs:error", "FOER0000")]
    [Arguments("fn:error() instance of xs:error", "FOER0000")]
    [Arguments("xs:error(1) instance of xs:error", "FORG0001")]
    public async Task AnErrorOfTheOperand_Propagates(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    // The name stays unknown before XPath 4.0, as before.
    [Test]
    [Arguments("() instance of xs:error?", XPathVersion.V31)]
    [Arguments("() treat as xs:error?", XPathVersion.V31)]
    [Arguments("() cast as xs:error?", XPathVersion.V31)]
    [Arguments("() castable as xs:error?", XPathVersion.V31)]
    [Arguments("() cast as xs:error?", XPathVersion.V20)]
    [Arguments("() instance of xs:error?", XPathVersion.V20)]
    public async Task BeforeXPath40_TheTypeIsUnknown(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version)).IsEqualTo("XPST0051");
    }

    [Test]
    [Arguments("() instance of xs:erro?")]
    [Arguments("() cast as xs:errors?")]
    public async Task AnotherName_StaysUnknown(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo("XPST0051");
    }
}
