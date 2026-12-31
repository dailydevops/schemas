namespace NetEvolve.Schemas.XQuery.Tests.Unit.Files;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>An XQuery host does not carry a file access policy over by itself: the functions of the EXPath File Module stay denied.</summary>
public sealed class FileModuleDeniedTests
{
    [Test]
    [Arguments("file:exists('a.txt')")]
    [Arguments("file:read-text('a.txt')")]
    [Arguments("file:write-text('a.txt', 'x')")]
    [Arguments("file:dir-separator()")]
    [Arguments("file:list('.')")]
    public async Task EveryFunction_WithoutAPolicy_IsDenied(string call)
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare namespace file = 'http://expath.org/ns/file'; " + call,
            version: XQueryVersion.V40
        );
        await Assert.That(compiled.Success).IsTrue();

        using var context = new XPathEvaluationContext();
        var failure = await Assert.That(() => compiled.Program!.Evaluate(context)).Throws<XPathException>();

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("{http://expath.org/ns/file}access-denied");
    }

    [Test]
    public async Task ACallerContextWithAPolicy_GetsTheFunctions()
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare namespace file = 'http://expath.org/ns/file'; file:exists('.')",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext
        {
            FileAccess = new XPathFileAccess([System.IO.Path.GetTempPath()]),
        };

        var result = compiled.Program!.Evaluate(context);

        _ = result[0].TryGetBoolean(out var exists);
        await Assert.That(exists).IsTrue();
    }
}
