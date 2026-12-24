namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Setters;

using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>The static context components that the prolog sets, read from the compiled module.</summary>
public class PrologSettingsTests
{
    private static PrologSettings SettingsOf(string query) => XQueryCompiler.Compile(query).Module.Settings;

    [Test]
    public async Task Settings_WithoutDeclarations_AreTheDefaultsOfTheLanguage()
    {
        var settings = SettingsOf("1");

        await Assert.That(settings.BoundarySpace).IsEqualTo(BoundarySpaceMode.Strip);
        await Assert.That(settings.Construction).IsEqualTo(ConstructionMode.Strip);
        await Assert.That(settings.Ordering).IsEqualTo(OrderingMode.Ordered);
        await Assert.That(settings.EmptyOrder).IsEqualTo(EmptyOrderMode.Least);
        await Assert.That(settings.CopyNamespaces.PreserveNamespaces).IsTrue();
        await Assert.That(settings.CopyNamespaces.InheritNamespaces).IsTrue();
        await Assert.That(settings.Options).IsEmpty();
        await Assert.That(settings.Warnings).IsEmpty();
    }

    [Test]
    public async Task BoundarySpace_Declared_IsKept()
    {
        await Assert
            .That(SettingsOf("declare boundary-space preserve; 1").BoundarySpace)
            .IsEqualTo(BoundarySpaceMode.Preserve);
        await Assert
            .That(SettingsOf("declare boundary-space strip; 1").BoundarySpace)
            .IsEqualTo(BoundarySpaceMode.Strip);
    }

    [Test]
    public async Task Construction_Declared_IsKept()
    {
        await Assert
            .That(SettingsOf("declare construction preserve; 1").Construction)
            .IsEqualTo(ConstructionMode.Preserve);
        await Assert.That(SettingsOf("declare construction strip; 1").Construction).IsEqualTo(ConstructionMode.Strip);
    }

    [Test]
    public async Task OrderingMode_Declared_IsKept()
    {
        await Assert.That(SettingsOf("declare ordering unordered; 1").Ordering).IsEqualTo(OrderingMode.Unordered);
        await Assert.That(SettingsOf("declare ordering ordered; 1").Ordering).IsEqualTo(OrderingMode.Ordered);
    }

    [Test]
    public async Task EmptyOrder_Declared_IsKept()
    {
        await Assert
            .That(SettingsOf("declare default order empty greatest; 1").EmptyOrder)
            .IsEqualTo(EmptyOrderMode.Greatest);
        await Assert
            .That(SettingsOf("declare default order empty least; 1").EmptyOrder)
            .IsEqualTo(EmptyOrderMode.Least);
    }

    [Test]
    [Arguments("preserve, inherit", true, true)]
    [Arguments("preserve, no-inherit", true, false)]
    [Arguments("no-preserve, inherit", false, true)]
    [Arguments("no-preserve,no-inherit", false, false)]
    public async Task CopyNamespaces_Declared_IsKept(string modes, bool preserve, bool inherit)
    {
        var settings = SettingsOf("declare copy-namespaces " + modes + "; 1");

        await Assert.That(settings.CopyNamespaces.PreserveNamespaces).IsEqualTo(preserve);
        await Assert.That(settings.CopyNamespaces.InheritNamespaces).IsEqualTo(inherit);
    }

    [Test]
    public async Task StaticContext_AfterTheProlog_HoldsNamespacesBaseUriAndCollation()
    {
        var module = XQueryCompiler
            .Compile(
                "declare default element namespace \"urn:e\"; declare default function namespace \"urn:f\"; declare base-uri \"http://example.com/base/\"; declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; fn:true()"
            )
            .Module;

        await Assert.That(module.StaticContext.DefaultElementNamespace).IsEqualTo("urn:e");
        await Assert.That(module.StaticContext.DefaultFunctionNamespace).IsEqualTo("urn:f");
        await Assert.That(module.StaticContext.BaseUri!.AbsoluteUri).IsEqualTo("http://example.com/base/");
        await Assert
            .That(module.StaticContext.DefaultCollationUri)
            .IsEqualTo("http://www.w3.org/2005/xpath-functions/collation/codepoint");
    }

    [Test]
    public async Task StaticContext_EmptyDefaultElementNamespace_MeansNoNamespace()
    {
        var module = XQueryCompiler.Compile("declare default element namespace \"\"; 1").Module;

        await Assert.That(module.StaticContext.DefaultElementNamespace).IsNull();
    }

    [Test]
    public async Task Options_Declared_AreKeptWithTheirExpandedNames()
    {
        var settings = SettingsOf(
            "declare namespace ex = \"urn:ex\"; declare option ex:one \"1\"; declare option local:two \"2\"; 1"
        );

        await Assert.That(settings.Options.Count).IsEqualTo(2);
        await Assert.That(settings.Options[0].NamespaceName).IsEqualTo("urn:ex");
        await Assert.That(settings.Options[0].LocalName).IsEqualTo("one");
        await Assert.That(settings.Options[0].Value).IsEqualTo("1");
        await Assert.That(settings.Options[1].NamespaceName).IsEqualTo("http://www.w3.org/2005/xquery-local-functions");
        await Assert.That(settings.Options[1].LocalName).IsEqualTo("two");
        await Assert.That(settings.Options[1].Value).IsEqualTo("2");
        await Assert.That(settings.Warnings).IsEmpty();
    }

    [Test]
    public async Task Options_OutputNamespace_AreParsedAndIgnoredWithADiagnostic()
    {
        const string query =
            "declare namespace output = \"http://www.w3.org/2010/xslt-xquery-serialization\"; declare option output:indent \"yes\"; 1";

        var settings = SettingsOf(query);

        await Assert.That(settings.Options.Count).IsEqualTo(1);
        await Assert.That(settings.Warnings.Count).IsEqualTo(1);
        await Assert.That(settings.Warnings[0].Message).Contains("output:indent");
        await Assert
            .That(settings.Warnings[0].Location.Offset)
            .IsEqualTo(query.IndexOf("declare option", StringComparison.Ordinal));
    }

    [Test]
    public async Task Prolog_Declarations_AreKeptInSourceOrder()
    {
        var module = XQueryCompiler
            .Compile("declare boundary-space strip; declare namespace p = \"urn:p\"; declare option p:o \"v\"; 1")
            .Module;

        await Assert.That(module.Prolog.Count).IsEqualTo(3);
        await Assert.That(module.Prolog[0]).IsTypeOf<SetterDeclaration>();
        await Assert.That(module.Prolog[1]).IsTypeOf<NetEvolve.Schemas.XQuery.Prolog.Namespaces.NamespaceDeclaration>();
        await Assert.That(module.Prolog[2]).IsTypeOf<OptionDeclaration>();
    }
}
