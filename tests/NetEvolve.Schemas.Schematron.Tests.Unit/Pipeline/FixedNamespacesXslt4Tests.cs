namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>fixed-namespaces</c> attribute of a stylesheet module under <c>xslt4</c> (XSLT 4.0 draft, section "The fixed-namespaces Attribute", #2908):
/// its bindings are the whole set of bindings of the expressions, patterns, and QName attributes of the module; the namespace declarations of the
/// elements and the prefixes of the schema do not count. Under <c>xslt3</c> the attribute is ignored as before.
/// </summary>
public class FixedNamespacesXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Instance = "<doc xmlns=\"urn:p\"><item/><item/></doc>";

    private static string Principal(string binding = "xslt4", string extra = "") =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"z\" uri=\"urn:z\"/>"
                + "<xsl:include href=\"lib.xsl\"/>"
                + extra
                + "<pattern id=\"p\"><rule context=\"/*\"><assert test=\"f:count(.) = 2\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    // A module with the function f:count that counts the items of its argument, in the namespace that the select binds to p.
    private static string Module(
        string root,
        string select = "count($n/p:item)",
        string inner = "",
        string name = "f:count"
    ) =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\" xmlns:p=\"urn:p\" xmlns:q=\"urn:q\" {root}>"
        + $"<xsl:function name=\"{name}\"><xsl:param name=\"n\"/><xsl:sequence select=\"{select}\"{inner}/></xsl:function>"
        + "</xsl:stylesheet>";

    private static InMemoryResourceResolver Files(params (string Name, string Text)[] documents)
    {
        var files = new InMemoryResourceResolver();
        foreach (var (name, text) in documents)
        {
            _ = files.Add("file:///" + name, Encoding.UTF8.GetBytes(text));
        }

        return files;
    }

    private static ISchematronValidator Build(string principal, InMemoryResourceResolver files) =>
        Builder(principal).WithResolver(files).Build();

    private static SchemaCompilationException Fail(string principal, InMemoryResourceResolver files) =>
        Capture(() => _ = Builder(principal).WithResolver(files).Build());

    private static string Text(SchemaCompilationException failure) =>
        string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}"));

    [Test]
    [Arguments("fixed-namespaces=\"f=urn:f p\"")]
    [Arguments("fixed-namespaces=\"f p\"")]
    [Arguments("fixed-namespaces=\"f=urn:f p=urn:p\"")]
    [Arguments("fixed-namespaces=\"f=urn:f p=urn:wrong p=urn:p\"")]
    public async Task Module_ListedPrefixes_BindTheExpressionsOfTheModule(string root)
    {
        var validator = Build(Principal(), Files(("lib.xsl", Module(root))));

        var result = Validate(validator, Instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Module_WithoutTheAttribute_KeepsTheNativeBindings()
    {
        var validator = Build(Principal(), Files(("lib.xsl", Module(string.Empty))));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_PrefixThatIsOnlyBoundNatively_IsAnErrorInASelect()
    {
        var failure = Fail(
            Principal(),
            Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f\"", select: "count($n/p:item)")))
        );

        await Assert.That(Text(failure)).StartsWith("XPST0081:");
    }

    [Test]
    public async Task Module_PrefixOfTheSchema_DoesNotLeakIntoTheModule()
    {
        var failure = Fail(
            Principal(),
            Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f p=urn:p\"", select: "count($n/z:item)")))
        );

        await Assert.That(Text(failure)).StartsWith("XPST0081:");
    }

    [Test]
    public async Task Module_PrefixThatIsNotListed_IsAnErrorInTheNameOfADeclaration()
    {
        // The name of xsl:function is a QName attribute: f is bound natively, and the module does not list it.
        var failure = Fail(Principal(), Files(("lib.xsl", Module("fixed-namespaces=\"p=urn:p\""))));

        await Assert.That(Text(failure)).StartsWith("XTSE0280:");
    }

    [Test]
    public async Task Module_RebindingOfAListedPrefix_HasNoEffectOnTheExpressions()
    {
        var module = Module("fixed-namespaces=\"f=urn:f p=urn:p\"", inner: " xmlns:p=\"urn:other\"");

        var validator = Build(Principal(), Files(("lib.xsl", module)));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_Standard_BindsTheConventionalPrefixes()
    {
        var module = Module(
            "fixed-namespaces=\"#standard f=urn:f p=urn:p\"",
            select: "xs:integer(count($n/p:item)) + math:pi() - math:pi()"
        );
        var validator = Build(Principal(), Files(("lib.xsl", module)));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_ConventionalPrefix_NeedsNoDeclaration()
    {
        var module = Module("fixed-namespaces=\"xs f=urn:f p=urn:p\"", select: "xs:integer(count($n/p:item))");
        var validator = Build(Principal(), Files(("lib.xsl", module)));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_PrefixesOfTheSameNameInTwoModules_AreIndependent()
    {
        var principal = Principal(extra: "<xsl:include href=\"other.xsl\"/>");
        var other =
            $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\" xmlns:p=\"urn:p\" fixed-namespaces=\"f=urn:f p=urn:nothing\">"
            + "<xsl:function name=\"f:none\"><xsl:param name=\"n\"/><xsl:sequence select=\"count($n/p:item)\"/></xsl:function>"
            + "</xsl:stylesheet>";
        var validator = Build(
            principal.Replace("f:count(.) = 2", "f:count(.) = 2 and f:none(.) = 0", System.StringComparison.Ordinal),
            Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f p=urn:p\"")), ("other.xsl", other))
        );

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    [Arguments("fixed-namespaces=\"f=urn:f ./ns.xml\"")]
    [Arguments("fixed-namespaces=\"ns.xml f=urn:f\"")]
    public async Task Module_UriToken_TakesTheBindingsOfTheOutermostElementOfTheDocument(string root)
    {
        var module = Module(root);
        var files = Files(
            ("lib.xsl", module),
            ("ns.xml", "<ns xmlns:p=\"urn:p\" xmlns:ignored=\"urn:i\"><inner xmlns:q=\"urn:inner\"/></ns>")
        );

        var validator = Build(Principal(), files);

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_UriToken_LaterTokenWins()
    {
        var module = Module("fixed-namespaces=\"f=urn:f ./ns.xml p=urn:p\"");
        var files = Files(("lib.xsl", module), ("ns.xml", "<ns xmlns:p=\"urn:wrong\"/>"));

        var validator = Build(Principal(), files);

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_UriToken_ThatCannotBeLoaded_IsXtse0122()
    {
        var failure = Fail(Principal(), Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f ./missing.xml\""))));

        await Assert.That(Text(failure)).Contains("XTSE0122");
    }

    [Test]
    [Arguments("fixed-namespaces=\"xmlns=urn:x\"")]
    [Arguments("fixed-namespaces=\"xml=urn:x\"")]
    [Arguments("fixed-namespaces=\"x=http://www.w3.org/XML/1998/namespace\"")]
    [Arguments("fixed-namespaces=\"x=\"")]
    [Arguments("fixed-namespaces=\"=urn:x\"")]
    public async Task Module_TokenThatIsNotPermitted_IsXtse0122(string root)
    {
        var failure = Fail(Principal(), Files(("lib.xsl", Module(root))));

        await Assert.That(Text(failure)).Contains("XTSE0122");
    }

    [Test]
    public async Task Module_NamespaceAlias_StillUsesTheNativeBindings()
    {
        var module =
            $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\" xmlns:q=\"urn:q\" fixed-namespaces=\"f=urn:f\">"
            + "<xsl:namespace-alias stylesheet-prefix=\"q\" result-prefix=\"#default\"/>"
            + "<xsl:function name=\"f:count\"><xsl:param name=\"n\"/><xsl:sequence select=\"2\"/></xsl:function>"
            + "</xsl:stylesheet>";

        var validator = Build(Principal(), Files(("lib.xsl", module)));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    [Arguments("_fixed-namespaces=\"f=urn:f p\"")]
    [Arguments("_fixed-namespaces=\"{'f=urn:f'} {'p'}\"")]
    [Arguments("_fixed-namespaces=\"{'f=urn:f', 'p=urn:p'}\"")]
    public async Task Module_ShadowAttribute_IsEvaluatedLikeTheAttribute(string root)
    {
        var validator = Build(Principal(), Files(("lib.xsl", Module(root))));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_ShadowAttribute_ListsTheWholeSetOfBindings()
    {
        // The prefix p is declared on the element but not listed, so the select cannot use it.
        var failure = Fail(Principal(), Files(("lib.xsl", Module("_fixed-namespaces=\"{'f=urn:f'}\""))));

        await Assert.That(Text(failure)).Contains("p");
    }

    [Test]
    public async Task Module_ShadowAttributeAndAttribute_AreXtse0020()
    {
        var failure = Fail(
            Principal(),
            Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f p\" _fixed-namespaces=\"f=urn:f p\"")))
        );

        await Assert.That(Text(failure)).Contains("XTSE0020");
    }

    [Test]
    public async Task Module_ShadowAttributeWithBrokenExpression_IsReported()
    {
        var failure = Fail(Principal(), Files(("lib.xsl", Module("_fixed-namespaces=\"{1 +}\""))));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Module_UnderXslt3_IgnoresTheAttribute()
    {
        var validator = Build(Principal("xslt3"), Files(("lib.xsl", Module("fixed-namespaces=\"f=urn:f\""))));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task Module_TypesAndPatterns_UseTheFixedBindings()
    {
        var module =
            $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\" xmlns:p=\"urn:p\" xmlns:xs=\"urn:not-xs\" fixed-namespaces=\"#standard f=urn:f p=urn:p\">"
            + "<xsl:function name=\"f:count\" as=\"xs:integer*\"><xsl:param name=\"n\" as=\"element(p:doc)\"/>"
            + "<xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
            + "<xsl:template match=\"p:item\" mode=\"m\" as=\"xs:integer\"><xsl:sequence select=\"1\"/></xsl:template>"
            + "</xsl:stylesheet>";
        var principal = Principal().Replace("f:count(.) = 2", "sum(f:count(.)) = 2", System.StringComparison.Ordinal);

        var validator = Build(principal, Files(("lib.xsl", module)));

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }
}
