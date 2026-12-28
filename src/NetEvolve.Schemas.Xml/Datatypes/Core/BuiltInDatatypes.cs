namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>The built-in datatypes of XSD 1.0 and XSD 1.1, assembled from the registrations listed in <c>BuiltInDatatypes.Sources.cs</c>.</summary>
public static partial class BuiltInDatatypes
{
    private static readonly Lazy<DatatypeRegistry> V10 = new(static () => new(XsdVersion.V10, Collect()));
    private static readonly Lazy<DatatypeRegistry> V11 = new(static () => new(XsdVersion.V11, Collect()));

    private static readonly Lazy<DatatypeRegistry> UnboundedV10 = new(static () => CreateUnbounded(XsdVersion.V10));
    private static readonly Lazy<DatatypeRegistry> UnboundedV11 = new(static () => CreateUnbounded(XsdVersion.V11));

    /// <summary>Gets the registry of a version; the same instance on every call.</summary>
    /// <param name="version">The XSD version.</param>
    /// <returns>The registry.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public static DatatypeRegistry For(XsdVersion version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        return version == XsdVersion.V10 ? V10.Value : V11.Value;
    }

    /// <summary>
    /// Gets the registry of a version, optionally with the date, time, and duration types over <see cref="XsdBigDateTime"/> and
    /// <see cref="XsdBigDuration"/>, so years and month counts beyond 17 digits are accepted; the same instance on every call.
    /// </summary>
    /// <param name="version">The XSD version.</param>
    /// <param name="unboundedTemporal">
    /// <see langword="true"/> to opt in: <c>duration</c>, <c>dateTime</c>, <c>date</c>, <c>time</c>, the Gregorian types, and the types
    /// derived from them then have the big value types. <see langword="false"/> gives the registry of <see cref="For(XsdVersion)"/>.
    /// </param>
    /// <returns>The registry.</returns>
    /// <remarks>Limitation: the XSD schema validation and XPath do not use the opt-in registry yet.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public static DatatypeRegistry For(XsdVersion version, bool unboundedTemporal)
    {
        var bounded = For(version);
        if (!unboundedTemporal)
        {
            return bounded;
        }

        return version == XsdVersion.V10 ? UnboundedV10.Value : UnboundedV11.Value;
    }

    private static DatatypeRegistry CreateUnbounded(XsdVersion version)
    {
        var replaced = new Dictionary<string, DatatypeRegistration>(StringComparer.Ordinal);
        foreach (var registration in BigTemporalDatatypes.Registrations)
        {
            replaced.Add(registration.Name, registration);
        }

        var all = Collect();
        for (var i = 0; i < all.Count; i++)
        {
            if (replaced.TryGetValue(all[i].Name, out var big))
            {
                all[i] = big;
            }
        }

        return new(version, all);
    }

    private static List<DatatypeRegistration> Collect()
    {
        var all = new List<DatatypeRegistration>();
        foreach (var source in Sources())
        {
            all.AddRange(source);
        }

        return all;
    }
}
