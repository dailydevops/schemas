namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Seams;

public class StxPatternMatcherTests
{
    // Chain notation, space separated, node last: "a p:b @c #text #cdata #comment ?target". Empty is the document node.
    // An element token may carry attributes: "a{b=x,c=y}"; an attribute token its value: "@b=x".
    private static StxNodeEvent ToEvent(string token)
    {
        var open = token.IndexOf('{', System.StringComparison.Ordinal);
        if (open > 0)
        {
            var attributes = token[(open + 1)..^1]
                .Split(',', System.StringSplitOptions.RemoveEmptyEntries)
                .Select(a => a.Split('='))
                .ToDictionary(a => a[0], a => a[1]);
            var bare = ToEvent(token[..open]);
            return new StxNodeEvent(bare.Kind, bare.Prefix, bare.LocalName, bare.NamespaceUri, attributes: attributes);
        }

        var equals = token.IndexOf('=', System.StringComparison.Ordinal);
        if (equals > 0 && token[0] == '@')
        {
            var bare = ToEvent(token[..equals]);
            return new StxNodeEvent(
                bare.Kind,
                bare.Prefix,
                bare.LocalName,
                bare.NamespaceUri,
                value: token[(equals + 1)..]
            );
        }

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
    [Arguments("a[@b]", "a{b=x}", true)]
    [Arguments("a[@b]", "a{c=x}", false)]
    [Arguments("a[@b]", "a", false)]
    [Arguments("a[@b='x']", "a{b=x}", true)]
    [Arguments("a[@b='x']", "a{b=y}", false)]
    [Arguments("a[@b='x' and @c='y']", "a{b=x,c=y}", true)]
    [Arguments("a[@b='x' and @c='y']", "a{b=x,c=z}", false)]
    [Arguments("a[@b='x' or @c='y']", "a{b=q,c=y}", true)]
    [Arguments("a[not(@b)]", "a{c=x}", true)]
    [Arguments("a[not(@b)]", "a{b=x}", false)]
    [Arguments("a[starts-with(@b,'x')]", "a{b=xy}", true)]
    [Arguments("a[@n > 3]", "a{n=10}", true)]
    [Arguments("a[@n > 3]", "a{n=2}", false)]
    [Arguments("b[@c]", "a{c=x} b", false)]
    [Arguments("a[@c]/b", "a{c=x} b", true)]
    [Arguments("a[@c]/b", "a{d=x} b", false)]
    [Arguments("a[@c]//b", "a{c=x} m b", true)]
    [Arguments("a[@c]//b", "a{d=x} m b", false)]
    [Arguments("a[@c]//b[@d]", "a{c=x} m{z=1} b{d=1}", true)]
    [Arguments("a[@c]//b[@d]", "a{c=x} m b", false)]
    [Arguments("//a[@c]/b", "r a{c=x} b", true)]
    [Arguments("a[@c] | b", "b", true)]
    [Arguments("a[@c] | b", "a", false)]
    [Arguments("a/@b[.='x']", "a @b=x", true)]
    [Arguments("a/@b[.='x']", "a @b=y", false)]
    [Arguments("@b[.='x']", "a{b=x} @b=x", true)]
    [Arguments("node()[@b]", "#text", false)]
    [Arguments("node()[@b]", "a{b=1}", true)]
    public async Task IsMatch_WithAnAttributePredicate_TestsTheAttributesOfTheStepNode(
        string pattern,
        string chain,
        bool expected
    ) => await Assert.That(Match(pattern, chain)).IsEqualTo(expected);

    [Test]
    public async Task IsMatch_WithAPredicate_ChecksTheAttributesOfTheMatchedAncestor()
    {
        // The predicate of an ancestor step reads that ancestor's own attributes, not the node's.
        await Assert.That(Match("a[@c]/b[@d]", "a{c=1} b{d=1}")).IsTrue();
        await Assert.That(Match("a[@c]/b[@d]", "a{d=1} b{c=1}")).IsFalse();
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
