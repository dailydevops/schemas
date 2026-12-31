namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems.FunctionItemFixture;

/// <summary>The default element namespace <c>##any</c> of XPath 4.0: an unprefixed element name matches in every namespace.</summary>
public class XPath40AnyDefaultElementNamespaceTests
{
    private const string Document =
        "parse-xml(\"<a><n:b xmlns:n='http://www.example.com/test'>25</n:b><b>36</b><b xmlns='ex2'>49</b></a>\")";

    [Test]
    [Arguments(
        "declare default element namespace \"##any\"; string-join(" + Document + "//b/string(), ',')",
        "string:25,36,49"
    )]
    [Arguments("declare default element namespace '##any'; count(" + Document + "//b)", "integer:3")]
    [Arguments("declare default element namespace '##any'; count(" + Document + "/a/b)", "integer:3")]
    public async Task Evaluate_AnyDefaultElementNamespace_MatchesUnprefixedElementNamesInEveryNamespace(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("declare default element namespace 'ex2'; count(" + Document + "//b)", "integer:1")]
    [Arguments("declare default element namespace '##ANY'; count(" + Document + "//b)", "integer:0")]
    [Arguments("declare default element namespace '##other'; count(" + Document + "//b)", "integer:0")]
    [Arguments("declare default element namespace ' ##any'; count(" + Document + "//b)", "integer:0")]
    [Arguments("declare default element namespace ''; count(" + Document + "//b)", "integer:1")]
    public async Task Evaluate_OtherDefaultElementNamespaces_AreOrdinaryNamespaceNames(
        string expression,
        string expected
    ) => await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Evaluate_AnyDefaultElementNamespace_LeavesAttributeNamesUnchanged() =>
        await Assert
            .That(
                Run(
                    "declare default element namespace '##any'; count(parse-xml(\"<a x='1' xmlns:n='urn:n' n:x='2'/>\")/a/@x)",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("integer:1");

    [Test]
    public async Task Evaluate_AnyDefaultElementNamespace_DoesNotChangeTheCallersStaticContext()
    {
        _ = Run("declare default element namespace '##any'; 1", version: XPathVersion.V40);

        await Assert.That(Run("count(" + Document + "//b)", version: XPathVersion.V40)).IsEqualTo("integer:1");
    }
}
