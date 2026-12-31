namespace NetEvolve.Schemas.Tests.Architecture.XPath;

using System.Reflection;
using NetArchTest.Rules;
using NetEvolve.Schemas.Tests.Architecture.Shared;
using NetEvolve.Schemas.XPath.Api;

/// <summary>Pins how the XPath assembly exposes its internals: only to Schematron, Xsd, and its own test assemblies.</summary>
public class XPathSeamTests
{
    // Internal namespaces that Schematron and Xsd may use through InternalsVisibleTo; Subsets joins with XP-57.
    private static readonly string[] SeamNamespaces =
    [
        "NetEvolve.Schemas.XPath.Syntax.Tree",
        "NetEvolve.Schemas.XPath.Abstractions",
        "NetEvolve.Schemas.XPath.Subsets",
        // The Schematron pattern matcher parses with XPathParser, builds step tests with XPathNodeTest, and walks nodes with XPathNodeAccessors (SCH-54).
        "NetEvolve.Schemas.XPath.Syntax.Parser",
        "NetEvolve.Schemas.XPath.Evaluation.Axes",
        "NetEvolve.Schemas.XPath.Xdm.Nodes",
        // The Schematron function instructions apply the function conversion rules and match sequence types of an xsl:function with the XPath code, instead of a second copy (SCH-60, #249).
        "NetEvolve.Schemas.XPath.Functions.Binding",
        "NetEvolve.Schemas.XPath.Types",
        // The Schematron sort of xsl:for-each orders its keys with the XPath comparison of numbers, strings by codepoint, and booleans, instead of a third copy (SCH-82, #255).
        "NetEvolve.Schemas.XPath.Evaluation.Comparison",
        // The Xsd annotation source types the value of an annotated node with the casting table and atomizes with its annotation slot, instead of a second copy of the lexical mappings (XSD-16, #305).
        "NetEvolve.Schemas.XPath.Casting.Core",
        "NetEvolve.Schemas.XPath.Evaluation.Atomization",
        // The Schematron xsl:decimal-format merge checks the merged format with the decimal format model of the picture engine (XTSE1295, XTSE1300), instead of a second copy of its rules (SCH-83, #288, #272 D9).
        "NetEvolve.Schemas.XPath.Formatting.Numbers",
        // The Schematron xsl:analyze-string walks its input with the match-segment iterator and the pattern cache of the regex functions, instead of a second regex traversal (SCH-69, #287, XP-24, #266).
        "NetEvolve.Schemas.XPath.Functions.Regex",
        // The Schematron key index keys date, time, and duration values by the timeline instant of the XPath temporal code, so that its keys agree with eq (SCH-778, #778).
        "NetEvolve.Schemas.XPath.Evaluation.Temporal",
        // The Schematron xsl:map and xsl:map-entry build and merge the XPath map value with its key rules, and test the function items of the sequence for maps, instead of a second map type (#38).
        "NetEvolve.Schemas.XPath.Xdm.Maps",
        // The Schematron xsl:array builds the XPath array value and tells the members of xsl:array-member apart from array items, instead of a second array type (#2884).
        "NetEvolve.Schemas.XPath.Xdm.Arrays",
        // ... and QName values by the expanded name of XdmQName, which ignores the prefix like eq does (#778).
        "NetEvolve.Schemas.XPath.Xdm.Values",
        // The Schematron sort with data-type="number" converts its keys with the number() rules of the XPath code, instead of a second copy (#682).
        "NetEvolve.Schemas.XPath.Functions.Numerics",
        // The Schematron xsl:number formats its numbers with the integer picture engine of format-integer and adds the levels with the XPath arithmetic, instead of a second copy (#19).
        "NetEvolve.Schemas.XPath.Formatting.Integers",
        "NetEvolve.Schemas.XPath.Evaluation.Arithmetic",
        // The Xsd annotation source resolves the prefix of a QName or NOTATION value with the in-scope namespaces of the XPath node, instead of a second copy (#2156).
        "NetEvolve.Schemas.XPath.Functions.QNames",
        // The fn:transform runner serializes the result of a stylesheet with the serializer and the parameter reader of fn:serialize, instead of a second serializer (#2348).
        "NetEvolve.Schemas.XPath.Functions.Delta3",
        // The fn:transform runner passes the limits of the evaluation context on to the serializer when it wraps a simplified stylesheet (#2347).
        "NetEvolve.Schemas.XPath.Limits",
        // The Schematron schema parser resolves xi:include with the XInclude engine, instead of a second engine; the engine reports through its own problem type and codes (#2986).
        "NetEvolve.Schemas.XPath.XInclude",
    ];

