namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

public class ErrMapValueTests
{
    private const string Errors = "declare namespace err = \"http://www.w3.org/2005/xqt-errors\"; ";

    [Test]
    [Arguments("try { error((), (), 1) } catch * { $err:map?value }", "1")]
    [Arguments("try { error((), 'm', (1, 2)) } catch * { $err:map?value }", "1 2")]
    [Arguments("try { error((), (), 1) } catch * { $err:value }", "1")]
    [Arguments("try { error((), ()) } catch * { count($err:map?value) }", "0")]
    [Arguments("try { error((), (), 1) } catch * { local-name-from-QName($err:map?code) }", "FOER0000")]
    public async Task ErrMap_KeepsTheValueOfAnErrorWithoutCode(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { error((), (), 1) } catch * { local-name-from-QName($err:code) }")]
    public async Task ErrorWithAnEmptyDescription_StaysATypeErrorBeforeXQuery40(string query)
    {
        await Assert.That(Run(Errors + query, XQueryVersion.V31)).IsEqualTo(("XPTY0004", string.Empty));
        await Assert.That(Run(Errors + query, XQueryVersion.V30)).IsEqualTo(("XPTY0004", string.Empty));
    }

    // No error location is readable by a query.
    [Test]
    public async Task ErrMap_BindsNoLocation()
    {
        const string Count =
            "count(($err:module, $err:line-number, $err:column-number, $err:map?module, $err:map?line-number, $err:map?column-number))";
        const string Library = "module namespace m = 'urn:example:m';\ndeclare function m:ok() { 1 div 0 };";
        var resolver = new InMemoryModuleResolver().Add("urn:example:m", "lib/m.xq", Library);

        await Assert.That(Run(Errors + "try { 1 + <_/> } catch * { " + Count + " }")).IsEqualTo(("0", string.Empty));
        await Assert
            .That(
                Run(
                    "import module namespace m = 'urn:example:m' at 'lib/m.xq'; try { m:ok() } catch * { "
                        + Count
                        + " }",
                    resolver
                )
            )
            .IsEqualTo(("0", string.Empty));
    }

    private static (string Value, string Code) Run(
        string query,
        XQueryVersion version = XQueryVersion.V40,
        InMemoryModuleResolver? resolver = null
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: version);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static (string Value, string Code) Run(string query, InMemoryModuleResolver resolver) =>
        Run(query, XQueryVersion.V40, resolver);

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] =
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!;
        }

        return string.Join(" ", parts);
    }
}
