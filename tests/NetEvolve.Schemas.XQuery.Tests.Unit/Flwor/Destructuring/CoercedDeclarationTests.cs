namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Destructuring;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The declared types of <see langword="for"/> and <see langword="let"/> variables coerce the bound value under XQuery 4.0 and only check it below.</summary>
public class CoercedDeclarationTests
{
    [Test]
    [Arguments("let $d as xs:double := 1 return $d instance of xs:double", "true")]
    [Arguments("let $i as xs:integer := xs:untypedAtomic('3') return $i + 1", "4")]
    [Arguments("let $b as xs:byte := xs:untypedAtomic('5') return $b instance of xs:byte", "true")]
    [Arguments("let $s as xs:string := xs:untypedAtomic('a') return $s instance of xs:string", "true")]
    [Arguments("let $i as xs:integer* := [1, 2, 3] return sum($i)", "6")]
    [Arguments("let $f as xs:double+ := (1, 2) return count($f)", "2")]
    [Arguments("let $v as xs:integer := 3 return $v", "3")]
    [Arguments("let $v as item()* := () return count($v)", "0")]
    [Arguments("let $($a as xs:double, $b) := (1, 2) return $a instance of xs:double", "true")]
    [Arguments("let ${$a as xs:double} := map { 'a': 1 } return $a instance of xs:double", "true")]
    [Arguments("let $[$a as xs:double] := [1] return $a instance of xs:double", "true")]
    [Arguments("for $d as xs:double in (1, 2) return $d instance of xs:double", "true true")]
    [Arguments("for $i as xs:integer in (xs:untypedAtomic('1'), xs:untypedAtomic('2')) return $i + 1", "2 3")]
    [Arguments("for $i as xs:integer at $p in (xs:untypedAtomic('7')) return $i + $p", "8")]
    public async Task DeclaredType_UnderVersion40_CoercesTheValue(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let $d as xs:double := 1 return $d")]
    [Arguments("let $i as xs:integer := xs:untypedAtomic('3') return $i")]
    [Arguments("for $d as xs:double in (1, 2) return $d")]
    public async Task DeclaredType_BelowVersion40_OnlyChecksTheValue(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPTY0004");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPTY0004");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("let $s as xs:string := 1 return $s", "XPTY0004")]
    [Arguments("let $b as xs:byte := 500 return $b", "XPTY0004")]
    [Arguments("let $b as xs:byte := xs:untypedAtomic('300') return $b", "FORG0001")]
    [Arguments("let $i as xs:integer := xs:untypedAtomic('x') return $i", "FORG0001")]
    [Arguments("let $i as xs:integer := (1, 2) return $i", "XPTY0004")]
    [Arguments("let $i as xs:integer+ := () return $i", "XPTY0004")]
    [Arguments("for $s as xs:string in (1) return $s", "XPTY0004")]
    [Arguments("for $i as xs:integer in (xs:untypedAtomic('x')) return $i", "FORG0001")]
    [Arguments("let $($a as xs:string, $b) := (1, 2) return $a", "XPTY0004")]
    public async Task DeclaredType_UnderVersion40_AValueThatCannotBeCoercedRaisesTheError(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    [Arguments("let $i as xs:integer* := [1, 2, 3, 4, 5, 6] return count($i)")]
    [Arguments("let $i as xs:integer* := (1 to 6) ! xs:untypedAtomic(.) return count($i)")]
    public async Task Coercion_ObservesTheSequenceSizeLimit(string query)
    {
        var limits = XPathLimits.Default.WithMaxSequenceSize(5);

        await Assert.That(RunWith(query, limits).Code).IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString());
    }

    private static (string Value, string Code) RunWith(string query, XPathLimits limits)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext { Limits = limits };
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }
}
