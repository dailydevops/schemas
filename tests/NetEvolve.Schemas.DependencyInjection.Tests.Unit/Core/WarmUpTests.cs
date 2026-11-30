namespace NetEvolve.Schemas.DependencyInjection.Tests.Unit.Core;

using Microsoft.Extensions.DependencyInjection;
using NetEvolve.Schemas.Testing.Fakes;

public class WarmUpTests
{
    [Test]
    public async Task WarmUp_BuildsPlainAndKeyedValidators_Once()
    {
        var plain = 0;
        var keyed = 0;
        using var provider = new ServiceCollection()
            .AddSchemaValidator(_ =>
            {
                _ = Interlocked.Increment(ref plain);
                return new FakeValidator();
            })
            .AddKeyedSchemaValidator(
                "a",
                (_, _) =>
                {
                    _ = Interlocked.Increment(ref keyed);
                    return new FakeValidator();
                }
            )
            .BuildServiceProvider();

        provider.WarmUpSchemaValidators();
        provider.WarmUpSchemaValidators();
        _ = provider.GetRequiredService<FakeValidator>();
        _ = provider.GetRequiredKeyedService<FakeValidator>("a");

        await Assert.That(plain).IsEqualTo(1);
        await Assert.That(keyed).IsEqualTo(1);
    }

    [Test]
    public async Task WarmUp_RepeatedRegistration_BuildsOnlyTheFirstFactory()
    {
        var second = 0;
        using var provider = new ServiceCollection()
            .AddSchemaValidator(_ => new FakeValidator())
            .AddSchemaValidator(_ =>
            {
                _ = Interlocked.Increment(ref second);
                return new FakeValidator();
            })
            .BuildServiceProvider();

        provider.WarmUpSchemaValidators();

        await Assert.That(second).IsEqualTo(0);
    }

    [Test]
    public async Task WarmUp_AnyKeyRegistration_IsSkipped()
    {
        var calls = 0;
        using var provider = new ServiceCollection()
            .AddKeyedSchemaValidator(
                KeyedService.AnyKey,
                (_, _) =>
                {
                    _ = Interlocked.Increment(ref calls);
                    return new FakeValidator();
                }
            )
            .BuildServiceProvider();

        provider.WarmUpSchemaValidators();

        await Assert.That(calls).IsEqualTo(0);
    }

    [Test]
    public async Task WarmUp_FailedBuild_SurfacesUnwrapped()
    {
        using var provider = new ServiceCollection()
            .AddSchemaValidator(_ => RegistrationTestSupport.Throw())
            .BuildServiceProvider();

        await Assert.That(provider.WarmUpSchemaValidators).ThrowsExactly<SchemaCompilationException>();
    }

    [Test]
    public async Task WarmUp_NullProvider_Throws() =>
        await Assert.That(() => ((IServiceProvider)null!).WarmUpSchemaValidators()).ThrowsExactly<ArgumentNullException>();
}
