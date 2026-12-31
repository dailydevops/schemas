namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>An annotation (XQuery 3.0, production Annotation): <c>"%" EQName ("(" Literal ("," Literal)* ")")?</c>, with its name unresolved and its literals as written.</summary>
internal sealed class Annotation
{
    /// <summary>Initializes a new instance of the <see cref="Annotation"/> class.</summary>
    /// <param name="location">The source location, from the percent sign to the last token.</param>
    /// <param name="name">The name of the annotation.</param>
    /// <param name="values">The values of the literals in order: the decoded string, or the text of a number.</param>
    /// <param name="arguments">
    /// The literals as expressions in order (XPath 4.0): a string, a number with an optional sign, <c>true()</c> or <c>false()</c>, or a QName literal; empty
    /// before XPath 4.0, where <paramref name="values"/> is the only form.
    /// </param>
    public Annotation(
        SourceSpan location,
        QualifiedName name,
        IReadOnlyList<string> values,
        IReadOnlyList<Expression>? arguments = null
    )
    {
        Location = location;
        Name = name;
        Values = values;
        Arguments = arguments ?? [];
    }

    /// <summary>Gets the source location.</summary>
    public SourceSpan Location { get; }

    /// <summary>Gets the name of the annotation; a name without a prefix is in the namespace of the annotations the host defines.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the values of the literals in order.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>Gets the literals as expressions in order (XPath 4.0), empty before XPath 4.0.</summary>
    public IReadOnlyList<Expression> Arguments { get; }
}
