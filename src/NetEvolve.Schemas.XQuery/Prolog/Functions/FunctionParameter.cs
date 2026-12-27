namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One parameter of a function declaration: its name as written and its declared sequence type.</summary>
internal sealed class FunctionParameter
{
    /// <summary>Initializes a new instance of the <see cref="FunctionParameter"/> class.</summary>
    /// <param name="name">The name as written; its prefix is resolved against the namespaces of the prolog.</param>
    /// <param name="type">The declared sequence type, <see langword="null"/> for <c>item()*</c>.</param>
    public FunctionParameter(QualifiedName name, SequenceType? type)
    {
        Name = name;
        Type = type;
    }

    /// <summary>Gets the name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared sequence type, <see langword="null"/> when the parameter has none.</summary>
    public SequenceType? Type { get; }
}
