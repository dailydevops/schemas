namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The host members that read a variable name and a sequence type, which a host language needs for a binding such as <c>$v as T</c>.</summary>
public class HostBindingSeamTests
{
    // Host construct "bind $name as Type", read through the two host members.
    private sealed class BindHost : IExpressionParserExtension
    {
        public QualifiedName? Name { get; private set; }

        public SequenceType? Type { get; private set; }

        public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var token = parser.Current;
            if (token.Kind != XPathTokenKind.Name || !parser.TextOf(token).SequenceEqual("bind"))
            {
                return false;
            }

            _ = parser.Advance();
            parser.Expect(XPathTokenKind.Dollar);
            Name = parser.ParseVariableNameHost();
            parser.ResumeAt(parser.Current.Span.Offset + 2);
            Type = parser.ParseSequenceTypeHost();
            expression = new HostNode(parser.SpanFrom(token.Span.Offset));
            return true;
        }

        public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }
    }

    [Test]
    [Arguments("bind $x as xs:integer", "x", "ExactlyOne")]
    [Arguments("bind $p:y as xs:string*", "y", "ZeroOrMore")]
    [Arguments("bind $z as item()+", "z", "OneOrMore")]
    [Arguments("bind $z as xs:date?", "z", "ZeroOrOne")]
    public async Task HostMembers_ReadAVariableNameAndASequenceType(string text, string local, string occurrence)
    {
        ArgumentNullException.ThrowIfNull(text);
        var host = new BindHost();

        var parsed = XPathParser.TryParseAt(
            text,
            0,
            XPathVersion.V20,
            XPathParser.MaxNestingDepth,
            host,
            out var expression,
            out var end,
            out _
        );

        await Assert.That(parsed).IsTrue();
        await Assert.That(expression).IsTypeOf<HostNode>();
        await Assert.That(end).IsEqualTo(text.Length);
        await Assert.That(host.Name!.LocalName).IsEqualTo(local);
        await Assert.That(host.Type!.Occurrence.ToString()).IsEqualTo(occurrence);
    }

    [Test]
    public async Task HostMembers_ANonNameAfterTheDollar_RaiseXPST0003()
    {
        var parsed = XPathParser.TryParseAt(
            "bind $1 as xs:integer",
            0,
            XPathVersion.V20,
            XPathParser.MaxNestingDepth,
            new BindHost(),
            out _,
            out _,
            out var diagnostic
        );

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo(XPathErrorCodes.XPST0003.ToString());
    }
}
