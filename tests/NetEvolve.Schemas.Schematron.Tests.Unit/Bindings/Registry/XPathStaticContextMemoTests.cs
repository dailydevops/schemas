namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Registry;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The static context of a scope is built once (#1208): the part that is constant per binding, namespaces, and base URI is shared,
/// and each scope adds only its variables.
/// </summary>
public class XPathStaticContextMemoTests
{
    private const string BaseUri = "file:///schema.sch";

    private static readonly SchematronNamespace[] Namespaces =
    [
        new(new DocumentLocation(BaseUri, 1, 1), "xsl", "http://www.w3.org/1999/XSL/Transform"),
    ];

    private static QueryStaticScope Scope(string[] names, string baseUri = BaseUri) =>
        new(Namespaces, names, baseUri, SchematronEdition.Iso2016);

    private static SchematronSchema Schema() =>
        new(
            new DocumentLocation("memo.sch", 1, 1),
            null,
            [],
            [],
            [],
            [],
            null,
            null,
            null,
            null,
            null,
            SchematronEdition.Iso2016,
            null,
            "xslt2",
            [],
            [],
            [],
            []
        );

    private static XPathQueryBinding Xslt2()
    {
        _ = PipelineBindings.Registry.TryResolve(Schema(), out var binding, out _);
        return (XPathQueryBinding)binding;
    }

    [Test]
    public async Task StaticContextOf_SameScopeTwice_ReturnsOneContext()
    {
        var binding = Xslt2();
        var scope = Scope(["x"]);

        var first = binding.StaticContextOf(scope, out _);
        var second = binding.StaticContextOf(scope, out _);

        _ = await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    public async Task StaticContextOf_ScopesWithoutVariables_ShareTheBaseContext()
    {
        var binding = Xslt2();

        var first = binding.StaticContextOf(Scope([]), out _);
        var second = binding.StaticContextOf(Scope(["", ""]), out _);

        _ = await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    public async Task StaticContextOf_ConcurrentScopesOfOtherDocuments_KeepTheBaseContextStable(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var binding = Xslt2();
        var expected = binding.StaticContextOf(Scope([]), out _);
        var stop = false;

        // Other builds that share the binding use their own namespace lists; they must not evict this scope's base context (#1645).
        var noise = Task.Run(
            () =>
            {
                while (!Volatile.Read(ref stop))
                {
                    _ = binding.StaticContextOf(
                        new QueryStaticScope(
                            [new(new DocumentLocation(BaseUri, 1, 1), "n", "urn:noise")],
                            [],
                            "file:///noise.sch",
                            SchematronEdition.Iso2016
                        ),
                        out _
                    );
                }
            },
            cancellationToken
        );

        var stable = true;
        for (var i = 0; i < 20_000 && stable; i++)
        {
            stable = ReferenceEquals(binding.StaticContextOf(Scope([]), out _), expected);
        }

        Volatile.Write(ref stop, true);
        await noise.WaitAsync(cancellationToken);

        _ = await Assert.That(stable).IsTrue();
    }

    [Test]
    public async Task StaticContextOf_OtherBaseUri_ReturnsAnotherContext()
    {
        var binding = Xslt2();

        var first = binding.StaticContextOf(Scope([]), out _);
        var second = binding.StaticContextOf(Scope([], "file:///other.sch"), out _);

        _ = await Assert.That(second).IsNotSameReferenceAs(first);
    }

    [Test]
    [Arguments("system-property('xsl:version')")]
    [Arguments("function-available('concat')")]
    [Arguments("$x + 1")]
    public async Task TryCompile_WithVariablesInScope_Succeeds(string expression)
    {
        var ok = Xslt2()
            .TryCompile(expression.AsSpan(), QueryExpressionKind.Value, Scope(["x"]), out _, out var problem);

        _ = await Assert.That(ok).IsTrue().Because(problem.Message);
    }
}
