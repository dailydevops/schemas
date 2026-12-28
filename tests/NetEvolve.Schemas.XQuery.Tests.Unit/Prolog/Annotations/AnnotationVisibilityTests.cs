namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations.AnnotationFixture;

/// <summary>%private declarations of an imported library module are not visible to the importer (XQuery 3.0, sections 4.15 and 4.16).</summary>
public class AnnotationVisibilityTests
{
    private const string Prolog =
        "declare %public variable $l:pub := 'pv'; declare %private variable $l:priv := 'sv'; declare variable $l:plain := 'nv'; "
        + "declare %public function l:pub() { 'pf' }; declare %private function l:priv() { 'sf' }; declare function l:plain() { 'nf' }; "
        + "declare function l:inside() { l:priv() || $l:priv };";

    [Test]
    [Arguments("l:pub() || l:plain() || $l:pub || $l:plain", "pfnfpvnv")]
    [Arguments("l:inside()", "sfsv")]
    public async Task Import_OfPublicDeclarations_MakesThemVisible(string body, string value) =>
        await Assert.That(Run30(Import + body, Resolver(Prolog))).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("l:priv()", "XPST0017")]
    [Arguments("l:priv#0", "XPST0017")]
    [Arguments("$l:priv", "XPST0008")]
    [Arguments("declare function local:f() { $l:priv }; 1", "XPST0008")]
    [Arguments("declare variable $v := l:priv(); 1", "XPST0017")]
    public async Task Import_OfAPrivateDeclaration_IsNotFound(string body, string code) =>
        await Assert.That(Run30(Import + body, Resolver(Prolog)).Code).IsEqualTo(code);

    [Test]
    public async Task FunctionLookup_OfAnImportedPrivateFunction_IsTheEmptySequence() =>
        await Assert
            .That(Run30(Import + "empty(function-lookup(xs:QName('l:priv'), 0))", Resolver(Prolog)))
            .IsEqualTo(("true", string.Empty));

    [Test]
    public async Task Import_OfAModuleWhoseFunctionsAreAllPrivate_ReportsNoFunction() =>
        await Assert
            .That(Run30(Import + "l:priv()", Resolver("declare %private function l:priv() { 1 };")).Code)
            .IsEqualTo("XPST0017");

    [Test]
    public async Task ImporterDeclaration_WithTheNameOfAnImportedPrivateVariable_KeepsItsOwnValue() =>
        await Assert
            .That(
                Run30(
                    Import + "declare variable $l:priv := 'mine'; ($l:priv, l:inside())",
                    Resolver("declare %private variable $l:priv := 'sv'; declare function l:inside() { $l:priv };")
                )
            )
            .IsEqualTo(("mine sv", string.Empty));

    [Test]
    public async Task TwoImportedModules_MayDeclareTheSamePrivateName()
    {
        var resolver = Resolver("declare %private function l:f() { 'a' }; declare function l:a() { l:f() };");
        _ = resolver.Add(
            "urn:synthetic:b",
            "b.xq",
            "module namespace b = \"urn:synthetic:b\"; declare %private function b:f() { 'b' }; declare function b:b() { b:f() };"
        );

        await Assert
            .That(
                Run30(Import + "import module namespace b = \"urn:synthetic:b\" at \"b.xq\"; (l:a(), b:b())", resolver)
            )
            .IsEqualTo(("a b", string.Empty));
    }

    [Test]
    public async Task Library_WithTwoVisibilityAnnotations_IsXQST0106() =>
        await Assert
            .That(Run30(Import + "1", Resolver("declare %public %private function l:f() { 1 };")).Code)
            .IsEqualTo("XQST0106");

    [Test]
    public async Task Library_WithTwoVisibilityAnnotationsOnAVariable_IsXQST0116() =>
        await Assert
            .That(Run30(Import + "1", Resolver("declare %public %public variable $l:v := 1;")).Code)
            .IsEqualTo("XQST0116");
}
