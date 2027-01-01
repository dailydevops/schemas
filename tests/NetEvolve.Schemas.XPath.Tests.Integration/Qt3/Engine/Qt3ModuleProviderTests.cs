namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System.Globalization;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>
/// The runner binds an XQuery processor behind the module provider seam, so <c>fn:load-xquery-module</c> loads the modules that
/// a case lists, and only those: the text of a module comes from the <c>module</c> elements of the case and of its environment.
/// </summary>
public class Qt3ModuleProviderTests
{
    private const string Module =
        "module namespace m = \"urn:m\"; declare variable $m:answer := 40 + 2; "
        + "declare function m:double($x as xs:integer) as xs:integer { $x * 2 };";

    private const string Load = "fn:load-xquery-module(\"urn:m\")";

    private static EngineResult Evaluate(string query, string modules, XPathVersion version = XPathVersion.V31)
    {
        using var directory = new TempDirectory();
        var set = $"<test-case name=\"c1\">{modules}<test>{query}</test><result><assert-true/></result></test-case>";
        var root = WriteSuite(directory, ("set", set));
        File.WriteAllText(Path.Combine(directory.Path, "m.xqm"), Module);
        return new Qt3Engine(root, version).Evaluate(Qt3CatalogReader.Read(root)[0].Cases[0]);
    }

    private static string Text(object item) =>
        item switch
        {
            string text => text,
            bool value => value ? "true" : "false",
            XdmItem xdm when xdm.TryGetInteger(out var integer) => integer.ToString(CultureInfo.InvariantCulture),
            _ => item.GetType().Name,
        };

    [Test]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V40)]
    public async Task LoadXQueryModule_ServesTheModuleOfTheCase(XPathVersion version)
    {
        var result = Evaluate(
            $"let $m := {Load} return ($m?variables(fn:QName(\"urn:m\", \"answer\")), $m?functions(fn:QName(\"urn:m\", \"double\"))(1)(21))",
            "<module uri=\"urn:m\" file=\"m.xqm\"/>",
            version
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(result.Items.Count).IsEqualTo(2);
        await Assert.That(Text(result.Items[0])).IsEqualTo("42");
        await Assert.That(Text(result.Items[1])).IsEqualTo("42");
    }

    [Test]
    public async Task LoadXQueryModule_ServesTheModuleOfTheCaseForALocationHint()
    {
        var result = Evaluate(
            "fn:load-xquery-module(\"urn:m\", map { 'location-hints': 'm.xqm' })?functions(fn:QName(\"urn:m\", \"double\"))(1)(4)",
            "<module uri=\"urn:m\" file=\"m.xqm\"/>"
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(Text(result.Items[0])).IsEqualTo("8");
    }

    [Test]
    public async Task LoadXQueryModule_UnderXPath40_LoadsTheModuleOfTheContentOption()
    {
        var result = Evaluate(
            "fn:load-xquery-module(\"urn:c\", { 'content': 'module namespace c = \"urn:c\"; declare variable $c:v := 2 + 2;' })?variables(#Q{urn:c}v)",
            string.Empty,
            XPathVersion.V40
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(Text(result.Items[0])).IsEqualTo("4");
    }

    [Test]
    public async Task LoadXQueryModule_UnderXPath40_TreatsTheModuleAsUntrustedUnlessTrustedIsSet()
    {
        const string Importing =
            "fn:load-xquery-module(\"urn:c\", { 'content': 'module namespace c = \"urn:c\"; import module namespace m = \"urn:m\"; declare variable $c:v := 1;'OPTIONS })?variables(#Q{urn:c}v)";
        const string Modules = "<module uri=\"urn:m\" file=\"m.xqm\"/>";

        var untrusted = Evaluate(
            Importing.Replace("OPTIONS", string.Empty, StringComparison.Ordinal),
            Modules,
            XPathVersion.V40
        );
        var trusted = Evaluate(
            Importing.Replace("OPTIONS", ", 'trusted': true()", StringComparison.Ordinal),
            Modules,
            XPathVersion.V40
        );

        await Assert.That(untrusted.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(untrusted.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FODC0016"));
        await Assert
            .That(trusted.Kind)
            .IsEqualTo(EngineResultKind.Value)
            .Because($"{trusted.Reason} {trusted.ErrorCode}");
        await Assert.That(Text(trusted.Items[0])).IsEqualTo("1");
    }

    [Test]
    public async Task LoadXQueryModule_OfAModuleTheCaseDoesNotList_IsFOQM0002()
    {
        var result = Evaluate(Load, string.Empty);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FOQM0002"));
    }

    [Test]
    public async Task SystemProperties_ReportsDynamicXQuery()
    {
        var result = Evaluate("fn:system-properties()?#supports-dynamic-xquery", string.Empty, XPathVersion.V40);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
    }
}
