namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using NetEvolve.Schemas.XQuery.Api;

public sealed class XQueryModuleResolverTests
{
    private const string Query = "import module namespace m = 'urn:example:m' at 'none', 'm.xq'; m:one()";
    private const string Module = "module namespace m = 'urn:example:m'; declare function m:one() { 1 };";

    [Test]
    public async Task Import_AsksEveryHintInOrderAndPassesTheToken(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        var resolver = new Resolver(("m.xq", Module));

        var result = XQueryExpression.TryCompile(Query, With(resolver), source.Token);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(resolver.Requests).IsEquivalentTo(["urn:example:m none", "urn:example:m m.xq"]);
        await Assert.That(resolver.Token == source.Token).IsTrue();
    }

    [Test]
    public async Task Import_WithoutAResolver_IsDenied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XQueryExpression.TryCompile(Query, cancellationToken: cancellationToken);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XQST0059");
    }

    [Test]
    public async Task Import_OfOneTextThroughTwoRoutes_LoadsOneModule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new Resolver(
            (
                "a.xq",
                "module namespace a = 'urn:example:a'; import module namespace m = 'urn:example:m' at 'other.xq'; declare function a:two() { m:one() + 1 };"
            ),
            ("m.xq", Module),
            ("other.xq", Module)
        );
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithModuleResolver(resolver)
            .WithMaxModuleCount(2)
            .Build();

        var result = XQueryExpression.TryCompile(
            "import module namespace a = 'urn:example:a' at 'a.xq'; import module namespace m = 'urn:example:m' at 'm.xq'; a:two() + m:one()",
            statics,
            cancellationToken: cancellationToken
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task Import_AboveTheModuleCount_IsAnEngineError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new Resolver(("m.xq", Module), ("n.xq", "module namespace n = 'urn:example:n';"));
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithModuleResolver(resolver)
            .WithMaxModuleCount(1)
            .Build();

        var result = XQueryExpression.TryCompile(
            "import module namespace m = 'urn:example:m' at 'm.xq'; import module namespace n = 'urn:example:n' at 'n.xq'; 1",
            statics,
            cancellationToken: cancellationToken
        );

        await Assert.That(result.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xquery}XQ0001");
    }

    [Test]
    public async Task Import_OfAModuleAboveTheSizeLimit_IsAnEngineError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new Resolver(("m.xq", Module + new string(' ', 16 * 1024 * 1024)));

        var result = XQueryExpression.TryCompile(Query, With(resolver), cancellationToken: cancellationToken);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xquery}XQ0003");
    }

    private static XQueryStaticContext With(IXQueryModuleResolver resolver) =>
        XQueryStaticContext.Default.ToBuilder().WithModuleResolver(resolver).Build();

    private sealed class Resolver : IXQueryModuleResolver
    {
        private readonly Dictionary<string, string> _modules = new(StringComparer.Ordinal);

        public Resolver(params (string Hint, string Text)[] modules)
        {
            foreach (var (hint, text) in modules)
            {
                _modules.Add(hint, text);
            }
        }

        public List<string> Requests { get; } = [];

        public CancellationToken Token { get; private set; }

        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? moduleSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add($"{targetNamespace} {locationHint}");
            Token = cancellationToken;
            return _modules.TryGetValue(locationHint ?? string.Empty, out moduleSource);
        }
    }
}