    private static readonly string[] AllowedFriends =
    [
        SourceAssemblies.Schematron,
        SourceAssemblies.Xsd,
        // The XQuery package builds its front end on the internal syntax tree (design #2292).
        SourceAssemblies.XQuery,
        // The XQuery unit tests derive test-only nodes from the syntax tree to prove the registration points (#2790).
        $"{SourceAssemblies.XQuery}.Tests.Unit",
        $"{SourceAssemblies.XPath}.Tests.Architecture",
        $"{SourceAssemblies.XPath}.Tests.Unit",
        $"{SourceAssemblies.XPath}.Tests.Integration",
        // The QT4 XQuery 4.0 run compiles the expressions of its assertions as XPath 4.0 expressions through the host overload of the compiler (#3578).
        $"{SourceAssemblies.XQuery}.Tests.Integration",
        // The Schematron tests build an xs:integer beyond 64 bits, which no public cast produces yet (#719).
        SourceAssemblies.Schematron + ".Tests.Unit",
        // The benchmarks measure the lexer, the parser, and the compiler separately, which the public API folds into one call (#316).
        "NetEvolve.Schemas.Benchmarks",
    ];

    [Test]
    public async Task Surface_InternalsVisibleTo_OnlyToSchematronXsdAndTests()
    {
        var friends = FriendNames(SourceAssemblies.Load(SourceAssemblies.XPath));

        await Assert.That(friends).Contains(SourceAssemblies.Schematron).And.Contains(SourceAssemblies.Xsd);
        await Assert.That(friends.Where(name => !AllowedFriends.Contains(name))).IsEmpty();
    }

    [Test]
    [Arguments(SourceAssemblies.Schematron)]
    [Arguments(SourceAssemblies.Xsd)]
    public async Task Consumer_UsesOnlySeamNamespacesOfTheXPathInternals(string name)
    {
        var violations = FindDependencies(SourceAssemblies.Load(name), SeamNamespaces, internalOnly: true);

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task FixtureUsingATypeOutsideTheSeam_IsReported()
    {
        var violations = FindDependencies(typeof(XPathSeamTests).Assembly, SeamNamespaces, internalOnly: false);

        await Assert.That(string.Join("|", violations)).Contains(nameof(OutsideSeamFixture));
    }

    private static string[] FriendNames(Assembly assembly) =>
        [
            .. assembly
                .GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName.Split(',')[0]),
        ];

    private static IReadOnlyList<string> FindDependencies(
        Assembly consumer,
        string[] allowedNamespaces,
        bool internalOnly
    )
    {
        var forbidden = SourceAssemblies
            .Load(SourceAssemblies.XPath)
            .GetTypes()
            .Where(type =>
                !type.IsNested
                && !(internalOnly && type.IsPublic)
                && !string.IsNullOrWhiteSpace(type.Namespace)
                && !allowedNamespaces.Contains(type.Namespace)
                && IsXPathType(type)
            )
            .Select(type => type.FullName!)
            .ToArray();

        return forbidden.Length == 0
            ? []
            : Types.InAssembly(consumer).ShouldNot().HaveDependencyOnAny(forbidden).GetResult().FailingTypeNames ?? [];
    }

    // A consumer with access to the internals binds the embedded attributes, polyfills, and synthesized helper types of the
    // compiler (nullable, readonly, ref struct, collection expressions) to the copies in the XPath assembly instead of
    // embedding its own. Only the types that the XPath package declares in its own namespaces are seam candidates.
    private static bool IsXPathType(Type type) =>
        type.Namespace is { } ns && ns.StartsWith(SourceAssemblies.XPath, StringComparison.Ordinal);

    /// <summary>Violating fixture: depends on a type of the XPath assembly outside the seam namespaces.</summary>
    internal static class OutsideSeamFixture
    {
        internal static XPathQName Create() => new("urn:x", "x");
    }
}
