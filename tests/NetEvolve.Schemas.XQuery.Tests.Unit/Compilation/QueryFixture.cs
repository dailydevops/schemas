namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using System.Globalization;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>Compiles and runs a query through the XQuery entry and renders the items as text, like a QT3 string-value check.</summary>
internal static class QueryFixture
{
    /// <summary>Runs a main module; the error code when compiling or evaluating raises one, otherwise the empty string.</summary>
    public static (string Value, string Code) Run(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query);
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

    /// <summary>Runs a main module at a language level; the error code when compiling or evaluating raises one, otherwise the empty string.</summary>
    public static (string Value, string Code) RunAt(string query, XQueryVersion level)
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

    /// <summary>Runs an expression through the XPath 2.0 engine for comparison.</summary>
    public static (string Value, string Code) RunXPath(string expression)
    {
        var compiled = XPathExpression.TryCompile(expression, XPathStaticContext.Default);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Expression!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    public static string Render(XdmSequence value)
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
