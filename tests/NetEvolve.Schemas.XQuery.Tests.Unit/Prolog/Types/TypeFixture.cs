namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Types;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

/// <summary>Compiles and runs a query at the XQuery 4.0 level, optionally with library modules that a resolver serves by location hint.</summary>
internal static class TypeFixture
{
    public const string LibA = "urn:synthetic:a";
    public const string LibB = "urn:synthetic:b";
    public const string LibC = "urn:synthetic:c";

    /// <summary>Compiles and runs a main module at level 4.0; the value, or the error code of the compile or the run.</summary>
    /// <param name="query">The main module.</param>
    /// <param name="libraries">The library modules by target namespace; the location hint of a module is its prefix-free name, <c>a.xq</c>, <c>b.xq</c>, <c>c.xq</c>.</param>
    public static (string Value, string Code) Run40(string query, params (string Namespace, string Text)[] libraries) =>
        RunAt(query, XQueryVersion.V40, libraries);

    /// <summary>Compiles and runs a main module at a level.</summary>
    public static (string Value, string Code) RunAt(
        string query,
        XQueryVersion level,
        params (string Namespace, string Text)[] libraries
    )
    {
        var resolver = new InMemoryModuleResolver();
        foreach (var (ns, text) in libraries)
        {
            _ = resolver.Add(ns, HintOf(ns), text);
        }

        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: level);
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

    /// <summary>Compiles a main module at level 4.0 and runs it with a configured evaluation context; the value, or the error code of the compile or the run.</summary>
    public static (string Value, string Code) Run40With(
        string query,
        Action<XPathEvaluationContext> configure,
        params (string Namespace, string Text)[] libraries
    )
    {
        var resolver = new InMemoryModuleResolver();
        foreach (var (ns, text) in libraries)
        {
            _ = resolver.Add(ns, HintOf(ns), text);
        }

        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V40);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            configure(context);
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    /// <summary>Renders the items as text; a double has no special rendering in the shared fixture, so it is written in its invariant form.</summary>
    public static string Render(NetEvolve.Schemas.XPath.Xdm.Values.XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] = item.TryGetDouble(out var number)
                ? number.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                : QueryFixture.Render(NetEvolve.Schemas.XPath.Xdm.Values.XdmSequence.Create(item));
        }

        return string.Join(" ", parts);
    }

    /// <summary>The location hint of a library namespace.</summary>
    public static string HintOf(string ns) => ns.Split(':')[^1] + ".xq";

    /// <summary>Makes the import declaration of a library with a prefix.</summary>
    public static string Import(string prefix, string ns) =>
        $"import module namespace {prefix} = \"{ns}\" at \"{HintOf(ns)}\";";

    /// <summary>Makes the text of a library module.</summary>
    public static string Library(string prefix, string ns, string prolog) =>
        $"xquery version \"4.0\"; module namespace {prefix} = \"{ns}\"; {prolog}";
}
