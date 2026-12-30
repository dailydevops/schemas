namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Output;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class OutputDeclarationTests
{
    private const string Output = "declare namespace output = \"http://www.w3.org/2010/xslt-xquery-serialization\"; ";

    [Test]
    [Arguments("declare option output:indent \"yes\"; 1")]
    [Arguments("declare option output:indent \"INVALID_VALUE\"; 1")]
    [Arguments("declare option output:cdata-section-elements \"::INVALID_VALUE\"; 1")]
    [Arguments(
        "declare option output:method \"xml\"; declare option output:indent \"no\"; declare option output:version \"1.0\"; 1"
    )]
    [Arguments("declare option output:parameter-document \"parameters.xml\"; declare option output:indent \"yes\"; 1")]
    [Arguments("declare option output:html-version \"5\"; declare option output:undeclare-prefixes \"yes\"; 1")]
    public async Task OutputDeclaration_OfAKnownParameter_IsCheckedAndIgnored(string body) =>
        await Assert.That(Run30(Output + body)).IsEqualTo(("1", string.Empty));

    [Test]
    public async Task OutputDeclaration_InTheMainModule_RecordsAWarningAndKeepsTheOption()
    {
        var compiled = XQueryCompiler.TryCompile(
            Output + "declare option output:indent \"yes\"; 1",
            version: XQueryVersion.V30
        );

        await Assert.That(compiled.Program!.Module.Settings.Options.Count).IsEqualTo(1);
        await Assert.That(compiled.Program.Module.Settings.Warnings.Count).IsEqualTo(1);
    }

    [Test]
    public async Task OutputDeclaration_InALibraryModule_RaisesXQST0108()
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library(
                "l",
                ModuleFixture.Lib,
                Output + "declare option output:indent \"yes\"; declare function l:ok() { 'ok' };"
            )
        );

        var compiled = XQueryCompiler.TryCompile(
            $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; l:ok()",
            resolver: resolver,
            version: XQueryVersion.V30
        );

        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XQST0108");
    }

    [Test]
    public async Task OtherOptionInALibraryModule_IsNotAnOutputDeclaration()
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library(
                "l",
                ModuleFixture.Lib,
                "declare option l:custom \"yes\"; declare function l:ok() { 'ok' };"
            )
        );

        var compiled = XQueryCompiler.TryCompile(
            $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; l:ok()",
            resolver: resolver,
            version: XQueryVersion.V30
        );

        await Assert.That(compiled.Success).IsTrue();
    }

    [Test]
    [Arguments("declare option output:use-character-maps \"...\"; 1")]
    [Arguments("declare option output:doesnotexist \"yes\"; 1")]
    public async Task OutputDeclaration_OfNoSettableParameter_RaisesXQST0109(string body) =>
        await Assert.That(Run30(Output + body).Code).IsEqualTo("XQST0109");

    [Test]
    [Arguments("declare option output:allow-duplicate-names \"yes\"; 1")]
    [Arguments("declare option output:json-node-output-method \"xml\"; 1")]
    public async Task OutputDeclaration_OfAParameterOfSerialization31_RaisesXQST0109UnderVersion30(string body) =>
        await Assert.That(Run30(Output + body).Code).IsEqualTo("XQST0109");

    [Test]
    [Arguments("declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}doesnotexist \"yes\"; 1", "XQST0109")]
    [Arguments(
        "declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}indent \"yes\"; declare option output:indent \"no\"; 1",
        "XQST0110"
    )]
    [Arguments("declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}indent \"yes\"; 1", "")]
    [Arguments("declare option Q{urn:other}anything \"yes\"; 1", "")]
    public async Task OutputDeclaration_NamedByAnEQName_IsChecked(string body, string code) =>
        await Assert.That(Run30(Output + body).Code).IsEqualTo(code);

    [Test]
    [Arguments("declare option output:indent \"yes\"; declare option output:indent \"yes\"; 1")]
    [Arguments(
        "declare option output:method \"xml\"; declare option output:indent \"no\"; declare option output:method \"html\"; 1"
    )]
    public async Task OutputParameter_DeclaredTwice_RaisesXQST0110(string body) =>
        await Assert.That(Run30(Output + body).Code).IsEqualTo("XQST0110");

    [Test]
    public async Task OutputDeclaration_UnderVersion10_IsAnOrdinaryOption() =>
        await Assert.That(Run(Output + "declare option output:doesnotexist \"yes\"; 1")).IsEqualTo(("1", string.Empty));

    [Test]
    public async Task OptionOfAnotherNamespace_IsNotChecked() =>
        await Assert
            .That(
                Run30(
                    "declare namespace o = \"urn:other\"; declare option o:indent \"yes\"; declare option o:indent \"yes\"; declare option o:unknown \"1\"; 1"
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare option output:method \"json\"; 1")]
    [Arguments("declare option output:method \"adaptive\"; 1")]
    [Arguments("declare option output:method \"xml\"; 1")]
    [Arguments("declare option output:method \"INVALID_VALUE\"; 1")]
    [Arguments("declare option output:allow-duplicate-names \"yes\"; 1")]
    [Arguments("declare option output:allow-duplicate-names \"INVALID_VALUE\"; 1")]
    [Arguments("declare option output:json-node-output-method \"xml\"; 1")]
    [Arguments("declare option output:json-node-output-method \"html\"; 1")]
    [Arguments("declare option output:item-separator \"|\"; 1")]
    [Arguments(
        "declare option output:method \"json\"; declare option output:allow-duplicate-names \"no\"; declare option output:json-node-output-method \"xml\"; declare option output:indent \"yes\"; 1"
    )]
    public async Task OutputDeclaration_OfAParameterOfSerialization31_IsCheckedAndIgnoredUnderVersion31(string body) =>
        await Assert.That(Run31(Output + body)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare option output:method \"json\"; 1")]
    [Arguments("declare option output:method \"adaptive\"; 1")]
    public async Task OutputMethod_OfSerialization31_IsNotCheckedByValueUnderVersion30(string body) =>
        await Assert.That(Run30(Output + body)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("declare option output:use-character-maps \"...\"; 1")]
    [Arguments("declare option output:doesnotexist \"yes\"; 1")]
    [Arguments("declare option output:allow-Duplicate-names \"yes\"; 1")]
    public async Task OutputDeclaration_OfNoSettableParameter_RaisesXQST0109UnderVersion31(string body) =>
        await Assert.That(Run31(Output + body).Code).IsEqualTo("XQST0109");

    [Test]
    [Arguments(
        "declare option output:allow-duplicate-names \"yes\"; declare option output:allow-duplicate-names \"no\"; 1"
    )]
    [Arguments(
        "declare option output:json-node-output-method \"xml\"; declare option output:json-node-output-method \"xml\"; 1"
    )]
    [Arguments("declare option output:method \"json\"; declare option output:method \"adaptive\"; 1")]
    public async Task OutputParameter_DeclaredTwice_RaisesXQST0110UnderVersion31(string body) =>
        await Assert.That(Run31(Output + body).Code).IsEqualTo("XQST0110");

    [Test]
    [Arguments(
        "declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}allow-duplicate-names \"yes\"; 1",
        ""
    )]
    [Arguments(
        "declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}json-node-output-method \"xml\"; declare option output:json-node-output-method \"xml\"; 1",
        "XQST0110"
    )]
    public async Task OutputDeclaration_NamedByAnEQName_IsCheckedUnderVersion31(string body, string code) =>
        await Assert.That(Run31(Output + body).Code).IsEqualTo(code);

    [Test]
    [Arguments("allow-duplicate-names")]
    [Arguments("json-node-output-method")]
    [Arguments("method")]
    public async Task OutputDeclaration_InALibraryModule_RaisesXQST0108UnderVersion31(string parameter)
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library("l", ModuleFixture.Lib, Output + $"declare option output:{parameter} \"json\";")
        );
        var compiled = XQueryCompiler.TryCompile(
            $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; 1",
            resolver: resolver,
            version: XQueryVersion.V31
        );
        await Assert.That(compiled.Success).IsFalse();
        await Assert.That(compiled.Diagnostic.Code).IsEqualTo("XQST0108");
    }

    [Test]
    public async Task OutputDeclaration_InTheMainModule_RecordsAWarningUnderVersion31()
    {
        var compiled = XQueryCompiler.TryCompile(
            Output + "declare option output:method \"json\"; 1",
            version: XQueryVersion.V31
        );
        await Assert.That(compiled.Program!.Module.Settings.Options.Count).IsEqualTo(1);
        await Assert.That(compiled.Program.Module.Settings.Warnings.Count).IsEqualTo(1);
    }

    [Test]
    public async Task OutputDeclaration_UnderVersion31_DoesNotChangeTheLevel10Reading() =>
        await Assert.That(Run(Output + "declare option output:method \"json\"; 1")).IsEqualTo(("1", string.Empty));

    private static (string Value, string Code) Run30(string query) => RunAt(XQueryVersion.V30, query);

    private static (string Value, string Code) Run31(string query) => RunAt(XQueryVersion.V31, query);

    private static (string Value, string Code) RunAt(XQueryVersion version, string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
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
}
