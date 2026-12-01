#pragma warning disable NE0002 // Approved namespace Microsoft.Extensions.DependencyInjection (design #111 DP-9)

namespace Microsoft.Extensions.DependencyInjection;

using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetEvolve.Schemas;

/// <summary>Registers plain and keyed schema validators as lazily built singletons.</summary>
/// <remarks>
/// Every method has <c>TryAdd</c> semantics: a repeated registration for the same service type (and key) is a silent
/// no-op and its factory is never invoked. Nothing is built at registration; the factory runs on the first resolve and
/// a failure such as <see cref="SchemaCompilationException"/> surfaces unwrapped and is not cached.
/// Limitation: keyed registration needs a container that implements <see cref="IKeyedServiceProvider"/>
/// (Microsoft.Extensions.DependencyInjection 8.0 or later); there is no fallback for other containers.
/// </remarks>
public static class SchemaValidatorServiceCollectionExtensions
{
    /// <summary>Registers a singleton validator that is built by <paramref name="factory"/> on first resolve.</summary>
    /// <typeparam name="TValidator">The validator type, which is also the registered service type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="factory">Builds the validator.</param>
    /// <returns>The same <paramref name="services"/> instance.</returns>
    public static IServiceCollection AddSchemaValidator<TValidator>(
        this IServiceCollection services,
        Func<IServiceProvider, TValidator> factory
    )
        where TValidator : class, ISchemaValidator
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        var added = true;
        for (var i = 0; i < services.Count; i++)
        {
            var d = services[i];
            if (d.ServiceType == typeof(TValidator) && !d.IsKeyedService)
            {
                added = false;
                break;
            }
        }

        services.TryAddSingleton(factory);

        if (added)
        {
            // Resolving the marker resolves the validator; registered only when this call added the validator (repeat-safe).
            _ = services.AddSingleton<WarmUpMarker>(static provider =>
            {
                _ = provider.GetRequiredService<TValidator>();
                return WarmUpMarker.Instance;
            });
        }

        return services;
    }

    /// <summary>
    /// Builds every validator registered through <see cref="AddSchemaValidator{TValidator}"/> and
    /// <see cref="AddKeyedSchemaValidator{TValidator}"/>, so that compilation problems surface at startup instead of on the first
    /// resolve. The host calls this itself, for example right after building the provider.
    /// </summary>
    /// <param name="provider">The service provider.</param>
    /// <remarks>
    /// A failed build surfaces unwrapped (for example <see cref="SchemaCompilationException"/>) and is not cached. Registrations
    /// under <see cref="KeyedService.AnyKey"/> are skipped, because their keys are unknown until requested.
    /// </remarks>
    public static void WarmUpSchemaValidators(this IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        foreach (var _ in provider.GetServices<WarmUpMarker>()) { }

        if (provider is IKeyedServiceProvider)
        {
            foreach (var _ in provider.GetKeyedServices<ISchemaValidator>(KeyedService.AnyKey)) { }
        }
    }

    private sealed class WarmUpMarker
    {
        internal static readonly WarmUpMarker Instance = new();
    }

    /// <summary>
    /// Registers a keyed singleton validator that is built by <paramref name="factory"/> on first resolve, and forwards
    /// <see cref="ISchemaValidator"/> under the same key to it.
    /// </summary>
    /// <typeparam name="TValidator">The validator type, which is also the registered service type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="serviceKey">
    /// The key that names exactly one validator, or <see cref="KeyedService.AnyKey"/> to register one validator per
    /// requested key: the factory then runs once per requested key, receives that concrete key, and its result is cached
    /// per key like a regular keyed singleton.
    /// </param>
    /// <param name="factory">Builds the validator from the provider and the key.</param>
    /// <returns>The same <paramref name="services"/> instance.</returns>
    public static IServiceCollection AddKeyedSchemaValidator<TValidator>(
        this IServiceCollection services,
        object serviceKey,
        Func<IServiceProvider, object?, TValidator> factory
    )
        where TValidator : class, ISchemaValidator
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceKey);
        ArgumentNullException.ThrowIfNull(factory);

        services.TryAddKeyedSingleton(serviceKey, factory);

        if (typeof(TValidator) != typeof(ISchemaValidator))
        {
            services.TryAddKeyedSingleton<ISchemaValidator>(serviceKey, static (provider, key) =>
                provider.GetRequiredKeyedService<TValidator>(key)
            );
        }

        return services;
    }
}
