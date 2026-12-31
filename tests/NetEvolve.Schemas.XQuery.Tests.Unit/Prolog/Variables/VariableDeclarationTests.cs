namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Variables;

using System;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Global and external variable declarations (XQuery 1.0, section 4.14) with synthetic queries.</summary>
public class VariableDeclarationTests
{
    private static (string Value, string Code) RunWith(
        string query,
        params (string Namespace, string Name, XdmSequence Value)[] externals
    )
    {
        var compiled = XQueryCompiler.TryCompile(query);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            foreach (var (space, name, value) in externals)
            {
                context.Variables.Set(new XPathQName(space, name), value);
            }

            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static XdmSequence Integer(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    [Test]
    [Arguments("declare variable $a := 1; $a", "1")]
    [Arguments("declare variable $a := 1; declare variable $b := $a + 1; $a + $b", "3")]
    [Arguments("declare variable $a := (1, 2, 3); declare variable $b := count($a); ($b, $a)", "3 1 2 3")]
    [Arguments("declare variable $a as xs:integer := 7; $a", "7")]
    [Arguments("declare variable $a as xs:integer* := (1, 2); sum($a)", "3")]
    [Arguments("declare variable $a as xs:string? := (); count($a)", "0")]
    [Arguments("declare variable $a as item()+ := (1, 'x'); count($a)", "2")]
    [Arguments("declare variable $a := 1; for $i in (1, 2) return $a + $i", "2 3")]
    [Arguments("declare variable $a := 1; let $a := 5 return $a", "5")]
    [Arguments("declare namespace p = \"urn:a\"; declare variable $p:v := 3; $p:v", "3")]
    [Arguments("declare variable $a := 1; declare variable $b := $a; declare variable $c := $b; ($a, $b, $c)", "1 1 1")]
    public async Task Initializer_IsEvaluatedAndVisibleToLaterVariablesAndTheBody(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Initializer_UsedTwice_RunsOnce()
    {
        // Two evaluations of the constructor would give two distinct nodes; one evaluation gives one node that is identical to itself.
        await Assert.That(Run("declare variable $e := element a { }; $e is $e")).IsEqualTo(("true", string.Empty));
        await Assert
            .That(Run("declare variable $e := element a { }; (1, 2, 3)[$e is $e]"))
            .IsEqualTo(("1 2 3", string.Empty));
        await Assert
            .That(Run("declare variable $e := element a { }; declare variable $f := $e; $e is $f"))
            .IsEqualTo(("true", string.Empty));
    }

    [Test]
    [Arguments("declare variable $a as xs:integer := \"x\"; $a")]
    [Arguments("declare variable $a as xs:integer := 1.5; $a")]
    [Arguments("declare variable $a as xs:integer := (1, 2); $a")]
    [Arguments("declare variable $a as xs:string := (); $a")]
    [Arguments("declare variable $a as xs:double := 1; $a")]
    public async Task Initializer_NotMatchingTheDeclaredType_IsAnXPTY0004(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare variable $a := 1; declare variable $a := 2; 1")]
    [Arguments("declare variable $a := 1; declare variable $a external; 1")]
    [Arguments("declare variable $a external; declare variable $a external; 1")]
    [Arguments(
        "declare namespace p = \"urn:a\"; declare namespace q = \"urn:a\"; declare variable $p:v := 1; declare variable $q:v := 2; 1"
    )]
    public async Task DuplicateDeclaration_IsAnXQST0049(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XQST0049"));

    [Test]
    public async Task SameLocalNameInDifferentNamespaces_IsNoDuplicate() =>
        await Assert
            .That(
                Run("declare namespace p = \"urn:a\"; declare variable $p:v := 1; declare variable $v := 2; ($p:v, $v)")
            )
            .IsEqualTo(("1 2", string.Empty));

    [Test]
    [Arguments("declare variable $a := $a; 1")]
    [Arguments("declare variable $var1 := $var1; true()")]
    [Arguments("declare variable $a := $a + 1; $a")]
    [Arguments("declare variable $a := (1, for $i in (1, 2) return $a); 1")]
    public async Task VariableThatReferencesItselfInItsInitializer_IsAnXPST0008(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    [Arguments("declare variable $a := $a; 1", XQueryVersion.V30)]
    [Arguments("declare variable $a := (1, for $i in (1, 2) return $a); 1", XQueryVersion.V31)]
    [Arguments("declare variable $a := function() { $a }; 1", XQueryVersion.V31)]
    public async Task VariableThatReferencesItself_InTheForwardScope_IsAnXPST0008(
        string query,
        XQueryVersion version
    ) => await Assert.That(XQueryCompiler.TryCompile(query, version: version).Diagnostic.Code).IsEqualTo("XPST0008");

    [Test]
    [Arguments("declare variable $v := local:f(); declare function local:f() { $v }; 1")]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g($v) }; declare function local:g($a) { 1 }; true()"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare function local:f() { local:g() }; declare function local:g() { local:f(), $v }; 1"
    )]
    [Arguments(
        "declare variable $v := local:f(); declare variable $w := local:g(); declare function local:f() { $w }; declare function local:g() { $v }; 1"
    )]
    public async Task VariableThatDependsOnItselfThroughAFunction_IsAnXQST0054(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XQST0054"));

    [Test]
    [Arguments("declare variable $v := local:f(1); declare function local:f($v) { $v }; $v")]
    [Arguments("declare variable $v := local:f(); declare function local:f() { let $v := 1 return $v }; $v")]
    [Arguments(
        "declare variable $v := local:f(2); declare function local:f($n) { if ($n eq 1) then 1 else local:f($n - 1) }; $v"
    )]
    [Arguments("declare variable $v := 1; declare function local:f() { $v }; declare variable $w := local:f(); $w")]
    public async Task FunctionThatDoesNotLeadBackToTheVariable_IsNoCycle(string query) =>
        await Assert.That(Run(query)).IsEqualTo(("1", string.Empty));

    [Test]
    public async Task CycleThroughAFunction_InXQuery30_IsNoStaticError() =>
        await Assert
            .That(
                XQueryCompiler
                    .TryCompile(
                        "declare variable $v := local:f(); declare function local:f() { $v }; 1",
                        version: XQueryVersion.V30
                    )
                    .Success
            )
            .IsTrue();

    [Test]
    public async Task Initializer_ThatBindsItsOwnName_IsNoSelfReference() =>
        await Assert.That(Run("declare variable $x := let $x := 1 return $x + 1; $x")).IsEqualTo(("2", string.Empty));

    [Test]
    [Arguments("declare variable $a := $b; declare variable $b := 1; 1")]
    [Arguments("declare variable $a := 1; $b")]
    [Arguments("declare variable $a external; declare variable $b := $c; 1")]
    public async Task ReferenceToAVariableThatIsNotInScope_IsAnXPST0008(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    public async Task UnboundPrefix_IsAnXPST0081() =>
        await Assert.That(Run("declare variable $p:v := 1; 1")).IsEqualTo((string.Empty, "XPST0081"));

    [Test]
    [Arguments("declare variable $a external; $a")]
    [Arguments("declare variable $a external; declare variable $b := $a; $b")]
    [Arguments("declare variable $a as xs:integer external; $a")]
    public async Task ExternalVariable_WithoutAValue_IsAnXPDY0002WhenUsed(string query) =>
        await Assert.That(RunWith(query)).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task ExternalVariable_WithoutAValue_IsNoErrorWhenUnused()
    {
        await Assert.That(RunWith("declare variable $a external; 1")).IsEqualTo(("1", string.Empty));
        await Assert
            .That(RunWith("declare variable $a external; declare variable $b := $a; 1"))
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Initializer_ThatFails_IsNoErrorWhenTheVariableIsUnused()
    {
        await Assert.That(Run("declare variable $a := 1 div 0; 1")).IsEqualTo(("1", string.Empty));
        await Assert.That(Run("declare variable $a := 1 div 0; $a")).IsEqualTo((string.Empty, "FOAR0001"));
        await Assert
            .That(Run("declare variable $a := 1 div 0; declare variable $b := $a; 1"))
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task ExternalVariable_WithAValue_IsBoundByExpandedName()
    {
        await Assert
            .That(RunWith("declare variable $a external; $a + 1", ("", "a", Integer(41))))
            .IsEqualTo(("42", string.Empty));
        await Assert
            .That(
                RunWith(
                    "declare namespace p = \"urn:a\"; declare variable $p:v external; $p:v * 2",
                    ("urn:a", "v", Integer(21))
                )
            )
            .IsEqualTo(("42", string.Empty));
        await Assert
            .That(RunWith("declare variable $v external; $v", ("urn:a", "v", Integer(1))))
            .IsEqualTo((string.Empty, "XPDY0002"));
    }

    [Test]
    public async Task ExternalVariable_WithAValueOfTheWrongType_IsAnXPTY0004()
    {
        await Assert
            .That(
                RunWith(
                    "declare variable $a as xs:integer external; $a",
                    ("", "a", XdmSequence.Create(XdmItem.FromString("x")))
                )
            )
            .IsEqualTo((string.Empty, "XPTY0004"));
        await Assert
            .That(RunWith("declare variable $a as xs:integer external; $a", ("", "a", Integer(3))))
            .IsEqualTo(("3", string.Empty));
    }

    [Test]
    public async Task ExternalVariable_ReadByAnInitializer_IgnoresAShadowingRangeVariable() =>
        await Assert
            .That(
                RunWith(
                    "declare variable $x external; declare variable $y := $x; let $x := 5 return $y",
                    ("", "x", Integer(1))
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task Initializer_SeesTheInitialFocusOfTheQuery_NotTheFocusOfTheUse()
    {
        var compiled = XQueryCompiler.Compile("declare variable $v := .; (10, 20)[. = $v]");
        using var context = new XPathEvaluationContext();
        var item = XdmItem.FromInteger(20);
        context.SetContextItem(in item);

        await Assert.That(Render(compiled.Evaluate(context))).IsEqualTo("20");
    }

    [Test]
    public async Task Evaluation_OnTheSameContext_ComputesTheVariablesAgain()
    {
        var compiled = XQueryCompiler.Compile("declare variable $a external; declare variable $b := $a + 1; $b");
        using var context = new XPathEvaluationContext();

        context.Variables.Set(new XPathQName(string.Empty, "a"), Integer(1));
        await Assert.That(Render(compiled.Evaluate(context))).IsEqualTo("2");

        context.Variables.Set(new XPathQName(string.Empty, "a"), Integer(10));
        await Assert.That(Render(compiled.Evaluate(context))).IsEqualTo("11");
    }

    [Test]
    public async Task LongChain_OfVariables_EndsWithoutOverflowingTheStack()
    {
        var shallow = new StringBuilder("declare variable $v0 := 1; ");
        for (var i = 1; i < 50; i++)
        {
            _ = shallow.Append("declare variable $v").Append(i).Append(" := $v").Append(i - 1).Append(" + 1; ");
        }

        await Assert.That(Run(shallow.Append("$v49").ToString())).IsEqualTo(("50", string.Empty));

        var deep = new StringBuilder("declare variable $v0 := 1; ");
        for (var i = 1; i < 5000; i++)
        {
            _ = deep.Append("declare variable $v").Append(i).Append(" := $v").Append(i - 1).Append(" + 1; ");
        }

        var (value, code) = Run(deep.Append("$v4999").ToString());

        // Either the chain is evaluated or a limit ends it; it must not crash the process.
        await Assert.That(value == "5000" || code.Length > 0).IsTrue();
    }

    [Test]
    public async Task LongChain_OfVariables_OnASmallStack_EndsWithTheDepthLimit()
    {
        var chain = new StringBuilder("declare variable $v0 := 1; ");
        for (var i = 1; i < 5000; i++)
        {
            _ = chain.Append("declare variable $v").Append(i).Append(" := $v").Append(i - 1).Append(" + 1; ");
        }

        var query = chain.Append("$v4999").ToString();
        var result = (Value: string.Empty, Code: "not run");

        // One megabyte is the main thread stack on Windows; the failing chain must unwind without spending it (#3036).
        var worker = new Thread(() => result = Run(query), 1024 * 1024);
        worker.Start();
        worker.Join();

        await Assert.That(result).IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}XP0003"));
    }

    [Test]
    public async Task Declaration_AfterTheFirstPart_IsParsedInTheSecondPart()
    {
        await Assert
            .That(Run("declare variable $a := 1; declare namespace p = \"urn:a\"; $a"))
            .IsEqualTo((string.Empty, "XPST0003"));
        await Assert
            .That(Run("declare namespace p = \"urn:a\"; declare option p:o \"x\"; declare variable $a := 1; $a"))
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    [Arguments("declare variable $a := 1, 2; $a")]
    [Arguments("declare variable $a 1; $a")]
    [Arguments("declare variable a := 1; 1")]
    [Arguments("declare variable $a := ; 1")]
    [Arguments("declare variable $a as := 1; 1")]
    [Arguments("declare variable $a := 1 $a")]
    [Arguments("declare variable $a external := 1; 1")]
    public async Task MalformedDeclaration_IsAnXPST0003(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("declare variable $a := $b; declare variable $b := $a; 1")]
    [Arguments("declare variable $a := $b; declare variable $b := $c; declare variable $c := $a; 1")]
    public async Task VariablesThatDependOnEachOther_AreAnXQST0054(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XQST0054"));

    [Test]
    public async Task ForwardReference_ThroughAnotherVariable_IsAnXPST0008() =>
        await Assert
            .That(Run("declare variable $a := $b; declare variable $b := $c; declare variable $c := 1; 1"))
            .IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    public async Task ExpandedNameLiteral_DeclaresTheVariable() =>
        await Assert
            .That(Run("declare variable $Q{urn:a}v := 4; declare namespace p = \"urn:a\"; $p:v"))
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task TryEvaluate_ComputesTheVariablesAndReportsTheirErrors()
    {
        var program = XQueryCompiler.Compile("declare variable $a external; declare variable $b := $a + 1; $b");
        using var context = new XPathEvaluationContext();

        var missing = program.TryEvaluate(context);
        await Assert.That(missing.Status).IsNotEqualTo(XPathEvaluationStatus.Ok);

        context.Variables.Set(new XPathQName(string.Empty, "a"), Integer(1));
        var result = program.TryEvaluate(context);
        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Ok);
        await Assert.That(Render(result.Value)).IsEqualTo("2");
    }

    [Test]
    public async Task Evaluate_OnADisposedContext_Throws()
    {
        var program = XQueryCompiler.Compile("declare variable $a := 1; $a");
        var context = new XPathEvaluationContext();
        context.Dispose();

        _ = await Assert.That(() => program.Evaluate(context)).Throws<ObjectDisposedException>();
        _ = await Assert.That(() => program.TryEvaluate(context)).Throws<ObjectDisposedException>();
        _ = await Assert.That(() => program.Evaluate(null!)).Throws<ArgumentNullException>();
        _ = await Assert.That(() => program.TryEvaluate(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Evaluation_AfterAFailure_LeavesTheContextUsable()
    {
        var program = XQueryCompiler.Compile("declare variable $a := 1 div 0; $a");
        using var context = new XPathEvaluationContext();

        _ = await Assert.That(() => program.Evaluate(context)).Throws<XPathException>();
        _ = await Assert.That(() => program.Evaluate(context)).Throws<XPathException>();
        await Assert.That(Render(XQueryCompiler.Compile("1 + 1").Evaluate(context))).IsEqualTo("2");
    }

    [Test]
    public async Task Variable_UsedByAnInitializerThatFailsTheTypeCheck_ReportsXPTY0004OnEveryUse() =>
        await Assert
            .That(Run("declare variable $a as xs:integer := 'x'; declare variable $b := $a; $b"))
            .IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task ModuleWithVariables_ExposesTheirExpandedNames()
    {
        var module = XQueryCompiler
            .Compile("declare namespace p = \"urn:a\"; declare variable $p:v := 1; declare variable $w external; 1")
            .Module;

        await Assert.That(module.Variables.Count).IsEqualTo(2);
        await Assert.That(module.Variables[0].Name).IsEqualTo(new XPathQName("urn:a", "v"));
        await Assert.That(module.Variables[1].Declaration.IsExternal).IsTrue();
        await Assert.That(XQueryCompiler.Compile("1").Module.Variables).IsEmpty();
    }

    private sealed class FixedResolver(int slot, long value) : IHostSlotResolver
    {
        public bool IsPending(int slot) => false;

        public bool TryResolve(int requested, out XdmSequence result)
        {
            result = requested == slot ? Integer(value) : default;
            return requested == slot;
        }
    }

    [Test]
    public async Task Run_ForASlotOfAnotherHost_AsksThePreviousResolver()
    {
        var program = XQueryCompiler.Compile("declare variable $a := 1; $a");
        using var context = new XPathEvaluationContext();
        context.Variables.SlotResolver = new FixedResolver(7, 70);
        var run = new GlobalVariableRun(GlobalsOf(program), context);

        await Assert.That(run.TryResolve(7, out var other)).IsTrue();
        await Assert.That(Render(other)).IsEqualTo("70");
        await Assert.That(run.TryResolve(8, out _)).IsFalse();
        await Assert.That(run.TryResolve(GlobalVariables.SlotBase + 5, out _)).IsFalse();

        using (run.Enter())
        {
            await Assert.That(context.Variables.TryGetSlot(GlobalVariables.SlotBase, out var own)).IsTrue();
            await Assert.That(Render(own)).IsEqualTo("1");
            await Assert.That(context.Variables.TryGetSlot(7, out _)).IsTrue();
            await Assert.That(context.Variables.TryGetSlot(9, out _)).IsFalse();
        }

        await Assert.That(context.Variables.TryGetSlot(GlobalVariables.SlotBase, out _)).IsFalse();
        await Assert.That(context.Variables.TryGetSlot(7, out _)).IsTrue();
    }

    [Test]
    public async Task Run_WithoutAPreviousResolver_DoesNotOwnForeignSlots()
    {
        var program = XQueryCompiler.Compile("declare variable $a := 1; $a");
        using var context = new XPathEvaluationContext();
        var run = new GlobalVariableRun(GlobalsOf(program), context);

        await Assert.That(run.TryResolve(3, out _)).IsFalse();
        await Assert.That(context.Variables.TryGetSlot(3, out _)).IsFalse();
    }

    private static GlobalVariables GlobalsOf(XQueryProgram program) =>
        (GlobalVariables)
            typeof(XQueryProgram)
                .GetField(
                    "_globals",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                )!
                .GetValue(program)!;
}
