namespace NetEvolve.Schemas.Benchmarks.Xsd.Limits;

using System.Text;

/// <summary>Builds the validator of the limit benchmarks for given limits.</summary>
internal static class LimitValidators
{
    /// <summary>Compiles the recursive schema with the given limits.</summary>
    /// <param name="limits">The limits.</param>
    /// <returns>The validator.</returns>
    public static IXsdValidator Create(ValidationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        return SchemaValidator
            .ForXsd()
            .WithLimits(limits)
            .AddSchema(Encoding.UTF8.GetBytes(LimitBenchmarkInput.Schema), "urn:benchmark:limits.xsd")
            .Build();
    }

    /// <summary>Validates the instance on a thread with a fixed stack size.</summary>
    /// <param name="validator">The validator.</param>
    /// <param name="instance">The instance.</param>
    /// <param name="stackBytes">The stack size of the thread in bytes.</param>
    /// <returns>The number of issues.</returns>
    public static int ValidateOnStack(IXsdValidator validator, byte[] instance, int stackBytes)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(instance);

        var issues = 0;
        var thread = new Thread(() => issues = validator.Validate(instance.AsSpan()).Issues.Count, stackBytes);
        thread.Start();
        thread.Join();

        return issues;
    }
}
