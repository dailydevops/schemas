namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// A compiled <c>xsl:mode</c> declaration (XSLT 3.0 section 6.6.1): the built-in rule set and the handling of several matching
/// templates of one mode. A mode without a declaration is <see cref="Implicit"/>. Immutable.
/// </summary>
internal sealed class XsltModeComponent
{
    /// <summary>The mode that no declaration configures, as the specification declares it implicitly.</summary>
    internal static readonly XsltModeComponent Implicit = new(
        XsltModes.Default,
        XsltOnNoMatch.TextOnlyCopy,
        failOnMultiple: false,
        warnOnNoMatch: false,
        warnOnMultiple: true,
        default
    );

    internal XsltModeComponent(
        string key,
        XsltOnNoMatch onNoMatch,
        bool failOnMultiple,
        bool warnOnNoMatch,
        bool warnOnMultiple,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(key);

        Key = key;
        OnNoMatch = onNoMatch;
        FailOnMultiple = failOnMultiple;
        WarnOnNoMatch = warnOnNoMatch;
        WarnOnMultiple = warnOnMultiple;
        Location = location;
    }

    /// <summary>Gets the key of the mode: <see cref="XsltModes.Default"/> or the expanded name.</summary>
    internal string Key { get; }

    /// <summary>Gets the built-in rule set.</summary>
    internal XsltOnNoMatch OnNoMatch { get; }

    /// <summary>Gets a value indicating whether <c>on-multiple-match="fail"</c> makes two equal matches an error instead of choosing the last.</summary>
    internal bool FailOnMultiple { get; }

    /// <summary>Gets a value indicating whether the built-in rule reports a warning.</summary>
    internal bool WarnOnNoMatch { get; }

    /// <summary>Gets a value indicating whether choosing the last of several equal matches reports a warning.</summary>
    internal bool WarnOnMultiple { get; }

    /// <summary>Gets the location of the <c>xsl:mode</c> element.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>Tells whether another declaration of the same mode sets the same values.</summary>
    /// <param name="other">The other declaration.</param>
    /// <returns><see langword="true"/> when every attribute has the same value.</returns>
    internal bool Agrees(XsltModeComponent other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return OnNoMatch == other.OnNoMatch
            && FailOnMultiple == other.FailOnMultiple
            && WarnOnNoMatch == other.WarnOnNoMatch
            && WarnOnMultiple == other.WarnOnMultiple;
    }
}
