namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using static PatternFixture;

/// <summary>An unprefixed element name of a pattern uses <c>xpath-default-namespace</c>, an attribute name does not (XSLT 2.0 section 5.2, #1917).</summary>
public class PatternDefaultNamespaceTests
{
    private static readonly QueryStaticScope DefaultNamespaceP = Scope.WithDefaultElementNamespace("urn:p");

    private static string Keys(string pattern, QueryStaticScope scope)
    {
        var binding = new PatternTestBinding();
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, pattern, scope);
        using var run = binding.BeginRun(null!, default);
        var keys = new List<string>();
        foreach (var pair in Nodes)
        {
            _ = matcher.Matches(compiled, run, pair.Value, out var matched);
            if (matched)
            {
                keys.Add(pair.Key);
            }
        }

        return string.Join(" ", keys);
    }

    [Test]
    public async Task Matches_UnprefixedElementName_UsesTheDefaultElementNamespace() =>
        await Assert.That(Keys("e", DefaultNamespaceP)).IsEqualTo("e");

    [Test]
    public async Task Matches_UnprefixedElementName_InAPathStep_UsesTheDefaultElementNamespace() =>
        await Assert.That(Keys("*/e", DefaultNamespaceP)).IsEqualTo("e");

    [Test]
    public async Task Matches_UnprefixedElementName_WithADefaultNamespace_NoLongerMatchesNoNamespace() =>
        await Assert.That(Keys("a", DefaultNamespaceP)).IsEqualTo(string.Empty);

    [Test]
    public async Task Matches_UnprefixedAttributeName_StaysInNoNamespace() =>
        await Assert.That(Keys("@n", DefaultNamespaceP)).IsEqualTo("a1n a2n");

    [Test]
    public async Task Matches_UnprefixedElementName_WithoutADefaultNamespace_IsInNoNamespace() =>
        await Assert.That(Keys("a", Scope)).IsEqualTo("a1 a2");

    [Test]
    [Arguments("e", "{urn:p}e")]
    [Arguments("element(e)", "{urn:p}e")]
    [Arguments("p:e", "{urn:p}e")]
    [Arguments("@n", "n")]
    [Arguments("attribute(n)", "n")]
    public async Task TryCompile_UnderADefaultElementNamespace_ReportsTheCandidateNames(string pattern, string names)
    {
        var compiled = Compile(new PatternMatcher(new PatternTestBinding()), pattern, DefaultNamespaceP);

        var rendered = compiled
            .CandidateNames.ToArray()
            .Select(n => n.NamespaceName.Length == 0 ? n.LocalName : $"{{{n.NamespaceName}}}{n.LocalName}");

        await Assert.That(string.Join(" ", rendered)).IsEqualTo(names);
    }
}
