namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// A function of XPath 4.0 that returns a <c>fn:schema-type-record</c>. The registry binds a copy to the schema provider of the static
/// context, the in-scope schema types.
/// </summary>
internal abstract class SchemaTypeAwareFunction : XPathFunction
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    protected SchemaTypeAwareFunction(string name, string parameter, string result)
        : base(
            new XPathQName(FunctionNamespace, name),
            1,
            1,
            [XPathParameterType.FromSequenceType(Parse(parameter), SchemaTypeRecord.Statics)]
        )
    {
        DeclareParameter(0, Bind(parameter));
        DeclareResult(1, 1, Bind(result));
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <summary>Gets the schema provider of the static context, <see langword="null"/> for the built-in types only.</summary>
    protected IXPathSchemaProvider? Schema { get; private set; }

    /// <summary>Creates a copy of this function that reads the types of a schema provider.</summary>
    /// <param name="provider">The provider.</param>
    /// <returns>The bound copy; this function is unchanged.</returns>
    internal XPathFunction WithSchema(IXPathSchemaProvider provider)
    {
        var bound = (SchemaTypeAwareFunction)MemberwiseClone();
        bound.Schema = provider;
        return bound;
    }

    /// <summary>Binds a fixed sequence type text of a signature.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The type.</returns>
    internal static SequenceTypeInfo Bind(string text) => SequenceTypeInfo.Bind(Parse(text), SchemaTypeRecord.Statics);

    // The texts are fixed, so the parse cannot fail.
    private static SequenceType Parse(string text) =>
        XPathParser.TryParse($"() instance of {text}".AsSpan(), XPathVersion.V40, out var tree, out var diagnostic)
        && tree is InstanceOfExpression { Type: { } type }
            ? type
            : throw new InvalidOperationException($"'{text}' is not a sequence type: {diagnostic.Message}");
}
