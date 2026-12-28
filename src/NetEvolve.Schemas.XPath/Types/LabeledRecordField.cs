namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One field declaration of a labeled record type (XPath 4.0, Record Types): the name, the type, and the initializing expression.</summary>
internal sealed class LabeledRecordField
{
    /// <summary>Initializes a new instance of the <see cref="LabeledRecordField"/> class.</summary>
    /// <param name="name">The field name, an NCName.</param>
    /// <param name="type">The declared type; <see langword="null"/> for <c>item()*</c>. Its names resolve in the static context of the declaration.</param>
    /// <param name="isFixed">Whether the field is <c>%fixed</c>: every instance has the value of the initializer.</param>
    /// <param name="initializer">Evaluates the initializing expression with the evaluation context of the coercion or cast, which is <see langword="null"/> when there is none; <see langword="null"/> when the field has none.</param>
    /// <param name="context">The static context that resolves the names in the type of this field, <see langword="null"/> for the context of the declaring type; a field that a derived type inherits keeps the context of the declaration that wrote it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public LabeledRecordField(
        string name,
        SequenceType? type,
        bool isFixed = false,
        Func<XPathEvaluationContext?, XdmSequence>? initializer = null,
        Func<XPathStaticContext>? context = null
    )
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Type = type;
        IsFixed = isFixed;
        Initializer = initializer;
        Context = context;
    }

    /// <summary>Gets the field name.</summary>
    public string Name { get; }

    /// <summary>Gets the declared type, <see langword="null"/> for <c>item()*</c>.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets a value indicating whether the field is <c>%fixed</c>.</summary>
    public bool IsFixed { get; }

    /// <summary>Gets the static context that resolves the names in the type of the field, <see langword="null"/> for the context of the declaring type.</summary>
    public Func<XPathStaticContext>? Context { get; }

    /// <summary>Gets the evaluation of the initializing expression, <see langword="null"/> when there is none.</summary>
    public Func<XPathEvaluationContext?, XdmSequence>? Initializer { get; }
}
