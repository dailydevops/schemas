namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One parameter of a function declaration: its name as written and its declared sequence type.</summary>
internal sealed class FunctionParameter
{
    /// <summary>Initializes a new instance of the <see cref="FunctionParameter"/> class.</summary>
    /// <param name="name">The name as written; its prefix is resolved against the namespaces of the prolog.</param>
    /// <param name="type">The declared sequence type, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="defaultValue">The default value expression of an optional parameter (XQuery 4.0), <see langword="null"/> for a required one.</param>
    public FunctionParameter(QualifiedName name, SequenceType? type, Expression? defaultValue = null)
    {
        Name = name;
        Type = type;
        Default = defaultValue;
    }

    /// <summary>Gets the name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the declared sequence type, <see langword="null"/> when the parameter has none.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the default value expression, <see langword="null"/> when the parameter is required.</summary>
    public Expression? Default { get; }

    /// <summary>Gets a value indicating whether a call must supply the parameter.</summary>
    public bool IsRequired => Default is null;
}
