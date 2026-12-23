namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;

/// <summary>Which predicates of a path step the lowering compiles to a node predicate that runs without a focus (#999).</summary>
public class PredicateCompilationTests
{
    [Test]
    [Arguments("/r/i[@k = 'a']", true)]
    [Arguments("/r/i['a' = @k]", true)]
    [Arguments("/r/i[k != 'a']", true)]
    [Arguments("/r/i[. = 'p']", true)]
    [Arguments("/r/i[text() >= 'a']", true)]
    [Arguments("/r/i[@k = 1]", true)]
    [Arguments("/r/i[@k > 1.5]", true)]
    [Arguments("/r/i[1e2 <= @k]", true)]
    [Arguments("/r/i[. = 2]", true)]
    [Arguments("/r/i[k < 3]", true)]
    [Arguments("/r/i[@k = -1]", true)]
    [Arguments("/r/i[@k = 1 + 1]", true)]
    [Arguments("/r/i[@k = 1 + @n]", false)]
    [Arguments("/r/i[@k = 1][@n = 2]", false)]
    [Arguments("/r/i[1 = 1]", false)]
    [Arguments("/r/i[@k eq 1]", false)]
    [Arguments("/r/i[@k = (1, 2)]", false)]
    [Arguments("/r/i[@k = xs:date('2020-01-01')]", false)]
    [Arguments("/r/i[@k = @n]", false)]
    [Arguments("/r/i[@k eq 'a']", false)]
    [Arguments("/r/i[@k = 'a'][@n = '1']", false)]
    [Arguments("/r/i[@k/x = 'a']", true)]
    [Arguments("/r/i[a/b/c = 'a']", true)]
    [Arguments("/r/i[a/b/c = 3]", true)]
    [Arguments("/r/i['a' = a/b/@c]", true)]
    [Arguments("/r/i[a/b/text() = 'a']", true)]
    [Arguments("/r/i[a/self::a/b = 'a']", true)]
    [Arguments("/r/i[a/b/c/d/e/f/g/h = 'a']", true)]
    [Arguments("/r/i[a/b/c/d/e/f/g/h/i = 'a']", false)]
    [Arguments("/r/i[a/b/comment() = 'a']", false)]
    [Arguments("/r/i[a/b/c[1] = 'a']", false)]
    [Arguments("/r/i[a/b/c[. = 'a'] = 'a']", false)]
    [Arguments("/r/i[a/../c = 'a']", false)]
    [Arguments("/r/i[a//c = 'a']", false)]
    [Arguments("/r/i[descendant::c = 'a']", false)]
    [Arguments("/r/i[(a/b) = 'a']", true)]
    [Arguments("/r/i[@k]", true)]
    [Arguments("/r/i[k]", true)]
    [Arguments("/r/i[a/b/c]", true)]
    [Arguments("/r/i[a/@k]", true)]
    [Arguments("/r/i[a/b/text()]", true)]
    [Arguments("/r/i[a/b/comment()]", true)]
    [Arguments("/r/i[a/b/c/d/e/f/g/h]", true)]
    [Arguments("/r/i[a/b/c/d/e/f/g/h/i]", false)]
    [Arguments("/r/i[descendant::c]", true)]
    [Arguments("/r/i[following-sibling::i]", true)]
    [Arguments("/r/i[parent::r]", true)]
    [Arguments("/r/i[a/../c]", true)]
    [Arguments("/r/i[a//c]", true)]
    [Arguments("/r/i[a/b[1]]", false)]
    [Arguments("/r/i[a/b[c]]", false)]
    [Arguments("/r/i[/r]", false)]
    [Arguments("/r/i[//c]", false)]
    [Arguments("/r/i[./k]", false)]
    [Arguments("/r/i[(k | n)]", false)]
    [Arguments("/r/i[k][n]", false)]
    [Arguments("/r/i[k and n]", false)]
    [Arguments("/r/i[not(k)]", false)]
    [Arguments("/r/i[comment() = 'a']", false)]
    [Arguments("/r/i[@k = ('a', 'b')]", false)]
    public async Task Lowering_PredicateAgainstALiteral_IsCompiledOnlyForTheRecognizedShapes(
        string expression,
        bool compiled
    )
    {
        var root = (PathNode)ApiFixture.Compile(expression).Compiled.Root;
        var last = (AxisPathStep)root.Steps[^1];

        await Assert.That(last.Compiled is not null).IsEqualTo(compiled);
    }
}
