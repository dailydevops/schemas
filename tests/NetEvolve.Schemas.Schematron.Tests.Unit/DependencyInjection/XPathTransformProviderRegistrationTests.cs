namespace NetEvolve.Schemas.Schematron.Tests.Unit.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

public class XPathTransformProviderRegistrationTests
{
    [Test]
    public async Task AddXPathTransformProvider_NullServices_ThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        _ = await Assert
            .That(() => services.AddXPathTransformProvider())
            .Throws<ArgumentNullException>()
            .WithParameterName("services");
    }

    [Test]
    public async Task AddXPathTransformProvider_RegistersTheRunnerAsASingleton()
    {
        using var provider = new ServiceCollection().AddXPathTransformProvider().BuildServiceProvider();

        var first = provider.GetRequiredService<IXPathTransformProvider>();

        await Assert.That(first).IsSameReferenceAs(provider.GetRequiredService<IXPathTransformProvider>());
    }

    [Test]
    public async Task AddXPathTransformProvider_KeepsAnExistingRegistration()
    {
        var existing = new Existing();
        using var provider = new ServiceCollection()
            .AddSingleton<IXPathTransformProvider>(existing)
            .AddXPathTransformProvider()
            .BuildServiceProvider();

        await Assert.That(provider.GetRequiredService<IXPathTransformProvider>()).IsSameReferenceAs(existing);
    }

    private sealed class Existing : IXPathTransformProvider
    {
        public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context) => options;
    }
}
