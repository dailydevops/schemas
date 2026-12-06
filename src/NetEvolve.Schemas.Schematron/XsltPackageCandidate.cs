namespace NetEvolve.Schemas.Schematron;

using System;

/// <summary>One available version of an XSLT package: its version string and the location of its document.</summary>
public sealed class XsltPackageCandidate
{
    /// <summary>Creates a candidate.</summary>
    /// <param name="version">The version of the package, dot-separated non-negative integers such as <c>1.2.3</c>.</param>
    /// <param name="location">
    /// The location of the package document. It is resolved against the base URI of the using module and fetched through the
    /// resolver of the validator.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="version"/> or <paramref name="location"/> is <see langword="null"/> or empty.</exception>
    public XsltPackageCandidate(string version, string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(version);
        ArgumentException.ThrowIfNullOrEmpty(location);

        Version = version;
        Location = location;
    }

    /// <summary>Gets the version of the package.</summary>
    public string Version { get; }

    /// <summary>Gets the location of the package document.</summary>
    public string Location { get; }
}
