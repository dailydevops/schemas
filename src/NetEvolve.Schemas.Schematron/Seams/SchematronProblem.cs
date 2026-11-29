namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>A load, compile, or evaluation problem; converted to a <see cref="ValidationIssue"/> by the mapper.</summary>
internal readonly struct SchematronProblem
{
    internal SchematronProblem(
        DiagnosticCode code,
        string message,
        DocumentLocation location,
        string? constraint = null,
        string? errorNamespace = null,
        bool uncatchable = false
    )
    {
        Code = code;
        Message = message;
        Location = location;
        Constraint = constraint;
        ErrorNamespace = errorNamespace;
        IsUncatchable = uncatchable;
    }

    /// <summary>Returns the same problem at another location, as the element that holds the expression.</summary>
    /// <param name="location">The new location.</param>
    /// <returns>The relocated problem.</returns>
    internal SchematronProblem At(DocumentLocation location) =>
        new(Code, Message, location, Constraint, ErrorNamespace, IsUncatchable);

    internal DiagnosticCode Code { get; }

    internal string Message { get; }

    internal DocumentLocation Location { get; }

    internal string? Constraint { get; }

    /// <summary>Gets the namespace of the error name that <see cref="Constraint"/> is the local part of, or <see langword="null"/> for the error namespace of XPath and XSLT.</summary>
    internal string? ErrorNamespace { get; }

    /// <summary>Gets a value indicating whether <c>xsl:try</c> must not catch the problem: a denied resource.</summary>
    internal bool IsUncatchable { get; }
}
