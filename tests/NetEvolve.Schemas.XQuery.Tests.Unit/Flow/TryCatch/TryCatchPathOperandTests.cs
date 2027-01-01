namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// The right operand of a path operator over a JNode under XQuery 4.0: a try/catch expression is navigational when the expressions of its
/// try and catch clauses are, so its steps navigate from the context JNode instead of selecting among the children by key.
/// </summary>
public class TryCatchPathOperandTests
{
    private static (string Value, string Code) Run(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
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

    [Test]
    [Arguments("""{"a": {"b": 1}}/(try { a } catch * { b }) =!> jkey()""", "a")]
    [Arguments("""{"a": {"b": 1}}/(try { a } catch * { b } finally { () }) =!> jkey()""", "a")]
    public async Task TryCatch_WithNavigationalClauses_AsPathOperandOfAJNode_SelectsTheChild(
        string query,
        string expected
    )
    {
        var (value, code) = Run(query);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(expected);
    }

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] =
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!;
        }

        return string.Join(" ", parts);
    }
}
