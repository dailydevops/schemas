namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Seams;

public class StxPatternMatcherTests
{
    // Chain notation, space separated, node last: "a p:b @c #text #cdata #comment ?target". Empty is the document node.
    private static StxNodeEvent ToEvent(string token)
    {
        if (token == "#text")
        {
            return new StxNodeEvent(StxNodeKind.Text);
        }
        if (token == "#cdata")
        {
            return new StxNodeEvent(StxNodeKind.Cdata);
        }
        if (token == "#comment")
        {
            return new StxNodeEvent(StxNodeKind.Comment);
        }
        if (token[0] == '?')
        {
            return new StxNodeEvent(StxNodeKind.ProcessingInstruction, localName: token[1..]);
        }

        var kind = token[0] == '@' ? StxNodeKind.Attribute : StxNodeKind.Element;
        var name = kind == StxNodeKind.Attribute ? token[1..] : token;
        var colon = name.IndexOf(':', System.StringComparison.Ordinal);
        return colon < 0
            ? new StxNodeEvent(kind, null, name)
            : new StxNodeEvent(kind, name[..colon], name[(colon + 1)..]);
    }

    private static bool Match(string pattern, string chain)
    {
        System.ArgumentNullException.ThrowIfNull(chain);
        var parsed = StxPatternParser.TryParse(
            pattern,
            new DocumentLocation("file:///schema.sch", 1, 1),
            out var p,
            out _
        );
        if (!parsed)
        {
            throw new System.InvalidOperationException(pattern);
        }
        var events = chain.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(ToEvent).ToList();
        return StxPatternMatcher.IsMatch(p, events);
    }

    [Test]
    public async Task IsMatch_WithNullArguments_Throws()
    {
        var pattern = new StxPattern([]);
        var chain = new[] { new StxNodeEvent(StxNodeKind.Element, null, "a") };

        await Assert.That(() => StxPatternMatcher.IsMatch(null!, chain)).Throws<System.ArgumentNullException>();
        await Assert.That(() => StxPatternMatcher.IsMatch(pattern, null!)).Throws<System.ArgumentNullException>();
    }

    [Test]
    public async Task IsMatch_WithUnknownTestKind_DoesNotMatch()
    {
        var step = new StxPatternStep(false, false, new StxNodeTest((StxNodeTestKind)99, null, null));
        var pattern = new StxPattern([new StxPathPattern(false, [step])]);

        await Assert
            .That(StxPatternMatcher.IsMatch(pattern, [new StxNodeEvent(StxNodeKind.Element, null, "a")]))
            .IsFalse();
    }

    [Test]
    [Arguments("p:a", "q", "urn:x", "a", true)]
    [Arguments("p:a", "p", "urn:other", "a", false)]
    [Arguments("p:a", null, "urn:x", "a", true)]
    [Arguments("p:a", "q", "urn:x", "b", false)]
    [Arguments("p:*", "q", "urn:x", "b", true)]
    [Arguments("p:*", "p", "urn:other", "b", false)]
    [Arguments("p:a", "p", "urn:x", "a", true)]
    public async Task IsMatch_WithNamespaceBinding_ComparesTheNamespaceNotThePrefix(
        string pattern,
        string? prefix,
        string namespaceName,
        string local,
        bool expected
    )
    {
        _ = StxPatternParser.TryParse(pattern, new DocumentLocation("file:///schema.sch", 1, 1), out var p, out _);
        var bound = new StxPattern(p.Alternatives, new Dictionary<string, string> { ["p"] = "urn:x" });
        var node = new StxNodeEvent(StxNodeKind.Element, prefix, local, namespaceName);

        await Assert.That(StxPatternMatcher.IsMatch(bound, [node])).IsEqualTo(expected);
    }

    [Test]
    public async Task IsMatch_WithAnUnboundPrefix_ComparesThePrefixLexically()
    {
        _ = StxPatternParser.TryParse("p:a", new DocumentLocation("file:///schema.sch", 1, 1), out var p, out _);
        var bound = new StxPattern(p.Alternatives, new Dictionary<string, string>());

        await Assert
            .That(StxPatternMatcher.IsMatch(bound, [new StxNodeEvent(StxNodeKind.Element, "p", "a", "urn:y")]))
            .IsTrue();
    }

