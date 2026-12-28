namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.Resources;

/// <summary>
/// The resolver adapter handed to every run of one validator. It wraps the core <see cref="IResourceResolver"/> once, so
/// <c>document()</c> stays denied under the default resolver and no third resolver interface exists. It carries the limits of the
/// validator, which cap the documents and texts that the expressions of a run load.
/// </summary>
internal sealed class QueryResources
{
    internal QueryResources(IResourceResolver resolver, ValidationLimits? limits = null, string? defaultLanguage = null)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        Resolver = resolver;
        Limits = limits ?? ValidationLimits.Default;
        DefaultLanguage = defaultLanguage;
    }

    internal IResourceResolver Resolver { get; }

    internal ValidationLimits Limits { get; }

    /// <summary>Gets the default language that the evaluations of a run report; <see langword="null"/> keeps the engine default.</summary>
    internal string? DefaultLanguage { get; }
}
