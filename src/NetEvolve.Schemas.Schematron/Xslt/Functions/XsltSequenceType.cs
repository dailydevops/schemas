namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <see langword="as"/> type of a function, a parameter, or a result: a sequence type of XPath 2.0 with the function conversion rules
/// (XPath 2.0 section 3.1.5) applied to a value before the match. It reuses the sequence type matcher and the conversion of the
/// XPath package; this class only parses the text and chooses the conversion.
/// </summary>
/// <remarks>
/// Limitation: the item types are the built-in ones (schema-aware types await DEF-11, #23). Atomization, the cast of
/// <c>xs:untypedAtomic</c>, and the type promotion apply to every built-in atomic type, derived ones included; a kind test is
/// matched without atomization.
/// </remarks>
internal sealed class XsltSequenceType
{
    private readonly SequenceTypeMatcher _matcher;
    private readonly XPathParameterType _conversion;

    private XsltSequenceType(string text, SequenceTypeMatcher matcher, XPathParameterType conversion)
    {
        Text = text;
        _matcher = matcher;
        _conversion = conversion;
    }

    /// <summary>Gets the type as written.</summary>
    internal string Text { get; }

    /// <summary>Parses and binds a sequence type.</summary>
    /// <param name="text">The type as written in the <see langword="as"/> attribute.</param>
    /// <param name="context">The static context that binds the prefixes of the type.</param>
    /// <param name="type">The type when the result is <see langword="true"/>.</param>
    /// <param name="diagnostic">The static error when the result is <see langword="false"/>: XPST0003, XPST0051, XPST0081, or XPST0008.</param>
    /// <returns><see langword="true"/> when the text is a sequence type.</returns>
    internal static bool TryParse(
        string text,
        XPathStaticContext context,
        out XsltSequenceType type,
        out XPathDiagnostic diagnostic
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(context);

        type = null!;
        // The type is parsed as the right operand of instance of; anything that is not exactly one sequence type changes the shape of the tree.
        if (!XPathParser.TryParse(($"() instance of {text}").AsSpan(), context.Version, out var tree, out diagnostic))
        {
            return false;
        }

        if (tree is not InstanceOfExpression { Type: { } syntax })
        {
            diagnostic = new XPathDiagnostic(
                new XPathErrorCode("XPST0003"),
                XPathErrorKind.Static,
                "The text is not exactly one sequence type.",
                -1,
                0
            );
            return false;
        }

        try
        {
            var matcher = SequenceTypeMatcher.Create(syntax, context);
            type = new XsltSequenceType(text, matcher, XPathParameterType.FromSequenceType(syntax, context));
            return true;
        }
        catch (XPathException exception)
        {
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    /// <summary>Checks a value against the type without any conversion (XPath 2.0 section 2.5.4).</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the value matches.</returns>
    internal bool Matches(in XdmSequence value) => _matcher.Matches(in value);

    /// <summary>Converts a value by the function conversion rules and checks it against the type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="converted">The converted value when the result is <see langword="true"/>.</param>
    /// <param name="diagnostic">The dynamic error when the result is <see langword="false"/>: XPTY0004, or FORG0001 for an <c>xs:untypedAtomic</c> value that cannot be cast.</param>
    /// <param name="run">The run, whose stylesheet calls the initial values and constraints of a labeled record type use.</param>
    /// <returns><see langword="true"/> when the value matches the type after the conversion.</returns>
    internal bool TryConvert(
        in XdmSequence value,
        out XdmSequence converted,
        out XPathDiagnostic diagnostic,
        IQueryRun run
    )
    {
        converted = value;
        diagnostic = default;
        try
        {
            converted = FunctionConversion.Convert(
                in value,
                _conversion,
                UntypedAnnotationSource.Instance,
                context: ((run as IXsltFunctionRun)?.FunctionCalls as XsltFunctionHost)?.CoercionContext
            );
        }
        catch (XPathException exception)
        {
            diagnostic = exception.Diagnostic;
            return false;
        }

        if (_matcher.Matches(in converted))
        {
            return true;
        }

        diagnostic = new XPathDiagnostic(
            new XPathErrorCode("XPTY0004"),
            XPathErrorKind.Type,
            "The value does not match the required sequence type.",
            -1,
            0
        );
        return false;
    }
}
