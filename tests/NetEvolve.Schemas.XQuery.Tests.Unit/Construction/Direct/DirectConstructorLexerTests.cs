namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;

using System.Text;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Syntax.Lexer;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct.DirectTestSupport;

/// <summary>The lexer mode stack of the direct constructors and a fuzz-style corpus of unbalanced input.</summary>
public class DirectConstructorLexerTests
{
    private const string Valid =
        "<a x=\"1{2}3\" y='{{q}}'>t&lt;{ <b c=\"{1}\">{ for $i in 1 to 2 return <i>{$i}</i> }</b> }u<d/></a>";

    [Test]
    public async Task ModeStack_PushAndPop_FollowTheNesting()
    {
        var stack = new XQueryModeStack(4);

        await Assert.That(stack.Current).IsEqualTo(XQueryLexerMode.Operator);
        await Assert.That(stack.TryPush(XQueryLexerMode.ElementContent)).IsTrue();
        await Assert.That(stack.TryPush(XQueryLexerMode.QuotAttributeValue)).IsTrue();
        await Assert.That(stack.Current).IsEqualTo(XQueryLexerMode.QuotAttributeValue);
        await Assert.That(stack.Pop()).IsEqualTo(XQueryLexerMode.QuotAttributeValue);
        await Assert.That(stack.Current).IsEqualTo(XQueryLexerMode.ElementContent);
        await Assert.That(stack.Depth).IsEqualTo(1);
    }

    [Test]
    public async Task ModeStack_PastTheLimit_RefusesTheModeInsteadOfGrowing()
    {
        var stack = new XQueryModeStack(2);

        await Assert.That(stack.TryPush(XQueryLexerMode.ElementContent)).IsTrue();
        await Assert.That(stack.TryPush(XQueryLexerMode.ElementContent)).IsTrue();
        await Assert.That(stack.TryPush(XQueryLexerMode.ElementContent)).IsFalse();
    }

    [Test]
    public async Task ModeStack_PopOnTheBase_StaysInOperatorMode()
    {
        var stack = new XQueryModeStack(2);

        await Assert.That(stack.Pop()).IsEqualTo(XQueryLexerMode.Operator);
        await Assert.That(stack.Depth).IsEqualTo(0);
    }

    [Test]
    public async Task ValidQuery_IsAccepted() => await Assert.That(Compile(Valid)).IsEqualTo(string.Empty);

    // Every proper prefix of a valid query is unbalanced: it must compile to the diagnostic XPST0003 and never throw anything else.
    [Test]
    public async Task EveryPrefixOfAValidQuery_RaisesXPST0003OrIsValid()
    {
        var unexpected = new List<string>();
        for (var length = 1; length < Valid.Length; length++)
        {
            var code = Compile(Valid.Substring(0, length));
            if (code is not ("XPST0003" or ""))
            {
                unexpected.Add(length + ":" + code);
            }
        }

        await Assert.That(unexpected).IsEmpty();
    }

    // Every single deletion and every single insertion of a delimiter.
    [Test]
    public async Task EveryMutationOfAValidQuery_NeverThrows()
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "",
            "XPST0003",
            "XPST0081",
            "XQST0022",
            "XQST0040",
            "XQST0046",
            "XQST0070",
            "XQST0071",
            "XQST0085",
            "XPST0008",
            "XPST0017",
            "XPST0051",
        };
        var unexpected = new List<string>();
        foreach (var delimiter in new[] { "<", ">", "/", "{", "}", "\"", "'", "&", ";", "=", " " })
        {
            for (var i = 0; i <= Valid.Length; i++)
            {
                var inserted = Valid.Insert(i, delimiter);
                var deleted = i < Valid.Length ? Valid.Remove(i, 1) : Valid;
                foreach (var query in new[] { inserted, deleted })
                {
                    var code = Compile(query);
                    if (!allowed.Contains(code))
                    {
                        unexpected.Add(query + " => " + code);
                    }
                }
            }
        }

        await Assert.That(unexpected).IsEmpty();
    }

    [Test]
    [Arguments("<a>{{{{{{")]
    [Arguments("<a>{}}}{{")]
    [Arguments("}<a/>")]
    [Arguments("{<a/>}")]
    [Arguments("<a b=\"{<c d='{\"")]
    [Arguments("<a b='{ \"x }'/>")]
    [Arguments("<a>{ \"x</a>")]
    [Arguments("<a>{ (1, 2 }</a>")]
    [Arguments("<a>{ <b> }</a>")]
    [Arguments("<a>{ </a> }")]
    [Arguments("<a b=\"{ \"/>")]
    [Arguments("<<<<<<")]
    [Arguments("<a<a<a<a")]
    [Arguments("<a></a></a></a>")]
    [Arguments("<a>&amp</a>")]
    [Arguments("<a>&#x</a>")]
    [Arguments("<a>\0</a>")]
    [Arguments("<a b=\"\0\"/>")]
    [Arguments("<a>\uD800</a>")]
    public async Task UnbalancedInput_RaisesXPST0003(string query) =>
        await Assert.That(Compile(query)).IsEqualTo("XPST0003");

    [Test]
    public async Task DeepElementNesting_IsBoundedByTheNestingLimit()
    {
        var text = new StringBuilder();
        for (var i = 0; i < 20_000; i++)
        {
            _ = text.Append("<a>");
        }

        await Assert.That(Compile(text.ToString())).IsEqualTo("XPST0003");

        for (var i = 0; i < 20_000; i++)
        {
            _ = text.Append("</a>");
        }

        await Assert.That(Compile(text.ToString())).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task DeepEnclosedNesting_IsBoundedByTheNestingLimit()
    {
        var open = new StringBuilder();
        for (var i = 0; i < 20_000; i++)
        {
            _ = open.Append("<a>{");
        }

        await Assert.That(Compile(open.ToString())).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task NestingWithinTheLimit_Compiles()
    {
        var text = new StringBuilder();
        for (var i = 0; i < 40; i++)
        {
            _ = text.Append("<a>{");
        }

        _ = text.Append('1');
        for (var i = 0; i < 40; i++)
        {
            _ = text.Append("}</a>");
        }

        await Assert.That(Compile(text.ToString())).IsEqualTo(string.Empty);
    }

    private static string Compile(string query)
    {
        var result = XQueryCompiler.TryCompile(query);
        return result.Success ? string.Empty : result.Diagnostic.Code;
    }
}
