namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams.HostSeamFixture;

public class UserFunctionResolverTests
{
    private const string Ns = "urn:user";

    private static XPathStaticContext Context(IXPathFunctionResolver? resolver) =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V30)
            .WithNamespace("u", Ns)
            .WithFunctionResolver(resolver)
            .Build();

    private static XPathCompileResult CompileText(string text, IXPathFunctionResolver? resolver) =>
        Compile(Parse(text), Context(resolver));

    [Test]
    public async Task Compile_UnknownFunctionWithResolver_ConsultsTheResolverWithExpandedNameAndArity()
    {
        var resolver = new Resolver();
        resolver.Add(new UserFunction("twice", 1, 1, args => args[0]));

        var result = CompileText("u:twice(21)", resolver);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(resolver.Asked).Contains((new XPathQName(Ns, "twice"), 1));
    }

    [Test]
    public async Task Evaluate_ResolvedFunction_RunsTheBodyBoundAfterCompilation()
    {
        var resolver = new Resolver();
        var function = new UserFunction("late", 0, 0, null);
        resolver.Add(function);
        var result = CompileText("u:late()", resolver);

        function.Body = _ => XdmSequence.Create(XdmItem.FromString("bound late"));

        await Assert.That(result.Success).IsTrue();
        await Assert.That(Run(result)).IsEqualTo("bound late");
    }

    [Test]
    public async Task Compile_ArityOverloads_ResolveByArity()
    {
        var resolver = new Resolver();
        resolver.Add(new UserFunction("f", 0, 0, _ => XdmSequence.Create(XdmItem.FromString("zero"))));
        resolver.Add(new UserFunction("f", 2, 2, _ => XdmSequence.Create(XdmItem.FromString("two"))));

        await Assert.That(Run(CompileText("u:f()", resolver))).IsEqualTo("zero");
        await Assert.That(Run(CompileText("u:f(1, 2)", resolver))).IsEqualTo("two");
        var wrong = CompileText("u:f(1)", resolver);
        await Assert.That(wrong.Success).IsFalse();
        await Assert.That(wrong.Diagnostic.Code).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Compile_UnknownFunctionWithoutResolver_ReportsXpst0017()
    {
        var result = CompileText("u:twice(1)", null);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Compile_ResolverThatDeclines_ReportsXpst0017()
    {
        var result = CompileText("u:missing(1)", new Resolver());

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Compile_BuiltInFunction_IsNotAskedOfTheResolver()
    {
        var resolver = new Resolver();

        var result = CompileText("fn:count((1, 2))", resolver);

        await Assert.That(Run(result)).IsEqualTo("2");
        await Assert.That(resolver.Asked).IsEmpty();
    }

    [Test]
    public async Task Compile_HostFunctionOfTheLayers_WinsOverTheResolver()
    {
        var resolver = new Resolver();
        resolver.Add(new UserFunction("f", 0, 0, _ => XdmSequence.Create(XdmItem.FromString("resolver"))));
        var layered = new UserFunction("f", 0, 0, _ => XdmSequence.Create(XdmItem.FromString("layer")));
        var context = Context(resolver).ToBuilder().WithFunction(layered).Build();

        var result = Compile(Parse("u:f()"), context);

        await Assert.That(Run(result)).IsEqualTo("layer");
    }

    [Test]
    public async Task Compile_ResolvedFunctionUnderStaticTyping_IsAccepted()
    {
        var resolver = new Resolver();
        resolver.Add(new UserFunction("f", 1, 1, args => args[0]));
        var context = Context(resolver).ToBuilder().WithStaticTyping().Build();

        var result = Compile(Parse("u:f(1) + 1"), context);

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task ToBuilder_KeepsTheResolver()
    {
        var resolver = new Resolver();

        var context = Context(resolver).ToBuilder().WithNamespace("v", "urn:v").Build();

        await Assert.That(context.FunctionResolver).IsSameReferenceAs(resolver);
    }

    private sealed class Resolver : IXPathFunctionResolver
    {
        private readonly List<UserFunction> _functions = [];

        public List<(XPathQName Name, int Arity)> Asked { get; } = [];

        public void Add(UserFunction function) => _functions.Add(function);

        public bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function)
        {
            Asked.Add((name, arity));
            foreach (var candidate in _functions)
            {
                if (candidate.Name == name && arity >= candidate.MinArity && arity <= candidate.MaxArity)
                {
                    function = candidate;
                    return true;
                }
            }

            function = null;
            return false;
        }
    }

    private delegate XdmSequence BodyDelegate(XdmSequence[] arguments);

    private sealed class UserFunction(string local, int min, int max, BodyDelegate? body)
        : XPathHostFunction(new XPathQName(Ns, local), min, max)
    {
        public BodyDelegate? Body { get; set; } = body;

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            invocation.Result = Body!(invocation.Arguments.ToArray());
            return XPathEvaluationStatus.Ok;
        }
    }
}
