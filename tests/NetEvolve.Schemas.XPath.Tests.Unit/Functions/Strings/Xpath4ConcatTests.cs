namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:concat</c> under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407): any number of arguments from none on,
/// each one a sequence of atomic items that contributes all its items. XPath 3.1 and lower keep two or more single items.
/// </summary>
public class Xpath4ConcatTests
{
    [Test]
    [Arguments("concat()", "string:")]
    [Arguments("concat(())", "string:")]
    [Arguments("concat('a')", "string:a")]
    [Arguments("concat(('a', 'b'))", "string:ab")]
    [Arguments("concat('a', ('b', 'c', 'd'))", "string:abcd")]
    [Arguments("concat(('a', 'b'), ('c', 'd', 'e'), (), 'f')", "string:abcdef")]
    [Arguments("concat(1 to 5)", "string:12345")]
    [Arguments("concat#0()", "string:")]
    [Arguments("concat#1(())", "string:")]
    [Arguments("concat#1('a')", "string:a")]
    [Arguments("concat#1(('a', 'b'))", "string:ab")]
    [Arguments("concat#2('a', ('b', 'c', 'd'))", "string:abcd")]
    [Arguments("concat#4(('a', 'b'), ('c', 'd', 'e'), (), 'f')", "string:abcdef")]
    [Arguments("concat#1(1 to 5)", "string:12345")]
    [Arguments("concat('x', 1, 2.5, true())", "string:x12.5true")]
    public async Task Concat_JoinsAllItemsOfAllArguments_InXPath40(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("concat#5(('a', 'b'), ('c', 'd', 'e'), (), 'f')", "XPTY0004")]
    public async Task Concat_RaisesTheErrorsOfTheDraft_InXPath40(
        string query,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    [Arguments("concat()", "XPST0017")]
    [Arguments("concat('a')", "XPST0017")]
    [Arguments("concat('a', 'b', 'c')", "")]
    [Arguments("concat(('a', 'b'), 'c')", "XPTY0004")]
    [Arguments("concat('a', ('b', 'c'))", "XPTY0004")]
    public async Task Concat_IsUnchanged_InXPath31(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo(code);
    }

    [Test]
    [Arguments("fn:concat(values := ?) instance of function(xs:anyAtomicType*) as xs:string")]
    [Arguments("fn:concat#0 instance of function() as xs:string")]
    [Arguments(
        "fn:concat#3 instance of function(xs:anyAtomicType*, xs:anyAtomicType*, xs:anyAtomicType*) as xs:string"
    )]
    public async Task Concat_ReportsTheDeclaredSignature_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Registry_ResolvesTwoOrMoreArguments_BeforeXPath40(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 4; arity++)
        {
            await Assert.That(Delta3Harness.TryResolve("concat", arity, out _, version)).IsEqualTo(arity >= 2);
        }
    }

    [Test]
    public async Task Registry_ResolvesEveryArity_InXPath40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 4; arity++)
        {
            await Assert.That(Delta3Harness.TryResolve("concat", arity, out var function, XPathVersion.V40)).IsTrue();
            await Assert.That(function!.MaxArity).IsEqualTo(int.MaxValue);
        }
    }
}
