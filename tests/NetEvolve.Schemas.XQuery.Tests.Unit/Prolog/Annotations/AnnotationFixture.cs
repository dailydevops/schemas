namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Runs a query under XQuery 3.0, the level that has annotations.</summary>
internal static class AnnotationFixture
{
    public const string Lib = "urn:synthetic:annotated";
    public const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";

    public static (string Value, string Code) Run30(
        string query,
        NetEvolve.Schemas.XQuery.Modules.IXQueryModuleResolver? resolver = null
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V30);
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

    public static InMemoryModuleResolver Resolver(string prolog) =>
        new InMemoryModuleResolver().Add(Lib, "lib.xq", $"module namespace l = \"{Lib}\"; {prolog}");
}
