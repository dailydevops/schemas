namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// The prefix of the name of a caught error (<c>$err:code</c>), and the empty enclosed expressions of XQuery 3.1 in the try and catch clauses.
/// </summary>
public class CaughtErrorNameTests
{
    private const string Errors = "declare namespace err = \"http://www.w3.org/2005/xqt-errors\"; ";

    private static (string Value, string Code) Run(string query, XQueryVersion version)
    {
        var compiled = XQueryCompiler.TryCompile(Errors + query, version: version);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            var result = compiled.Program!.Evaluate(context);
            var parts = new string[result.Count];
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i] = result[i].TryGetString(out var text) ? text! : result[i].ToString()!;
            }

            return (string.Join(" ", parts), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    [Test]
    [Arguments("try { 1 div 0 } catch * { string($err:code) }", "err:FOAR0001")]
    [Arguments("try { 1 div 0 } catch * { prefix-from-QName($err:code) }", "err")]
    [Arguments("try { error() } catch * { string($err:code) }", "err:FOER0000")]
    [Arguments(
        "for $p in ('<a', '<b') return try { parse-xml($p) } catch * { string($err:code) }",
        "err:FODC0006 err:FODC0006"
    )]
    public async Task ErrCode_OfAnErrorOfTheEngine_HasThePrefixErr(string query, string expected)
    {
        await Assert.That(Run(query, XQueryVersion.V30)).IsEqualTo((expected, string.Empty));
        await Assert.That(Run(query, XQueryVersion.V31)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    [Arguments(
        "try { error(QName('http://www.w3.org/2005/xqt-errors', 'err:FOER0001')) } catch * { string($err:code) }",
        "err:FOER0001"
    )]
    [Arguments("try { error(QName('urn:example:errors', 'x:boom')) } catch * { string($err:code) }", "x:boom")]
    [Arguments(
        "try { error(QName('urn:example:errors', 'x:boom')) } catch Q{urn:example:errors}boom { prefix-from-QName($err:code) }",
        "x"
    )]
    [Arguments("try { error(QName('urn:example:errors', 'boom')) } catch * { string($err:code) }", "boom")]
    [Arguments("try { error(QName('', 'boom')) } catch * { string($err:code) }", "boom")]
    public async Task ErrCode_OfAnErrorRaisedByFnError_KeepsThePrefixOfTheGivenName(string query, string expected) =>
        await Assert.That(Run(query, XQueryVersion.V31)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task ErrCode_StillMatchesByExpandedName() =>
        await Assert
            .That(
                Run(
                    "try { error(QName('urn:example:errors', 'x:boom')) } catch Q{urn:example:errors}boom { 'a' }",
                    XQueryVersion.V31
                )
            )
            .IsEqualTo(("a", string.Empty));

    [Test]
    public async Task ErrCode_PrefixOfARaisedErrorDoesNotLeakIntoALaterOne() =>
        await Assert
            .That(
                Run(
                    "(try { error(QName('urn:example:errors', 'x:boom')) } catch * { string($err:code) }, try { 1 div 0 } catch * { string($err:code) })",
                    XQueryVersion.V31
                )
            )
            .IsEqualTo(("x:boom err:FOAR0001", string.Empty));

    [Test]
    [Arguments("try {} catch * {'error'}")]
    [Arguments("try { 1 div 0 } catch * {}")]
    [Arguments("try {} catch * {}")]
    public async Task EmptyEnclosedExpression_InThreeOne_YieldsTheEmptySequence(string query)
    {
        await Assert.That(Run(query, XQueryVersion.V31)).IsEqualTo((string.Empty, string.Empty));
        await Assert.That(Run(query, XQueryVersion.V40)).IsEqualTo((string.Empty, string.Empty));
    }

    [Test]
    [Arguments("try {} catch * {'error'}")]
    [Arguments("try { 1 div 0 } catch * {}")]
    public async Task EmptyEnclosedExpression_InThreeZero_IsXPST0003(string query) =>
        await Assert.That(Run(query, XQueryVersion.V30)).IsEqualTo((string.Empty, "XPST0003"));
}
