namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

public class ErrMapPositionTests
{
    private const string Errors = "declare namespace err = \"http://www.w3.org/2005/xqt-errors\"; ";

    [Test]
    [Arguments("try { 1 + <_/> } catch * { $err:map?line-number }", "1")]
    [Arguments("try { 1 + <_/> } catch * { $err:line-number }", "1")]
    [Arguments("\n    try { 1 + <_/> } catch * { $err:map?column-number }", "11")]
    [Arguments("try { 1 + <_/> } catch * { count($err:map?module) }", "0")]
    [Arguments("try { 1 + <_/> } catch * { $err:map?line-number instance of xs:integer }", "true")]
    [Arguments("try { error() } catch * { $err:map?line-number }", "1")]
    public async Task ErrMap_ReportsTheLineOfTheMainModule(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    // The position is that of the innermost function body or try expression around the error: the start of its expression.
    [Test]
    [Arguments("try {\n  1,\n  2 + <_/>\n} catch * { $err:map?line-number }", "2")]
    [Arguments("try {\n\n  error()\n} catch * { $err:map?line-number }", "3")]
    public async Task ErrMap_ReportsTheStartOfTheEnclosingTryTarget(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 1 + <_/> } catch * { count($err:line-number) }")]
    [Arguments("try { 1 + <_/> } catch * { count($err:module) }")]
    [Arguments("try { 1 + <_/> } catch * { count($err:column-number) }")]
    public async Task Err_LowerLevels_KeepPositionsEmpty(string query)
    {
        await Assert.That(Run(Errors + query, XQueryVersion.V30)).IsEqualTo(("0", string.Empty));
        await Assert.That(Run(Errors + query, XQueryVersion.V31)).IsEqualTo(("0", string.Empty));
    }

    [Test]
    public async Task ErrMap_ReportsTheModuleAndLineOfAFunctionOfALibraryModule()
    {
        const string Library =
            "module namespace m = 'urn:example:m';\n\ndeclare function m:ok()\n{\n    1 + <_/>\n};\n"
            + "declare function m:caller() { m:ok() };";
        var resolver = new InMemoryModuleResolver().Add("urn:example:m", "lib/m.xq", Library);
        const string Query = "import module namespace m = 'urn:example:m' at 'lib/m.xq'; ";

        await Assert
            .That(Run(Query + "try { m:ok() } catch * { $err:map?module || '#' || $err:map?line-number }", resolver))
            .IsEqualTo(("lib/m.xq#5", string.Empty));
        await Assert
            .That(
                Run(Query + "try { m:caller() } catch * { $err:map?module || '#' || $err:map?line-number }", resolver)
            )
            .IsEqualTo(("lib/m.xq#5", string.Empty));
    }

    [Test]
    public async Task ErrMap_AnErrorOfALibraryModuleDoesNotCarryTheLineIntoTheMainModule()
    {
        const string Library = "module namespace m = 'urn:example:m';\ndeclare function m:ok() { 1 div 0 };";
        var resolver = new InMemoryModuleResolver().Add("urn:example:m", "lib/m.xq", Library);

        await Assert
            .That(
                Run(
                    "import module namespace m = 'urn:example:m' at 'lib/m.xq';\ntry { m:ok() } catch * { try { 1 + <_/> } catch * { $err:map?line-number } }",
                    resolver
                )
            )
            .IsEqualTo(("2", string.Empty));
    }

    [Test]
    public async Task ErrMap_ErrorsOfTheHostHaveNoPosition() =>
        await Assert
            .That(Run(Errors + "try { error(QName('urn:x', 'x:e')) } catch * { count($err:map?module) }"))
            .IsEqualTo(("0", string.Empty));

    [Test]
    public async Task ErrMap_ReportsAnAbsoluteModuleLocationThatIsAlsoTheBaseUri()
    {
        const string Location = "http://example.com/lib/m.xq";
        const string Library =
            "module namespace m = 'urn:example:m';\ndeclare function m:ok() { 1 + <_/> };\n"
            + "declare function m:base() { string(static-base-uri()) };";
        var resolver = new InMemoryModuleResolver().Add("urn:example:m", Location, Library);
        const string Query = "import module namespace m = 'urn:example:m' at 'http://example.com/lib/m.xq'; ";

        await Assert
            .That(Run(Query + "try { m:ok() } catch * { $err:map?module || '#' || $err:map?line-number }", resolver))
            .IsEqualTo((Location + "#2", string.Empty));
        await Assert.That(Run(Query + "m:base()", resolver)).IsEqualTo((Location, string.Empty));
    }

    // CR LF is one line end, a lone CR or LF is one too, and an offset outside the text has no position.
    [Test]
    [Arguments(-1, null)]
    [Arguments(0, "1:1")]
    [Arguments(2, "1:3")]
    [Arguments(3, "2:1")]
    [Arguments(5, "3:1")]
    [Arguments(7, "4:1")]
    [Arguments(9, "5:1")]
    [Arguments(10, null)]
    public async Task ErrorPositionSource_MapsAnOffsetToLineAndColumn(int offset, string? expected)
    {
        var position = new ErrorPositionSource(null, "a\r\nb\rc\nd\r").Locate(offset);

        await Assert
            .That(
                position is { } found
                    ? string.Create(CultureInfo.InvariantCulture, $"{found.Line}:{found.Column}")
                    : null
            )
            .IsEqualTo(expected);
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
