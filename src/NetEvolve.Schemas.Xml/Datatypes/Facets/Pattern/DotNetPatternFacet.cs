namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>
/// The pattern facet of one restriction step as <c>System.Xml.Schema</c> evaluates it (switch <c>UseDotNetPatternDialect</c>,
/// a deviation from the standard): the patterns are combined and translated into one .NET regular expression.
/// </summary>
/// <remarks>The .NET engine has no step limit; <see cref="MatchTimeout"/> bounds each match, and a match that reaches it fails.</remarks>
internal sealed class DotNetPatternFacet : IDiagnosticLexicalFacet
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private readonly Regex _regex;

    private DotNetPatternFacet(Regex regex) => _regex = regex;

    public FacetKind Kind => FacetKind.Pattern;

    // Returns null when the .NET engine rejects the combined expression.
    internal static DotNetPatternFacet? TryCreate(IReadOnlyList<string> patterns)
    {
        try
        {
#pragma warning disable MA0009 // The timeout is given; the options stay those of the baseline.
            return new DotNetPatternFacet(new Regex(Translate(patterns), RegexOptions.None, MatchTimeout));
#pragma warning restore MA0009
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public bool IsSatisfiedBy(ReadOnlySpan<char> lexical) => IsSatisfiedBy(lexical, out _);

    public bool IsSatisfiedBy(ReadOnlySpan<char> lexical, out DatatypeError diagnostic)
    {
        diagnostic = DatatypeError.None;
        try
        {
            return _regex.IsMatch(lexical.ToString());
        }
        catch (RegexMatchTimeoutException)
        {
            diagnostic = DatatypeError.PatternStepLimit;
            return false;
        }
    }

    // The groups are part of the dialect, because they shift the numbers of back references: "^(p)$" for one pattern,
    // "^((p)|(q))$" as soon as the combined text contains '|'. The escapes \c \d \i \w map to the XML classes of the .NET engine.
    private static string Translate(IReadOnlyList<string> patterns)
    {
        var combined = new StringBuilder("(");
        for (var i = 0; i < patterns.Count; i++)
        {
            _ = combined.Append(i == 0 ? "" : ")|(").Append(patterns[i]);
        }

        var source = combined.Append(')').ToString();
        var wrap = source.AsSpan().IndexOf('|') >= 0;
        var result = new StringBuilder(wrap ? "^(" : "^");
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] != '\\' || i + 1 == source.Length)
            {
                _ = result.Append(source[i]);
                continue;
            }

            var escape = source[++i];
            _ = escape switch
            {
                'c' or 'd' or 'i' or 'w' => result.Append("\\p{_xml").Append(char.ToUpperInvariant(escape)).Append('}'),
                'C' or 'D' or 'I' or 'W' => result.Append("\\P{_xml").Append(escape).Append('}'),
                _ => result.Append('\\').Append(escape),
            };
        }

        return result.Append(wrap ? ")$" : "$").ToString();
    }
}
