namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.XQuery;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The parts of the <c>xquery</c> binding that depend on the compile-time scope.</summary>
public class XQueryQueryBindingScopeTests
{
    private const string BaseUri = "file:///schema.sch";
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static QueryStaticScope Scope(string? declaredType = null, string? defaultCollation = null) =>
        new([], [], BaseUri, SchematronEdition.Iso2016, declaredType: declaredType, defaultCollation: defaultCollation);

    [Test]
    public async Task DefaultCollationOf_ReadsTheScope()
    {
        var binding = new XQueryQueryBinding();

        await Assert.That(binding.DefaultCollationOf(Scope())).IsNull();
        await Assert.That(binding.DefaultCollationOf(Scope(defaultCollation: Codepoint))!.Uri).IsEqualTo(Codepoint);
    }

    [Test]
    [Arguments("xs:string")]
    [Arguments("xs:integer*")]
    public async Task Compile_WithADeclaredType_Succeeds(string declaredType)
    {
        var ok = new XQueryQueryBinding().TryCompile("1", QueryExpressionKind.Value, Scope(declaredType), out _, out _);

        await Assert.That(ok).IsTrue();
    }

    [Test]
    public async Task Compile_WithAnUnknownDeclaredType_IsExpressionInvalid()
    {
        var ok = new XQueryQueryBinding().TryCompile(
            "1",
            QueryExpressionKind.Value,
            Scope("nope:type"),
            out _,
            out var problem
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Compile_StaticErrorOnALaterLine_NamesThatLine()
    {
        var ok = new XQueryQueryBinding().TryCompile(
            "1 +\n2 +\n  $nope",
            QueryExpressionKind.Value,
            Scope(),
            out _,
            out var problem
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Location.Line).IsEqualTo(3);
        await Assert.That(problem.Location.Column).IsEqualTo(4);
    }
}