    [Test]
    [Arguments("a", "a", true)]
    [Arguments("a", "x a", true)]
    [Arguments("a", "b", false)]
    [Arguments("a", "p:a", false)]
    [Arguments("p:a", "p:a", true)]
    [Arguments("p:a", "q:a", false)]
    [Arguments("p:a", "a", false)]
    [Arguments("*", "a", true)]
    [Arguments("*", "@a", false)]
    [Arguments("*", "#text", false)]
    [Arguments("p:*", "p:a", true)]
    [Arguments("p:*", "q:a", false)]
    [Arguments("*:a", "q:a", true)]
    [Arguments("*:a", "a", true)]
    [Arguments("*:a", "q:b", false)]
    [Arguments("@a", "x @a", true)]
    [Arguments("@a", "x a", false)]
    [Arguments("@a", "x @b", false)]
    [Arguments("@*", "x @b", true)]
    [Arguments("@*", "x b", false)]
    [Arguments("a/b", "a b", true)]
    [Arguments("a/b", "x a b", true)]
    [Arguments("a/b", "a x b", false)]
    [Arguments("a//b", "a x y b", true)]
    [Arguments("a//b", "a b", true)]
    [Arguments("a//b", "x b", false)]
    [Arguments("a/@b", "a @b", true)]
    [Arguments("a/@b", "x a @b", true)]
    [Arguments("a/@b", "a x @b", false)]
    [Arguments("a//@b", "a x @b", true)]
    [Arguments("/", "", true)]
    [Arguments("/", "a", false)]
    [Arguments("a", "", false)]
    [Arguments("/a", "a", true)]
    [Arguments("/a", "x a", false)]
    [Arguments("/a/b", "a b", true)]
    [Arguments("/a/b", "x a b", false)]
    [Arguments("//a", "x y a", true)]
    [Arguments("//a", "a", true)]
    [Arguments("//a/b", "x a b", true)]
    [Arguments("a | b", "b", true)]
    [Arguments("a | b", "a", true)]
    [Arguments("a | b", "c", false)]
    [Arguments("/ | a", "", true)]
    [Arguments("node()", "a", true)]
    [Arguments("node()", "#text", true)]
    [Arguments("node()", "#comment", true)]
    [Arguments("node()", "?t", true)]
    [Arguments("node()", "@a", false)]
    [Arguments("node()", "", false)]
    [Arguments("text()", "#text", true)]
    [Arguments("text()", "#cdata", true)]
    [Arguments("text()", "#comment", false)]
    [Arguments("cdata()", "#cdata", true)]
    [Arguments("cdata()", "#text", false)]
    [Arguments("comment()", "a #comment", true)]
    [Arguments("comment()", "#text", false)]
    [Arguments("processing-instruction()", "?t", true)]
    [Arguments("processing-instruction()", "#comment", false)]
    [Arguments("processing-instruction('t')", "?t", true)]
    [Arguments("processing-instruction('t')", "?u", false)]
    [Arguments("a/text()", "a #text", true)]
    [Arguments("a/text()", "b #text", false)]
    [Arguments("a//text()", "a b #text", true)]
    [Arguments("a/b", "b", false)]
    [Arguments("a//b", "b", false)]
    [Arguments("p:*", "@a", false)]
    [Arguments("*:a", "@a", false)]
    [Arguments("@p:a", "x @p:a", true)]
    [Arguments("@p:*", "x @p:a", true)]
    [Arguments("@*:a", "x @q:a", true)]
    [Arguments("processing-instruction('t')", "a", false)]
    [Arguments("/a", "", false)]
    public async Task IsMatch_OfPatternAndChain_ReturnsExpected(string pattern, string chain, bool expected) =>
        await Assert.That(Match(pattern, chain)).IsEqualTo(expected);
}
