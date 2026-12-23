namespace NetEvolve.Schemas.XPath.Evaluation.Flow30;

using System;
using System.Text;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a string template (XPath 4.0): the expansions of its fixed and variable parts, concatenated. A fixed part is its
/// text. A variable part is atomized, every atomic item is cast to a string, and the strings are joined with one space between each pair; an
/// empty value is the zero-length string.
/// </summary>
/// <remarks>The length is checked against the string length limit of the evaluation before any text is appended.</remarks>
internal sealed class StringTemplateNode : ExecutableNode
{
    private readonly string?[] _fixed;
    private readonly ExecutableNode?[] _variable;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="StringTemplateNode"/> class.</summary>
    /// <param name="fixedText">For each part, its text when it is a fixed part, else <see langword="null"/>.</param>
    /// <param name="variable">For each part, its operand when it is a variable part, else <see langword="null"/>.</param>
    /// <param name="location">The location of the expression, reported with a limit breach.</param>
    /// <exception cref="ArgumentNullException">An array is <see langword="null"/>.</exception>
    public StringTemplateNode(string?[] fixedText, ExecutableNode?[] variable, SourceSpan location)
    {
        ArgumentNullException.ThrowIfNull(fixedText);
        ArgumentNullException.ThrowIfNull(variable);

        _fixed = fixedText;
        _variable = variable;
        _location = location;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">A part raises an error, an item cannot be cast to a string, or the result exceeds the string length limit.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var builder = new StringBuilder();
        for (var i = 0; i < _fixed.Length; i++)
        {
            var text = _fixed[i];
            if (text is not null)
            {
                Append(builder, text, context);
                continue;
            }

            var value = XPathAtomization.Atomize(_variable[i]!.Evaluate(context), context.Annotations);
            for (var j = 0; j < value.Count; j++)
            {
                if (j > 0)
                {
                    Append(builder, " ", context);
                }

                Append(builder, TextOf(value[j]), context);
            }
        }

        return XdmSequence.Create(XdmItem.FromString(builder.ToString()));
    }

    private void Append(StringBuilder builder, string text, XPathEvaluationContext context)
    {
        // The check comes before the text is copied, so a result that the limit forbids is never built.
        context.Limits.ThrowIfStringTooLong((long)builder.Length + text.Length, _location);
        _ = builder.Append(text);
    }

    private static string TextOf(in XdmItem item)
    {
        if (item.TryGetString(out var text))
        {
            return text!;
        }

        var status = CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var result);
        if (status != CastStatus.Ok)
        {
            throw XPathErrors.Exception(status.ToErrorCode());
        }

        _ = result.TryGetString(out text);
        return text!;
    }
}
