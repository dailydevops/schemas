namespace NetEvolve.Schemas.Schematron.Scopes;

using System.Collections.Generic;

/// <summary>
/// A top-level <c>xsl:variable</c> or <c>xsl:param</c> reduced to what the planner needs (design #150 EP-4): the name as written, the
/// text of the value, the canonical <see langword="as"/> type, and whether the declaration is a parameter or a required one. The
/// planner gives it a slot of the schema level and compiles the value as it compiles the value of a <see langword="let"/>, so the
/// scopes know nothing of XSLT.
/// </summary>
internal sealed class GlobalDeclaration
{
    internal GlobalDeclaration(
        string name,
        string? value,
        string? declaredType,
        bool isParameter,
        bool isRequired,
        DocumentLocation location,
        object? contentSource = null,
        string? baseUri = null,
        string? visibleName = null,
        IReadOnlyDictionary<string, string>? view = null,
        string? parameterName = null,
        bool isSupplied = false,
        string? schemaRole = null
    )
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        VisibleName = visibleName ?? name;
        ParameterName = parameterName ?? name;
        View = view;
        Value = value;
        DeclaredType = declaredType;
        IsParameter = isParameter;
        IsRequired = isRequired;
        Location = location;
        ContentSource = contentSource;
        BaseUri = baseUri;
        IsSupplied = isSupplied;
        SchemaRole = schemaRole;
    }

    /// <summary>Gets the schema role of the element that gives <see cref="Value"/>, <see langword="null"/> for the unnamed role (#3079).</summary>
    internal string? SchemaRole { get; }

    /// <summary>Gets a value indicating whether an <c>xsl:with-param</c> of an <c>xsl:use-package</c> supplies the value (#2900).</summary>
    internal bool IsSupplied { get; }

    /// <summary>Gets the name under which the caller gives a value to a parameter; it differs from <see cref="Name"/> for a parameter of a used package (#2344).</summary>
    internal string ParameterName { get; }

    /// <summary>Gets the base URI of the declaration, <see langword="null"/> for the system identifier of the schema (#1499).</summary>
    internal string? BaseUri { get; }

    /// <summary>Gets the name as written; it is the key of the caller value of a parameter, and the key of the declaration in the plan.</summary>
    internal string Name { get; }

    /// <summary>
    /// Gets the name under which the schema level reads the declaration, or an empty string when the schema level cannot see it. It
    /// differs from <see cref="Name"/> for a global of a used package (#2344).
    /// </summary>
    internal string VisibleName { get; }

    /// <summary>
    /// Gets the globals that the value of the declaration reads, by the <see cref="Name"/> of each and the name the value writes for it,
    /// or <see langword="null"/> when the value reads the globals of the schema level by their names.
    /// </summary>
    internal IReadOnlyDictionary<string, string>? View { get; }

    /// <summary>Gets the value expression, or <see langword="null"/> for a required parameter, which has no default.</summary>
    internal string? Value { get; }

    /// <summary>Gets the canonical <see langword="as"/> type, such as <c>xs:integer</c>, or <see langword="null"/>.</summary>
    internal string? DeclaredType { get; }

    /// <summary>Gets a value indicating whether the declaration is an <c>xsl:param</c>, which the caller can set.</summary>
    internal bool IsParameter { get; }

    /// <summary>Gets a value indicating whether the caller must supply a value.</summary>
    internal bool IsRequired { get; }

    /// <summary>Gets the location of the element.</summary>
    internal DocumentLocation Location { get; }

    /// <summary>
    /// Gets what the XSLT layer compiles into the value of a declaration with a sequence constructor (#1160), or <see langword="null"/>
    /// for a <see langword="select"/> declaration. The scopes only keep it; <see cref="Value"/> is <see langword="null"/> then and the
    /// binder asks <c>IEmbeddedContent</c> for the value.
    /// </summary>
    internal object? ContentSource { get; }
}
