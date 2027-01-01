namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Lookup;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow.ArrowFixture;

/// <summary>The postfix and unary lookup operators (XPath 3.1, 3.11.3) on maps and arrays.</summary>
public class LookupOperatorTests
{
    [Test]
    [Arguments("map{'a':1,'b':2}?a", "integer:1")]
    [Arguments("map{'a':1,'b':2}?b", "integer:2")]
    [Arguments("map{'a':1}?z", "()")]
    [Arguments("map{1:'x'}?1", "string:x")]
    [Arguments("map{'a':(1,2)}?a", "integer:1, integer:2")]
    [Arguments("map{'a':()}?a", "()")]
    [Arguments("[10,20,30]?2", "integer:20")]
    [Arguments("[(1,2),3]?1", "integer:1, integer:2")]
    [Arguments("[10,20,30]?3", "integer:30")]
    public async Task APostfixKey_ReadsTheMapEntryOrTheArrayMember(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map{'a':1,'b':2}?('b','a','z')", "integer:2, integer:1")]
    [Arguments("[10,20,30]?(3,1)", "integer:30, integer:10")]
    [Arguments("[10,20,30]?(1 to 2)", "integer:10, integer:20")]
    [Arguments("[10,20,30]?([2])", "integer:20")]
    [Arguments("map{'a':1}?(())", "()")]
    [Arguments("[10,20,30]?(())", "()")]
    [Arguments("map{'a':1}?('a'[1])", "integer:1")]
    [Arguments("[10,20]?(xs:untypedAtomic('2'))", "integer:20")]
    [Arguments("[10,20]?(xs:int(1))", "integer:10")]
    public async Task AParenthesizedKey_IsAtomizedAndMayYieldSeveralKeys(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map{'a':1}?*", "integer:1")]
    [Arguments("count(map{'a':1,'b':2,'c':3}?*)", "integer:3")]
    [Arguments("[1,(2,3),(),4]?*", "integer:1, integer:2, integer:3, integer:4")]
    [Arguments("[]?*", "()")]
    [Arguments("map{}?*", "()")]
    public async Task TheWildcard_ReturnsEveryValueOrMemberInOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(map{'a':1}, map{'a':2}, map{'b':3})?a", "integer:1, integer:2")]
    [Arguments("([1,2], [3,4])?2", "integer:2, integer:4")]
    [Arguments("(map{'a':1}, [5,6])?1", "integer:5")]
    [Arguments("([1,2], [3])?*", "integer:1, integer:2, integer:3")]
    [Arguments("()?a", "()")]
    [Arguments("map{'a':[1,2]}?a?2", "integer:2")]
    [Arguments("map{'a':map{'b':7}}?a?b", "integer:7")]
    public async Task ALookupOverASequence_ConcatenatesTheResultsInOrder(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map{'a':1,'b':2} ! ?b", "integer:2")]
    [Arguments("[7,8] ! ?2", "integer:8")]
    [Arguments("[1,2,3] ! ?*", "integer:1, integer:2, integer:3")]
    [Arguments("map{'a':1,'b':2} ! ?('b','a')", "integer:2, integer:1")]
    [Arguments("(map{'a':1}, map{'a':3})[?a = 3] ! ?a", "integer:3")]
    [Arguments("(map{'a':1}, map{'a':3})!(?a + 1)", "integer:2, integer:4")]
    public async Task AUnaryLookup_ReadsTheContextItem(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("?a")]
    [Arguments("?1")]
    [Arguments("?*")]
    [Arguments("?('a')")]
    public async Task AUnaryLookupWithoutAContextItem_RaisesXpdy0002(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("XPDY0002");
    }

    [Test]
    [Arguments("?a")]
    [Arguments("?*")]
    [Arguments("?('a')")]
    public async Task AUnaryLookupWithoutAContextValue_RaisesXpdy0002_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression, XPathVersion.V40).QName.LocalName).IsEqualTo("XPDY0002");
    }

    [Test]
    [Arguments("1?a")]
    [Arguments("'x'?1")]
    [Arguments("parse-xml('<a/>')?a")]
    [Arguments("(map{'a':1}, 5)?a")]
    [Arguments("upper-case#1?a")]
    [Arguments("1 ! ?a")]
    [Arguments("1?*")]
    public async Task AnOperandThatIsNeitherAMapNorAnArray_RaisesXpty0004(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("[1,2]?a")]
    [Arguments("[1,2]?('a')")]
    [Arguments("[1,2]?(1.5)")]
    [Arguments("[1,2]?(1.0e0)")]
    public async Task ANonIntegerKeyOnAnArray_RaisesXpty0004(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("[1,2]?3")]
    [Arguments("[1,2]?0")]
    [Arguments("[1,2]?(-1)")]
    [Arguments("[1,2]?(1,3)")]
    [Arguments("[]?1")]
    public async Task AnArrayIndexOutOfBounds_RaisesFoay0001(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose(expression).QName.LocalName).IsEqualTo("FOAY0001");
    }

    [Test]
    public async Task TheLookupOperators_AreRejectedBeforeXPath31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Diagnose("map{'a':1}?a", XPathVersion.V30).QName.LocalName).IsNotEmpty();
    }
}
