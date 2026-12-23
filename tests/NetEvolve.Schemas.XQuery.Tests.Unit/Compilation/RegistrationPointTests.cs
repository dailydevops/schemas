namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Registration;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.TestOnlyExtensions;

public class RegistrationPointTests
{
    [Test]
    public async Task PrologDeclarationParser_Registered_IsCalledAndItsDeclarationLandsInTheProlog()
    {
        var before = PrologCalls;

        var module = XQueryCompiler
            .Compile("xquery version \"1.0\"; declare xqtest-marker \"one\"; declare xqtest-marker 'two'; 1")
            .Module;

        await Assert.That(PrologCalls).IsGreaterThan(before);
        await Assert.That(module.Prolog.Count).IsEqualTo(2);
        await Assert.That(((TestMarkerDeclaration)module.Prolog[0]).Text).IsEqualTo("one");
        await Assert.That(((TestMarkerDeclaration)module.Prolog[1]).Text).IsEqualTo("two");
    }

    [Test]
    public async Task PrologDeclarationParser_WithoutVersionDeclaration_StillRuns()
    {
        var module = XQueryCompiler.Compile("declare xqtest-marker \"x\"; 2 + 2").Module;

        await Assert.That(module.VersionDeclaration).IsNull();
        await Assert.That(module.Prolog.Count).IsEqualTo(1);
        await Assert.That(Run("declare xqtest-marker \"x\"; 2 + 2")).IsEqualTo(("4", string.Empty));
    }

    [Test]
    public async Task PrologDeclaration_NotTakenByAnyParser_FallsBackToTheBodyAndFails()
    {
        await Assert.That(Run("declare nothing-registered \"x\"; 1").Code).IsEqualTo("XPST0003");
        await Assert.That(Run("declare namespace a = \"urn:a\"; 1").Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task PrologDeclaration_NameThatLooksLikeADeclarationKeyword_IsStillAPathStep()
    {
        // `declare` and `import` are element names in a body; with no declaration parser taking them, they stay name tests.
        await Assert.That(Run("declare").Code).IsEqualTo("XPDY0002");
        await Assert.That(Run("import/child").Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task PrologDeclaration_CommittedParserWithABrokenDeclaration_RaisesXPST0003()
    {
        await Assert.That(Run("declare xqtest-marker; 1").Code).IsEqualTo("XPST0003");
        await Assert.That(Run("declare xqtest-marker \"x\" 1").Code).IsEqualTo("XPST0003");
        await Assert.That(Run("declare xqtest-marker \"x\"").Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task PrimaryExpressionHandler_Registered_IsCalledAndLowered()
    {
        var before = PrimaryCalls;

        var result = Run("xqtest-primary()");

        await Assert.That(PrimaryCalls).IsGreaterThan(before);
        await Assert.That(result).IsEqualTo(("from the test primary", string.Empty));
    }

    [Test]
    public async Task PrimaryExpressionHandler_InsideXPathOperators_Composes()
    {
        await Assert.That(Run("fn:string-length(xqtest-primary())")).IsEqualTo(("21", string.Empty));
        await Assert.That(Run("(1, xqtest-primary(), 3)")).IsEqualTo(("1 from the test primary 3", string.Empty));
        await Assert
            .That(Run("for $x in (1, 2) return (xqtest-primary(), $x)"))
            .IsEqualTo(("from the test primary 1 from the test primary 2", string.Empty));
    }

    [Test]
    public async Task PrimaryExpressionHandler_DecliningNames_LeaveXPathUntouched()
    {
        await Assert.That(Run("fn:count((1, 2, 3))")).IsEqualTo(("3", string.Empty));
        await Assert.That(Run("xqtest-primary(1)").Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task ExprSingleHandler_Registered_IsCalledAndLowered()
    {
        var before = ExprSingleCalls;

        var result = Run("xqtest-keyword 1 + 2");

        await Assert.That(ExprSingleCalls).IsGreaterThan(before);
        await Assert.That(result).IsEqualTo(("3", string.Empty));
    }

    [Test]
    public async Task Body_OfAHostNode_IsKeptOnTheModuleAsTheParsedNode()
    {
        var module = XQueryCompiler.Compile("xqtest-primary()").Module;

        await Assert.That(module.Body).IsTypeOf<TestPrimaryExpression>();
    }

    [Test]
    public async Task StagedRegistry_Items_AppliesStagedRegistrationsInPriorityThenInsertionOrder()
    {
        var registry = new StagedRegistry<string>();
        registry.Stage(builder => builder.Add("low", 10));
        registry.Stage(builder =>
        {
            builder.Add("b");
            builder.Add("a", -5);
        });

        await Assert.That(registry.Items).IsEquivalentTo(["a", "b", "low"]).And.HasCount().EqualTo(3);
        await Assert.That(registry.Items[0]).IsEqualTo("a");
        await Assert.That(registry.Items[2]).IsEqualTo("low");
    }

    [Test]
    public async Task StagedRegistry_StagedAfterTheFirstRead_IsPickedUpByTheNextRead()
    {
        var registry = new StagedRegistry<int>();
        registry.Stage(builder => builder.Add(1));
        var first = registry.Items.Count;
        registry.Stage(builder => builder.Add(2));
        var version = registry.Version;

        await Assert.That(first).IsEqualTo(1);
        await Assert.That(registry.Items.Count).IsEqualTo(2);
        await Assert.That(registry.Version).IsGreaterThan(version);
    }

    [Test]
    public async Task StagedRegistry_NullArgument_Throws()
    {
        var registry = new StagedRegistry<int>();

        _ = Assert.Throws<ArgumentNullException>(() => registry.Stage(null!));
        await Task.CompletedTask;
    }

    [Test]
    public async Task StagedRegistry_EmptyRegistry_HasNoItems() =>
        await Assert.That(new StagedRegistry<int>().Items.Count).IsEqualTo(0);

    [Test]
    public async Task Extensions_EveryKind_HasItsOwnRegistry()
    {
        await Assert.That(XQueryExtensions.PrologDeclarationParsers).IsNotNull();
        await Assert.That(XQueryExtensions.PrimaryExpressionHandlers).IsNotNull();
        await Assert.That(XQueryExtensions.ExprSingleHandlers).IsNotNull();
        await Assert.That(XQueryExtensions.Lowerings).IsNotNull();
    }
}
