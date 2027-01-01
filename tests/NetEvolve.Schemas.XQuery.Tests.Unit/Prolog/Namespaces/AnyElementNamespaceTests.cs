namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// XQuery 4.0 reads the exact text <c>##any</c> in <c>declare default element namespace</c> as "an unprefixed element name matches in every
/// namespace"; XQuery 3.1 and lower keep reading it as an ordinary namespace name.
/// </summary>
public class AnyElementNamespaceTests
{
    [Test]
    [Arguments("""declare default element namespace "##any"; count(<r><a xmlns="urn:x"/><a/></r>/a)""", "2")]
    [Arguments("""declare default element namespace "##any"; 1 instance of integer""", "true")]
    [Arguments(
        """declare default element namespace "##any"; string-join(parse-xml("<a><n:b xmlns:n='urn:n'>25</n:b><b>36</b><b xmlns='ex2'>49</b></a>")//b/string(), ' ')""",
        "25 36 49"
    )]
    [Arguments("""declare default element namespace "##any"; count(<r><x:a xmlns:x="urn:x"/></r>/*:a)""", "1")]
    [Arguments("""declare default element namespace "##any"; count(<r><x:a xmlns:x="urn:x"/></r>/@a)""", "0")]
    public async Task DefaultElementNamespace_Any_UnderVersion40_MatchesEveryNamespace(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("""declare default element namespace "##ANY"; count(<r><a xmlns="urn:x"/><a/></r>/a)""", "1")]
    [Arguments("""declare default element namespace "##any"; count(<r><a xmlns="urn:x"/><a/></r>/a)""", "1")]
    public async Task DefaultElementNamespace_Any_BelowVersion40_IsAnOrdinaryNamespaceName(string query, string value)
    {
        await Assert.That(RunAt(query, XQueryVersion.V31)).IsEqualTo((value, string.Empty));
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(string.Empty);
    }
}
