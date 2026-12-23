namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;

using System;
using System.Collections.Generic;
using System.Linq;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Parser;

public class ParserExtensionTests
{
    // Host primary: the name "hostprim" and a direct-constructor-like "<a/>" that the host scans itself.
    private sealed class PrimaryHost : IExpressionParserExtension
    {
        public int Calls { get; private set; }

        public int Hits { get; private set; }

        public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }

        public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
        {
            Calls++;
            expression = null;
            var token = parser.Current;
            if (token.Kind == XPathTokenKind.Name && parser.TextOf(token).SequenceEqual("hostprim"))
            {
                _ = parser.Advance();
                Hits++;
                expression = new HostNode(parser.SpanFrom(token.Span.Offset));
                return true;
            }

            if (token.Kind == XPathTokenKind.Less)
            {
                var close = parser.Text.Slice(token.Span.Offset).IndexOf("/>".AsSpan());
                if (close < 0)
                {
                    return false;
                }

                var end = token.Span.Offset + close + 2;
                parser.ResumeAt(end);
                Hits++;
                expression = new HostNode(new SourceSpan(token.Span.Offset, end - token.Span.Offset));
                return true;
            }

            return false;
        }
    }

    // Host keyword: "for $x in E order by E return E" starts an ExprSingle; the host reads the clauses itself.
    private sealed class FlworHost : IExpressionParserExtension
    {
        public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (parser.Current.Kind != XPathTokenKind.For)
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = parser.Advance();
            parser.Expect(XPathTokenKind.Dollar);
            _ = parser.Advance();
            parser.Expect(XPathTokenKind.In);
            var source = parser.ParseNestedExprSingle();
            parser.ExpectName("order");
            parser.ExpectName("by");
            var key = parser.ParseNestedExprSingle();
            parser.Expect(XPathTokenKind.Return);
            var result = parser.ParseNestedExprSingle();
            expression = new HostNode(parser.SpanFrom(start), source, key, result);
            return true;
        }

        public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }
    }

    // Host keyword "pair": reads "pair ( Expr )" with the nested Expr, and fails through the host members.
    private sealed class PairHost : IExpressionParserExtension
    {
        public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }

        public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            if (parser.Current.Kind != XPathTokenKind.Name || !parser.TextOf(parser.Current).SequenceEqual("pair"))
            {
                return false;
            }

            var start = parser.Current.Span.Offset;
            _ = parser.Advance();
            parser.Expect(XPathTokenKind.LeftParen);
            var inner = parser.ParseNestedExpr();
            if (parser.Current.Kind != XPathTokenKind.RightParen)
            {
                throw parser.Failure();
            }

            _ = parser.Advance();
            expression = new HostNode(parser.SpanFrom(start), inner);
            return true;
        }
    }

    private sealed class Declining : IExpressionParserExtension
    {
        public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }

        public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            return false;
        }
    }

    private static int Count(SyntaxNode node)
    {
        var count = node is HostNode ? 1 : 0;
        foreach (var child in node.Children)
        {
            count += Count(child);
        }

        return count;
    }

    // Every position where XPath accepts a primary expression.
    [Test]
    [Arguments("hostprim", 1)]
    [Arguments("1 + hostprim", 1)]
    [Arguments("hostprim + 1", 1)]
    [Arguments("(hostprim)", 1)]
    [Arguments("a[hostprim]", 1)]
    [Arguments("a/hostprim", 1)]
    [Arguments("hostprim/a", 1)]
    [Arguments("hostprim[1]", 1)]
    [Arguments("f(hostprim, hostprim)", 2)]
    [Arguments("if (hostprim) then hostprim else hostprim", 3)]
    [Arguments("for $x in hostprim return hostprim", 2)]
    [Arguments("some $x in hostprim satisfies hostprim", 2)]
    [Arguments("hostprim | hostprim", 2)]
    [Arguments("hostprim, hostprim", 2)]
    [Arguments("-hostprim", 1)]
    [Arguments("hostprim cast as xs:integer", 1)]
    [Arguments("f(<a/>)", 1)]
    [Arguments("(<a/>, 1)", 1)]
    public async Task Parse_PrimaryHandler_IsCalledAtEveryPrimaryPosition(string text, int hits)
    {
        var host = new PrimaryHost();

        var ok = XPathParser.TryParse(text, XPathVersion.V20, 100, host, out var expression, out var diagnostic);

        await Assert.That(ok).IsTrue();
        await Assert.That(host.Hits).IsEqualTo(hits);
        await Assert.That(Count(expression!)).IsEqualTo(hits);
        await Assert.That(diagnostic.Message).IsEmpty();
    }

    [Test]
    [Arguments("let $x := hostprim return hostprim", 2)]
    [Arguments("(1,2)!hostprim", 1)]
    [Arguments("map { 'a': hostprim }", 1)]
    [Arguments("[hostprim, hostprim]", 2)]
    [Arguments("function($a) { hostprim }", 1)]
    [Arguments("$m?(hostprim)", 1)]
    public async Task Parse_PrimaryHandler_IsCalledInXPath31Positions(string text, int hits)
    {
        var host = new PrimaryHost();

        var ok = XPathParser.TryParse(text, XPathVersion.V31, 100, host, out var expression, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(Count(expression!)).IsEqualTo(hits);
    }

    [Test]
    public async Task Parse_FlworHost_ParsesNestedExprSingleThroughOneGrammar()
    {
        var ok = XPathParser.TryParse(
            "(for $x in 1 to 3 order by $x + 1 return $x * 2)",
            XPathVersion.V20,
            100,
            new FlworHost(),
            out var expression,
            out _
        );

        var paren = (ParenthesizedExpression)expression!;
        var host = (HostNode)paren.Inner!;
        await Assert.That(ok).IsTrue();
        await Assert.That(host.Children.Count).IsEqualTo(3);
        await Assert.That(host.Children[0]).IsTypeOf<RangeExpression>();
        await Assert.That(host.Children[1]).IsTypeOf<ArithmeticExpression>();
        await Assert.That(host.Location.Offset).IsEqualTo(1);
        await Assert.That(host.Location.Length).IsEqualTo(46);
    }

    [Test]
    public async Task Parse_FlworHost_IsCalledAtEveryExprSinglePosition()
    {
        var ok = XPathParser.TryParse(
            "f(for $x in 1 order by $x return $x, (for $y in 1 order by $y return $y))",
            XPathVersion.V20,
            100,
            new FlworHost(),
            out var expression,
            out _
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(Count(expression!)).IsEqualTo(2);
    }

    [Test]
    public async Task Parse_NestedHostExpressions_CountTowardTheNestingBound()
    {
        var text = string.Concat(Enumerable.Repeat("(for $x in 1 order by 1 return ", 60)) + "1" + new string(')', 60);

        var ok = XPathParser.TryParse(text, XPathVersion.V20, 100, new FlworHost(), out _, out var diagnostic);

        await Assert.That(ok).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
    }

    private static readonly string[] Corpus =
    [
        "1 + 2",
        "a/b[c = 'd']//e",
        "for $x in (1,2) return $x * 2",
        "if (a) then b else c",
        "f(g(1), 'x')",
        "(((((1)))))",
        "1 +",
        "a[",
        "for $x in return 1",
        "@",
        "'unterminated",
        "1 (: comment",
        "a/",
        "/ * 5",
        "1 instance of xs:integer+",
        "typeswitch(1)",
    ];

    [Test]
    [MethodDataSource(nameof(CorpusArguments))]
    public async Task Parse_DecliningHost_IsIdenticalToNoHost(string text, XPathVersion version)
    {
        var plainOk = XPathParser.TryParse(text, version, 100, out var plain, out var plainDiagnostic);
        var hostOk = XPathParser.TryParse(text, version, 100, new Declining(), out var hosted, out var hostDiagnostic);

        await Assert.That(hostOk).IsEqualTo(plainOk);
        await Assert.That(hostDiagnostic).IsEqualTo(plainDiagnostic);
        await Assert.That(TreeComparer.Diff(plain, hosted)).IsNull();
    }

    public static IEnumerable<Func<(string, XPathVersion)>> CorpusArguments()
    {
        foreach (var text in Corpus)
        {
            foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31 })
            {
                yield return () => (text, version);
            }
        }
    }

    [Test]
    public async Task Parse_NestingBound_AndDiagnosticAreUnchanged()
    {
        var text = new string('(', 101) + "1" + new string(')', 101);

        var ok = XPathParser.TryParse(text, XPathVersion.V20, 100, out _, out var diagnostic);

        await Assert.That(ok).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsEqualTo(100);
        await Assert.That(diagnostic.Length).IsEqualTo(1);
    }

    [Test]
    public async Task TryParseAt_StartsAtTheOffsetAndReturnsWhereTheExpressionEnds()
    {
        const string text = "<a>{1 + 2}</a>";

        var ok = XPathParser.TryParseAt(text, 4, XPathVersion.V30, 100, null, out var expression, out var end, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(expression).IsTypeOf<ArithmeticExpression>();
        await Assert.That(expression!.Location.Offset).IsEqualTo(4);
        await Assert.That(end).IsEqualTo(9);
        await Assert.That(text[end]).IsEqualTo('}');
    }

    [Test]
    public async Task TryParseAt_ReportsDiagnosticsAtAbsoluteOffsets()
    {
        const string text = "<a>{1 + }</a>";

        var ok = XPathParser.TryParseAt(text, 4, XPathVersion.V30, 100, null, out _, out _, out var diagnostic);

        await Assert.That(ok).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsEqualTo(8);
    }

    [Test]
    public async Task TryParseAt_AtTheEndOfTheInput_ReturnsTheLength()
    {
        var ok = XPathParser.TryParseAt("x 1 + 2", 2, XPathVersion.V20, 100, null, out _, out var end, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(end).IsEqualTo(7);
    }

    [Test]
    public async Task TryParseAt_WithAHost_UsesTheHandlers()
    {
        var host = new PrimaryHost();

        var ok = XPathParser.TryParseAt(
            "{hostprim}",
            1,
            XPathVersion.V30,
            100,
            host,
            out var expression,
            out var end,
            out _
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(expression).IsTypeOf<HostNode>();
        await Assert.That(end).IsEqualTo(9);
    }

    [Test]
    public async Task Parse_NestedExpr_KeepsTheCommaSeparatedList()
    {
        var ok = XPathParser.TryParse("pair(1, 2)", XPathVersion.V20, 100, new PairHost(), out var expression, out _);

        var host = (HostNode)expression!;
        await Assert.That(ok).IsTrue();
        await Assert.That(host.Children[0]).IsTypeOf<SequenceExpression>();
    }

    [Test]
    public async Task Parse_HostFailure_IsXPST0003AtTheCurrentToken()
    {
        var ok = XPathParser.TryParse("pair(1 2)", XPathVersion.V20, 100, new PairHost(), out _, out var diagnostic);

        await Assert.That(ok).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsEqualTo(7);
    }

    [Test]
    public async Task Parse_ExpectNameMismatch_IsXPST0003()
    {
        var ok = XPathParser.TryParse(
            "for $x in 1 sort by 1 return 1",
            XPathVersion.V20,
            100,
            new FlworHost(),
            out _,
            out var diagnostic
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
        await Assert.That(diagnostic.Offset).IsEqualTo(12);
    }
}
