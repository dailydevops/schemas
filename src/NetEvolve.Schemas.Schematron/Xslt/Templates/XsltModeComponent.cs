namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// A compiled <c>xsl:mode</c> declaration (XSLT 3.0 section 6.6.1): the built-in rule set and the handling of several matching
/// templates of one mode. A mode without a declaration is <see cref="Implicit"/>. Immutable.
/// </summary>
internal sealed class XsltModeComponent
{
    /// <summary>The mode that no declaration configures, as the specification declares it implicitly.</summary>
    internal static readonly XsltModeComponent Implicit = new(
        XsltModes.Default,
        onNoMatch: null,
        failOnMultiple: null,
        warnOnNoMatch: null,
        warnOnMultiple: null,
        default,
        resultType: null,
        copyNamespaces: null
    );

    // A null field is an attribute that no declaration specified; the property then reports the default.
    private readonly XsltOnNoMatch? _onNoMatch;
    private readonly bool? _failOnMultiple;
    private readonly bool? _warnOnNoMatch;
    private readonly bool? _warnOnMultiple;
    private readonly bool? _copyNamespaces;
    private readonly bool? _streamable;

    internal XsltModeComponent(
        string key,
        XsltOnNoMatch? onNoMatch,
        bool? failOnMultiple,
        bool? warnOnNoMatch,
        bool? warnOnMultiple,
        DocumentLocation location,
        XsltSequenceType? resultType = null,
        bool? copyNamespaces = null,
        bool? streamable = null
    )
    {
        ArgumentNullException.ThrowIfNull(key);

        Key = key;
        _onNoMatch = onNoMatch;
        _failOnMultiple = failOnMultiple;
        _warnOnNoMatch = warnOnNoMatch;
        _warnOnMultiple = warnOnMultiple;
        Location = location;
        ResultType = resultType;
        _copyNamespaces = copyNamespaces;
        _streamable = streamable;
    }

    /// <summary>Gets the key of the mode: <see cref="XsltModes.Default"/> or the expanded name.</summary>
    internal string Key { get; }

    /// <summary>Gets the built-in rule set.</summary>
    internal XsltOnNoMatch OnNoMatch => _onNoMatch ?? XsltOnNoMatch.TextOnlyCopy;

    /// <summary>Gets a value indicating whether <c>on-multiple-match="fail"</c> makes two equal matches an error instead of choosing the last.</summary>
    internal bool FailOnMultiple => _failOnMultiple ?? false;

    /// <summary>Gets a value indicating whether the built-in rule reports a warning.</summary>
    internal bool WarnOnNoMatch => _warnOnNoMatch ?? false;

    /// <summary>Gets a value indicating whether choosing the last of several equal matches reports a warning.</summary>
    internal bool WarnOnMultiple => _warnOnMultiple ?? true;

    /// <summary>Gets the <see langword="as"/> type of the results of all rules of the mode (XSLT 4.0 draft), or <see langword="null"/> for none.</summary>
    internal XsltSequenceType? ResultType { get; }

    /// <summary>Gets a value indicating whether the copies of the built-in rules keep the namespace nodes of their source (XSLT 4.0 draft); the default is <see langword="true"/>.</summary>
    internal bool CopyNamespaces => _copyNamespaces ?? true;

    /// <summary>Gets a value indicating whether the mode is declared <c>streamable</c> (#2509).</summary>
    internal bool Streamable => _streamable ?? false;

    /// <summary>Gets the location of the <c>xsl:mode</c> element.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>Tells whether another declaration of the same mode sets another value for an attribute that both specify (XTSE0545).</summary>
    /// <param name="other">The other declaration.</param>
    /// <returns><see langword="true"/> when no attribute that both specify differs.</returns>
    internal bool Agrees(XsltModeComponent other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Same(_onNoMatch, other._onNoMatch)
            && Same(_failOnMultiple, other._failOnMultiple)
            && Same(_warnOnNoMatch, other._warnOnNoMatch)
            && Same(_warnOnMultiple, other._warnOnMultiple)
            && Same(_copyNamespaces, other._copyNamespaces)
            && Same(_streamable, other._streamable)
            && (
                ResultType is null
                || other.ResultType is null
                || string.Equals(ResultType.Text, other.ResultType.Text, StringComparison.Ordinal)
            );
    }

    /// <summary>Merges per attribute: every attribute that <paramref name="top"/> specifies wins, the others keep this declaration's value.</summary>
    /// <param name="top">The declaration that takes priority.</param>
    /// <returns>The merged declaration, located at <paramref name="top"/>.</returns>
    internal XsltModeComponent Overlay(XsltModeComponent top)
    {
        ArgumentNullException.ThrowIfNull(top);

        return new(
            Key,
            top._onNoMatch ?? _onNoMatch,
            top._failOnMultiple ?? _failOnMultiple,
            top._warnOnNoMatch ?? _warnOnNoMatch,
            top._warnOnMultiple ?? _warnOnMultiple,
            top.Location,
            top.ResultType ?? ResultType,
            top._copyNamespaces ?? _copyNamespaces,
            top._streamable ?? _streamable
        );
    }

    private static bool Same<T>(T? a, T? b)
        where T : struct => !a.HasValue || !b.HasValue || EqualityComparer<T>.Default.Equals(a.Value, b.Value);
}
