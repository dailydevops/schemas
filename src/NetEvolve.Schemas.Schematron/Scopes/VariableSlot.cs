namespace NetEvolve.Schemas.Schematron.Scopes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>One declared variable: its slot, its compiled value, and what is known about its type before any evaluation.</summary>
internal sealed class VariableSlot
{
    internal VariableSlot(
        string name,
        int slot,
        ScopeLevel level,
        DocumentLocation location,
        QueryExpression? value,
        string? declaredType,
        SchematronProblem? staticProblem,
        bool isParameter = false,
        IReadOnlyList<SchematronNode>? content = null,
        bool hasGlobalContent = false,
        string? baseUri = null,
        QueryExpression? typeSource = null,
        string? parameterName = null
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 0);

        Name = name;
        ParameterName = parameterName ?? name;
        Slot = slot;
        Level = level;
        Location = location;
        Value = value;
        DeclaredType = declaredType;
        StaticProblem = staticProblem;
        IsParameter = isParameter;
        Content = content;
        HasGlobalContent = hasGlobalContent;
        BaseUri = baseUri;
        TypeSource = typeSource;
    }

    internal string Name { get; }

    /// <summary>Gets the name under which the caller gives a value to a parameter; it differs from <see cref="Name"/> for a parameter of a used package (#2344).</summary>
    internal string ParameterName { get; }

    internal int Slot { get; }

    internal ScopeLevel Level { get; }

    internal DocumentLocation Location { get; }

    /// <summary>Gets the compiled value, or <see langword="null"/> for a <c>param</c> without a default.</summary>
    internal QueryExpression? Value { get; }

    /// <summary>Gets the <see langword="as"/> type as written, or <see langword="null"/>.</summary>
    internal string? DeclaredType { get; }

    /// <summary>
    /// Gets the type error of a constant at pattern or rule level, found once at compile; it is reported at the start of every pass
    /// or firing and marks the slot failed, as an evaluate-stage issue (design #150 EP-5).
    /// </summary>
    internal SchematronProblem? StaticProblem { get; }

    /// <summary>Gets a value indicating whether the variable is a schema-level <c>param</c>, which the caller can set.</summary>
    internal bool IsParameter { get; }

    /// <summary>
    /// Gets the element content of a <see langword="let"/> without a <see langword="value"/> attribute, or <see langword="null"/>; the binder
    /// builds it into a temporary tree when the slot is read, and <see cref="Value"/> is <see langword="null"/> then.
    /// </summary>
    internal IReadOnlyList<SchematronNode>? Content { get; }

    /// <summary>
    /// Gets a value indicating whether the slot is a global <c>xsl:variable</c> or <c>xsl:param</c> with a sequence constructor (#1160),
    /// whose compiled body the <see cref="IEmbeddedContent"/> of the run holds.
    /// </summary>
    internal bool HasGlobalContent { get; }

    /// <summary>Gets the base URI that an <c>xml:base</c> sets for the declaration, or <see langword="null"/> for none (#1499).</summary>
    internal string? BaseUri { get; }

    /// <summary>
    /// Gets an expression compiled in the scope of the declaration with a declared type beyond the four atomic ones, or <see langword="null"/>;
    /// the run converts a caller value or element content with the sequence type it carries (#392).
    /// </summary>
    internal QueryExpression? TypeSource { get; }
}
