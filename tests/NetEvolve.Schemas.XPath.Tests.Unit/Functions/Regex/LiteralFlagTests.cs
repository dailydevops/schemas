namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Regex;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The flag <c>q</c> of Functions and Operators 3.0 and later (#404) through the default catalog: <c>fn:matches</c>, <c>fn:replace</c>,
/// and <c>fn:tokenize</c> treat the pattern as literal text under XPath 3.0 and 3.1, and reject the flag with <c>FORX0001</c> under
/// XPath 2.0. The compiler enables XPath 2.0 only for now, so the XPath 3.x calls go through the registry.
/// </summary>
public class LiteralFlagTests
{
    [Test]
    [Arguments("a.c", "xa.cx", "q", "true")]
    [Arguments("a.c", "xabcx", "q", "false")]
    [Arguments("a.c", "xA.Cx", "qi", "true")]
    [Arguments("a.c", "xAbCx", "qi", "false")]
    [Arguments("^a+$", "^a+$", "q", "true")]
    [Arguments("a.c", "a\nc", "qs", "false")]
    [Arguments("a b", "a b", "qx", "true")]
    [Arguments("(", "x(", "q", "true")]
    [Arguments("a.c", "xabcx", "", "true")]
    public async Task Matches_WithQ_ComparesText(string pattern, string input, string flags, string expected) =>
        await Assert.That(Run(XPathVersion.V31, "matches", input, pattern, flags)).IsEqualTo(expected);

    [Test]
    [Arguments("a.b a.b axb", "a.", "-", "q", "-b -b axb")]
    [Arguments("1+1=2", "1+1", "\\$", "q", "\\$=2")]
    [Arguments("a.b", ".", "$1", "q", "a$1b")]
    [Arguments("a.b", ".", "\\\\", "q", "a\\\\b")]
    [Arguments("a.b", ".", "$", "q", "a$b")]
    [Arguments("a.b", ".", "x\\", "qx", "ax\\b")]
    [Arguments("a.b", ".", "$0", "", "a.b")]
    [Arguments("A.b", "a.", "-", "qi", "-b")]
    [Arguments("a(b)c", "(b)", "<$0>", "q", "a<$0>c")]
    public async Task Replace_WithQ_ReplacesTheTextOfThePattern(
        string input,
        string pattern,
        string replacement,
        string flags,
        string expected
    ) => await Assert.That(Run(XPathVersion.V30, "replace", input, pattern, replacement, flags)).IsEqualTo(expected);

    [Test]
    [Arguments("a.b.c", ".", "q", "a|b|c")]
    [Arguments("1|2|3", "|", "q", "1|2|3")]
    [Arguments("aX.b", "x.", "qi", "a|b")]
    public async Task Tokenize_WithQ_SplitsAtTheText(string input, string pattern, string flags, string expected) =>
        await Assert.That(Run(XPathVersion.V31, "tokenize", input, pattern, flags)).IsEqualTo(expected);

    [Test]
    [Arguments("matches('a.b', 'a.b', 'q')")]
    [Arguments("matches('a', 'a', 'qi')")]
    [Arguments("replace('a.b', '.', '-', 'q')")]
    [Arguments("tokenize('a.b', '.', 'q')")]
    public async Task UnderXPath20_TheFlagQ_IsFORX0001(string expression) =>
        await Assert.That(ApiFixture.Run(expression)).IsEqualTo("error:FORX0001");

    [Test]
    [Arguments("matches", XPathVersion.V30)]
    [Arguments("matches", XPathVersion.V31)]
    [Arguments("tokenize", XPathVersion.V31)]
    public async Task UnderXPath3_AnInvalidFlag_IsStillFORX0001(string name, XPathVersion version)
    {
        var failure = Assert.Throws<XPathException>(() => Run(version, name, "a", "a", "z"));

        await Assert.That(failure.Diagnostic.Code.ToString()).IsEqualTo("FORX0001");
    }

    private static string Run(XPathVersion version, string name, params string[] arguments)
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();
        var resolved = FunctionCatalog.Default.Registry.TryResolve(
            statics,
            new XPathQName(ApiFixture.FunctionNamespace, name),
            arguments.Length,
            XPathHostRequirements.None,
            out var function
        );
        if (!resolved)
        {
            throw new InvalidOperationException($"{name}#{arguments.Length} does not resolve under {version}.");
        }

        using var context = new XPathEvaluationContext();
        var values = arguments.Select(a => XdmSequence.Create(XdmItem.FromString(a))).ToArray();
        return ApiFixture.Render(function!.Call(context, values));
    }
}
