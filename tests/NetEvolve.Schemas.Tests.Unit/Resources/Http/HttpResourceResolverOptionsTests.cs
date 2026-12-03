namespace NetEvolve.Schemas.Tests.Unit.Resources.Http;

using System;
using NetEvolve.Schemas.Resources.Http;

internal sealed class HttpResourceResolverOptionsTests
{
    [Test]
    public async Task Default_IsDenyByDefault()
    {
        var options = HttpResourceResolverOptions.Default;

        await Assert.That(options.AllowedSchemes).IsEmpty();
        await Assert.That(options.AllowedHosts).IsEmpty();
        await Assert.That(options.AllowPrivateAddresses).IsFalse();
        await Assert.That(options.MaxRedirects).IsEqualTo(5);
        await Assert.That(options.MaxResponseBytes).IsEqualTo(4L * 1024 * 1024);
        await Assert.That(options.Timeout).IsEqualTo(TimeSpan.FromSeconds(30));
    }

    [Test]
    public async Task With_ReturnsNewInstanceAndLeavesTheOriginalUnchanged()
    {
        var original = HttpResourceResolverOptions.Default;

        var changed = original
            .WithAllowedSchemes("HTTPS", "http")
            .WithAllowedHosts("Example.ORG", "schemas.example.org.")
            .WithAllowPrivateAddresses(true)
            .WithMaxRedirects(0)
            .WithMaxResponseBytes(10)
            .WithTimeout(TimeSpan.FromMilliseconds(250));

        await Assert.That(original.AllowedHosts).IsEmpty();
        await Assert.That(changed.AllowedSchemes).IsEquivalentTo(["https", "http"]);
        await Assert.That(changed.AllowedHosts).IsEquivalentTo(["example.org", "schemas.example.org"]);
        await Assert.That(changed.AllowPrivateAddresses).IsTrue();
        await Assert.That(changed.MaxRedirects).IsEqualTo(0);
        await Assert.That(changed.MaxResponseBytes).IsEqualTo(10L);
        await Assert.That(changed.Timeout).IsEqualTo(TimeSpan.FromMilliseconds(250));
    }

    [Test]
    public async Task With_CallerArrayMutationAfterwards_DoesNotChangeTheOptions()
    {
        var hosts = new[] { "a.example" };

        var options = HttpResourceResolverOptions.Default.WithAllowedHosts(hosts);
        hosts[0] = "evil.example";

        await Assert.That(options.AllowedHosts).IsEquivalentTo(["a.example"]);
    }

    [Test]
    public async Task AllowLists_AreReadOnlyViews_ThatCannotBeCastToTheBackingArray()
    {
        var options = HttpResourceResolverOptions.Default.WithAllowedHosts("a.example").WithAllowedSchemes("https");

        await Assert.That(options.AllowedHosts is string[]).IsFalse();
        await Assert.That(options.AllowedSchemes is string[]).IsFalse();
    }

    [Test]
    public async Task With_InvalidArguments_Throw()
    {
        var o = HttpResourceResolverOptions.Default;

        await Assert.That(() => o.WithAllowedSchemes(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => o.WithAllowedSchemes("ftp")).Throws<ArgumentException>();
        await Assert.That(() => o.WithAllowedSchemes(" ")).Throws<ArgumentException>();
        await Assert.That(() => o.WithAllowedHosts(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => o.WithAllowedHosts("")).Throws<ArgumentException>();
        await Assert.That(() => o.WithAllowedHosts("a b")).Throws<ArgumentException>();
        await Assert.That(() => o.WithAllowedHosts("*.example.org")).Throws<ArgumentException>();
        await Assert.That(() => o.WithAllowedHosts("http://example.org")).Throws<ArgumentException>();
        await Assert.That(() => o.WithMaxRedirects(-1)).Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => o.WithMaxRedirects(HttpResourceResolverOptions.MaxRedirectsCeiling + 1))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => o.WithMaxResponseBytes(0)).Throws<ArgumentOutOfRangeException>();
        await Assert
            .That(() => o.WithMaxResponseBytes(ValidationLimits.MaxResourceSizeCeiling + 1))
            .Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => o.WithTimeout(TimeSpan.Zero)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => o.WithTimeout(TimeSpan.FromMinutes(11))).Throws<ArgumentOutOfRangeException>();
    }
}
