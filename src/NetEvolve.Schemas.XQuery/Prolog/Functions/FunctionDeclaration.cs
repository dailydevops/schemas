namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare function p:f($a as T, ...) as R { body };</c> or its <c>external</c> form (XQuery 1.0, section 4.15). It belongs
/// to the second part of the prolog.
/// </summary>
internal sealed class FunctionDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="FunctionDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="prefix">The prefix of the function name, <see langword="null"/> when it has none.</param>
    /// <param name="localName">The local part of the function name.</param>
    /// <param name="nameSpan">The offset and length of the function name in the query text.</param>
    /// <param name="parameters">The parameters in order.</param>
    /// <param name="returnType">The declared result type, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="body">The function body, <see langword="null"/> for an external function.</param>
    /// <param name="namespaceUri">The URI of a <c>Q{uri}local</c> name, which then has no prefix; <see langword="null"/> for every other name.</param>
    /// <param name="annotations">The annotations in front of <c>function</c> (XQuery 3.0), none when it has none.</param>
    public FunctionDeclaration(
        SourceSpan location,
        string? prefix,
        string localName,
        SourceSpan nameSpan,
        IReadOnlyList<FunctionParameter> parameters,
        SequenceType? returnType,
        Expression? body,
        string? namespaceUri = null,
        IReadOnlyList<Annotation>? annotations = null
    )
        : base(location)
    {
        Annotations = annotations ?? [];
        Prefix = prefix;
        NamespaceUri = namespaceUri;
        LocalName = localName;
        NameSpan = nameSpan;
        Parameters = parameters;
        ReturnType = returnType;
        Body = body;
    }

    /// <summary>Gets the annotations in front of <c>function</c> (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <summary>Gets the prefix of the function name, <see langword="null"/> when it has none.</summary>
    public string? Prefix { get; }

    /// <summary>Gets the URI of a <c>Q{uri}local</c> name, which then has no prefix; <see langword="null"/> for every other name.</summary>
    public string? NamespaceUri { get; }

    /// <summary>Gets the local part of the function name.</summary>
    public string LocalName { get; }

    /// <summary>Gets the offset and length of the function name in the query text.</summary>
    public SourceSpan NameSpan { get; }

    /// <summary>Gets the parameters in order.</summary>
    public IReadOnlyList<FunctionParameter> Parameters { get; }

    /// <summary>Gets the declared result type, <see langword="null"/> when the function has none.</summary>
    public SequenceType? ReturnType { get; }

    /// <summary>Gets the function body, <see langword="null"/> for an external function.</summary>
    public Expression? Body { get; }

    /// <summary>Gets a value indicating whether a parameter has a default value (XQuery 4.0).</summary>
    public bool HasDefaults
    {
        get
        {
            foreach (var parameter in Parameters)
            {
                if (!parameter.IsRequired)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets a value indicating whether the function is implemented outside the query.</summary>
    public bool IsExternal => Body is null;
}
