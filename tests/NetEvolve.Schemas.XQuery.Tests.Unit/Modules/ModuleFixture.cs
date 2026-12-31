namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using XQueryVersion = NetEvolve.Schemas.XQuery.Api.XQueryVersion;

internal static class ModuleFixture
{
    public const string Lib = "urn:synthetic:lib";
    public const string Other = "urn:synthetic:other";

    /// <summary>Compiles and runs a main module with a resolver; the value, or the error code of the compile or the run.</summary>
    public static (string Value, string Code) Run(
        string query,
        IXQueryModuleResolver? resolver,
        XQueryModuleOptions? options = null,
        XQueryVersion version = XQueryVersion.V10
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, null, resolver, options, version);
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

    public static string Library(string prefix, string ns, string prolog) =>
        $"module namespace {prefix} = \"{ns}\"; {prolog}";
}
