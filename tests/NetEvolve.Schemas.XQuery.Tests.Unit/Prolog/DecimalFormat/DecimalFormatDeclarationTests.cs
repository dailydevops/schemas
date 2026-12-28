namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.DecimalFormat;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class DecimalFormatDeclarationTests
{
    [Test]
    [Arguments(
        "declare default decimal-format zero-digit=\"0\" grouping-separator=\",\" decimal-separator=\".\"; format-number(2392.14*36.58,'000,000.000000')",
        "087,504.481200"
    )]
    [Arguments(
        "declare default decimal-format digit=\"#\" grouping-separator=\",\" decimal-separator=\".\"; format-number(12792.14*96.58,'##,###,000.000###')",
        "1,235,464.8812"
    )]
    [Arguments(
        "declare default decimal-format minus-sign=\"-\" pattern-separator=\";\" grouping-separator=\",\" decimal-separator=\".\"; format-number(2392.14*(-36.58),'000,000.000###;###,###.000###')",
        "87,504.4812"
    )]
    [Arguments(
        "declare decimal-format local:df minus-sign=\"-\" percent=\"%\" decimal-separator=\".\"; format-number(0.4857,'###.###%', 'local:df')",
        "48.57%"
    )]
    [Arguments(
        "declare default decimal-format decimal-separator=\"|\" grouping-separator=\".\"; format-number(931.4857,'000.000|###')",
        "000.931|486"
    )]
    [Arguments(
        "declare default decimal-format digit=\"!\" pattern-separator=\"\\\"; format-number(-26931.4,'!!!,!!!.!!!')",
        "-26,931.4"
    )]
    [Arguments(
        "declare decimal-format local:df2 infinity=\"off-the-scale\"; format-number(1 div 0e0,'###############################', 'local:df2')",
        "off-the-scale"
    )]
    [Arguments(
        "declare decimal-format local:df2 NaN=\"non-numeric\"; format-number(number('none'), '#############', 'local:df2')",
        "non-numeric"
    )]
    [Arguments("declare default decimal-format per-mille=\"m\"; format-number(0.4857,'###.###m')", "485.7m")]
    [Arguments("declare default decimal-format minus-sign=\"_\"; format-number(-26931.4,'###,###.###')", "_26,931.4")]
    [Arguments(
        "declare default decimal-format minus-sign=\"&#x2d;\"; format-number(-26931.4,'###,###.###')",
        "-26,931.4"
    )]
    [Arguments("declare default decimal-format NaN = \"0\"; format-number(xs:double('NaN'),'###,###.###')", "0")]
    public async Task Declaration_SuppliesTheFormatToFormatNumber(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task NamedFormat_DoesNotChangeTheUnnamedFormat() =>
        await Assert
            .That(
                Run30(
                    "declare decimal-format myminus minus-sign=\"_\"; concat(format-number(-26931.4,'###,###.###','myminus'), '/', format-number(-42857.1,'###,###.###'))"
                )
            )
            .IsEqualTo(("_26,931.4/-42,857.1", string.Empty));

    [Test]
    public async Task NamedFormat_IsTwoFormatsWhenOnlyThePrefixDiffers() =>
        await Assert
            .That(
                Run30(
                    "declare namespace foo=\"http://foo.ns\"; declare decimal-format foo:decimal1 decimal-separator=\"!\" grouping-separator=\"*\"; declare decimal-format decimal1 decimal-separator=\"*\" grouping-separator=\"!\"; format-number(1234.567,'#*###*###!###','foo:decimal1')"
                )
            )
            .IsEqualTo(("1*234!567", string.Empty));

    [Test]
    public async Task NamedFormats_EachKeepTheirOwnProperties() =>
        await Assert
            .That(
                Run30(
                    "declare decimal-format fmt1 decimal-separator = \"^\"; declare decimal-format fmt2 decimal-separator = \"~\"; concat(format-number(123.45, '9999^999', 'fmt1'), ' and ', format-number(123.45, '9999~999', 'fmt2'))"
                )
            )
            .IsEqualTo(("0123^450 and 0123~450", string.Empty));

    [Test]
    public async Task Declaration_ComesBeforeTheSecondPartOfTheProlog() =>
        await Assert
            .That(
                Run30(
                    "declare default decimal-format minus-sign=\"_\"; declare variable $v := -1; format-number($v,'0')"
                )
            )
            .IsEqualTo(("_1", string.Empty));

    [Test]
    public async Task Declaration_AfterAVariableDeclaration_RaisesXPST0003() =>
        await Assert
            .That(Run30("declare variable $v := 1; declare default decimal-format minus-sign=\"_\"; 1").Code)
            .IsEqualTo("XPST0003");

    [Test]
    public async Task FormatNumber_UnknownNamedFormat_StillRaisesFODF1280WithDeclarations() =>
        await Assert
            .That(Run30("declare decimal-format known minus-sign=\"_\"; format-number(1, '0', 'other')").Code)
            .IsEqualTo("FODF1280");

    [Test]
    public async Task Evaluation_RestoresTheDecimalFormatSlotOfTheContext()
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare default decimal-format minus-sign=\"_\"; format-number(-1,'0')",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        _ = compiled.Program!.Evaluate(context);

        await Assert.That(context.Host.DecimalFormats).IsNull();
    }

    [Test]
    [Arguments(
        "declare default decimal-format decimal-separator = \"^\"; declare default decimal-format decimal-separator = \"^\"; true()"
    )]
    [Arguments(
        "declare decimal-format fmt1 decimal-separator = \"^\"; declare decimal-format fmt1 decimal-separator = \"^\"; true()"
    )]
    [Arguments("declare default decimal-format digit='$'; declare default decimal-format minus-sign='_'; true()")]
    [Arguments(
        "declare namespace a=\"http://a.com/\"; declare namespace b=\"http://a.com/\"; declare decimal-format a:one digit='$'; declare decimal-format b:one minus-sign=\"_\"; true()"
    )]
    public async Task FormatDeclaredTwice_RaisesXQST0111(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0111");

    [Test]
    [Arguments(
        "declare default decimal-format decimal-separator = \"^\" grouping-separator = \"\\\" decimal-separator = \"^\"; true()"
    )]
    [Arguments("declare decimal-format a digit='$' zero-digit=\"0\" minus-sign=\"_\" digit=\"#\"; true()")]
    public async Task PropertyDeclaredTwice_RaisesXQST0114(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0114");

    [Test]
    [Arguments("declare default decimal-format zero-digit = \"A\"; true()")]
    [Arguments("declare default decimal-format zero-digit=\"1\"; true()")]
    [Arguments("declare default decimal-format zero-digit=\"a\"; true()")]
    [Arguments("declare default decimal-format digit=\"one\"; true()")]
    [Arguments("declare default decimal-format minus-sign=\"--\"; true()")]
    [Arguments("declare default decimal-format percent=\"\"; true()")]
    public async Task PropertyValueNotACharacterOrNotADigitZero_RaisesXQST0097(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0097");

    [Test]
    [Arguments("declare default decimal-format decimal-separator = \"~\" grouping-separator = \"~\"; true()")]
    [Arguments("declare default decimal-format decimal-separator = \",\"; true()")]
    [Arguments("declare default decimal-format decimal-separator = \"6\"; true()")]
    [Arguments("declare default decimal-format digit = \"%\"; true()")]
    [Arguments("declare default decimal-format pattern-separator = \"#\"; true()")]
    public async Task PropertiesThatMustDiffer_RaiseXQST0098(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0098");

    [Test]
    public async Task MinusSign_MayEqualAnotherProperty() =>
        await Assert
            .That(Run30("declare default decimal-format minus-sign=\".\"; format-number(-1.5,'0.0')"))
            .IsEqualTo((".1.5", string.Empty));

    [Test]
    [Arguments("declare default decimal-format decimal-sprtr = \".\"; true()")]
    [Arguments("declare decimal-format local:df currency-symbol=\"&#164;\"; true()")]
    [Arguments("declare default decimal-format decimal-separator \".\"; true()")]
    [Arguments("declare default decimal-format decimal-separator=\".\" true()")]
    [Arguments("declare decimal-format; true()")]
    public async Task PropertyOrSyntaxNotInTheGrammar_RaisesXPST0003(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task FormatName_WithAnUnboundPrefix_RaisesXPST0081() =>
        await Assert.That(Run30("declare decimal-format nope:df minus-sign=\"_\"; true()").Code).IsEqualTo("XPST0081");

    [Test]
    public async Task Declaration_UnderVersion10_RaisesXPST0003() =>
        await Assert.That(Run("declare default decimal-format minus-sign=\"_\"; 1").Code).IsEqualTo("XPST0003");

    [Test]
    public async Task EQName_NamesAFormat() =>
        await Assert
            .That(
                Run30(
                    "declare decimal-format Q{http://a.ns/}test minus-sign=\"_\"; format-number(-1,'0','Q{http://a.ns/}test')"
                )
            )
            .IsEqualTo(("_1", string.Empty));

    [Test]
    public async Task EQName_AndPrefixedNameOfTheSameNamespace_AreOneFormat() =>
        await Assert
            .That(
                Run30(
                    "declare namespace a=\"http://a.ns/\"; declare decimal-format Q{http://a.ns/}test minus-sign=\"_\"; declare decimal-format a:test minus-sign=\"~\"; true()"
                ).Code
            )
            .IsEqualTo("XQST0111");

    [Test]
    public async Task EQName_UnderVersion10_RaisesXPST0003() =>
        await Assert
            .That(Run("declare decimal-format Q{http://a.ns/}test minus-sign=\"_\"; 1").Code)
            .IsEqualTo("XPST0003");

    [Test]
    public async Task LibraryModule_UsesItsOwnFormatsForItsFunctionsAndVariables()
    {
        var resolver = Library(
            "declare default decimal-format minus-sign=\"~\"; declare decimal-format f minus-sign=\"~\"; declare variable $l:v := format-number(-1,'0'); declare function l:plain() { format-number(-1,'0') }; declare function l:named() { format-number(-1,'0','f') }; declare function l:global() { $l:v };"
        );
        const string Import = $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; ";

        var result = Run30(
            Import
                + "declare default decimal-format minus-sign=\"_\"; declare decimal-format f minus-sign=\"_\"; string-join((l:plain(), l:named(), l:global(), format-number(-1,'0'), format-number(-1,'0','f')), ' ')",
            resolver
        );

        await Assert.That(result).IsEqualTo(("~1 ~1 ~1 _1 _1", string.Empty));
    }

    [Test]
    public async Task LibraryModule_WithoutFormats_DoesNotSeeTheFormatsOfTheImporter()
    {
        var resolver = Library("declare function l:plain() { format-number(-1,'0') };");
        const string Import = $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; ";

        var result = Run30(
            Import
                + "declare default decimal-format minus-sign=\"_\"; string-join((l:plain(), format-number(-1,'0')), ' ')",
            resolver
        );

        await Assert.That(result).IsEqualTo(("-1 _1", string.Empty));
    }

    [Test]
    public async Task LibraryModule_WithFormats_DoesNotChangeTheFormatsOfTheImporter()
    {
        var resolver = Library(
            "declare default decimal-format minus-sign=\"~\"; declare function l:plain() { format-number(-1,'0') };"
        );
        const string Import = $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; ";

        var result = Run30(
            Import + "string-join((format-number(-1,'0'), l:plain(), format-number(-1,'0')), ' ')",
            resolver
        );

        await Assert.That(result).IsEqualTo(("-1 ~1 -1", string.Empty));
    }

    [Test]
    public async Task LibraryModule_FormatDeclaredTwice_RaisesXQST0111()
    {
        var resolver = Library(
            "declare default decimal-format digit=\"$\"; declare default decimal-format digit=\"$\";"
        );

        var (_, code) = Run30($"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; 1", resolver);

        await Assert.That(code).IsEqualTo("XQST0111");
    }

    [Test]
    public async Task LibraryModule_Evaluation_RestoresTheDecimalFormatSlotOfTheContext()
    {
        var resolver = Library(
            "declare default decimal-format minus-sign=\"~\"; declare function l:plain() { format-number(-1,'0') };"
        );
        var compiled = XQueryCompiler.TryCompile(
            $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; l:plain()",
            resolver: resolver,
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        _ = compiled.Program!.Evaluate(context);

        await Assert.That(context.Host.DecimalFormats).IsNull();
    }

    private static InMemoryModuleResolver Library(string prolog) =>
        new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library("l", ModuleFixture.Lib, prolog)
        );

    private static (string Value, string Code) Run30(
        string query,
        NetEvolve.Schemas.XQuery.Modules.IXQueryModuleResolver? resolver = null
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V30);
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
