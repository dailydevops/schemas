namespace NetEvolve.Schemas.Benchmarks.Xml.Limits;

using NetEvolve.Schemas.Xml.Dtd.Contracts;

/// <summary>Builds the validator of the default limit benchmarks and proves what a limit does to an instance.</summary>
internal static class DefaultLimitValidator
{
    /// <summary>Creates a DTD validator with <see cref="ValidationLimits.Default"/>.</summary>
    /// <returns>The validator.</returns>
    public static IDtdValidator Create() => SchemaValidator.ForDtd().WithLimits(ValidationLimits.Default).Build();

    /// <summary>Validates and returns the number of issues.</summary>
    /// <param name="validator">The validator.</param>
    /// <param name="instance">The instance.</param>
    /// <returns>The number of issues.</returns>
    public static int Issues(IDtdValidator validator, byte[] instance) =>
        validator.Validate(instance.AsSpan()).Issues.Count;

    /// <summary>Throws unless the three amounts behave as the benchmark assumes: half and default accepted, double refused.</summary>
    /// <param name="validator">The validator.</param>
    /// <param name="half">The instance at 0.5x.</param>
    /// <param name="atDefault">The instance at 1x.</param>
    /// <param name="twice">The instance at 2x.</param>
    /// <param name="what">The limit, for the message.</param>
    public static void Prove(IDtdValidator validator, byte[] half, byte[] atDefault, byte[] twice, string what)
    {
        if (Issues(validator, half) != 0 || Issues(validator, atDefault) != 0 || Issues(validator, twice) == 0)
        {
            throw new InvalidOperationException($"The {what} limit does not behave as the benchmark assumes.");
        }
    }
}
