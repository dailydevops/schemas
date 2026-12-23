namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

public class StxQueryBindingTests
{
    private static readonly QueryStaticScope Scope = new([], [], "file:///schema.sch", SchematronEdition.Iso2025);

    [Test]
    public async Task Binding_IsNamedStxAndRejectsXsltInstructions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var binding = new StxQueryBinding();

        await Assert.That(binding.Name).IsEqualTo("stx");
        await Assert.That(binding.AllowsXsltInstructions).IsFalse();
    }

    [Test]
    public async Task TryCompile_BooleanTest_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = new StxQueryBinding().TryCompile("@x = '1'", QueryExpressionKind.Boolean, Scope, out var e, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(e).IsTypeOf<StxQueryExpression>();
    }

    [Test]
    public async Task TryCompile_AttributeWithADeclaredPrefix_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var scope = new QueryStaticScope(
            [new SchematronNamespace(new DocumentLocation("file:///schema.sch", 1, 1), "p", "urn:x")],
            [],
            "file:///schema.sch",
            SchematronEdition.Iso2025
        );

        var ok = new StxQueryBinding().TryCompile("@p:a = '1'", QueryExpressionKind.Boolean, scope, out _, out _);

        await Assert.That(ok).IsTrue();
    }

    [Test]
    public async Task TryCompile_AttributeWithAnUndeclaredPrefix_IsABuildError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = new StxQueryBinding().TryCompile(
            "@p:a = '1'",
            QueryExpressionKind.Boolean,
            Scope,
            out _,
            out var problem
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task TryCompile_UnsupportedTest_ReportsTheParserProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = new StxQueryBinding().TryCompile("(", QueryExpressionKind.Boolean, Scope, out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task TryCompile_ExpressionThatNeedsTheDocumentModel_IsNotStreamable(
        int kind,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = new StxQueryBinding().TryCompile("@x", (QueryExpressionKind)kind, Scope, out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Message).Contains("not streamable");
    }

    [Test]
    public async Task BeginRun_HasNoDocumentModelRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var binding = new StxQueryBinding();
        var resources = new QueryResources(DenyAllResourceResolver.Instance);

        await Assert.That(() => binding.BeginRun(resources, CancellationToken.None)).Throws<NotSupportedException>();
    }

    [Test]
    public async Task ContextCompiler_StreamablePattern_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = StxContextCompiler.TryCompile("a/b", Scope, out var compiled, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(compiled).IsTypeOf<StxCompiledPattern>();
    }

    [Test]
    public async Task ContextCompiler_CarriesTheNamespaceDeclarationsOfTheScope(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var scope = new QueryStaticScope(
            [new SchematronNamespace(new DocumentLocation("file:///schema.sch", 1, 1), "p", "urn:x")],
            [],
            "file:///schema.sch",
            SchematronEdition.Iso2025
        );

        _ = StxContextCompiler.TryCompile("p:a", scope, out var compiled, out _);

        var pattern = ((StxCompiledPattern)compiled).Pattern;
        var node = new StxNodeEvent(StxNodeKind.Element, "q", "a", "urn:x");
        await Assert.That(StxPatternMatcher.IsMatch(pattern, [node])).IsTrue();
    }

    [Test]
    public async Task ContextCompiler_UnsupportedPattern_ReportsTheParserProblem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = StxContextCompiler.TryCompile("a[", Scope, out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task ContextCompiler_NullScope_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(() => StxContextCompiler.TryCompile("a", null!, out _, out _))
            .Throws<ArgumentNullException>();
    }
}
