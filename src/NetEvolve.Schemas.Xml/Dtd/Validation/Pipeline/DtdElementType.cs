namespace NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;
using NetEvolve.Schemas.Xml.Dtd.Validation.ContentModels;

/// <summary>What the built-in steps know about one element type, looked up once per element name of a run.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct DtdElementType
{
    /// <summary>Initializes a new instance of the <see cref="DtdElementType"/> struct.</summary>
    /// <param name="symbol">The symbol of the name in the content models, -1 when no model knows it.</param>
    /// <param name="content">The content declaration, <see langword="null"/> when the element type is not declared.</param>
    /// <param name="rules">The attribute rules, <see langword="null"/> when no attributes are declared.</param>
    internal DtdElementType(int symbol, DtdContentElement? content, DtdAttributeStep.ElementRules? rules)
    {
        Symbol = symbol;
        Content = content;
        Rules = rules;
    }

    /// <summary>Gets the symbol of the name in the content models, -1 when no model knows it.</summary>
    internal int Symbol { get; }

    /// <summary>Gets the content declaration, <see langword="null"/> when the element type is not declared.</summary>
    internal DtdContentElement? Content { get; }

    /// <summary>Gets the attribute rules, <see langword="null"/> when no attributes are declared.</summary>
    internal DtdAttributeStep.ElementRules? Rules { get; }
}
