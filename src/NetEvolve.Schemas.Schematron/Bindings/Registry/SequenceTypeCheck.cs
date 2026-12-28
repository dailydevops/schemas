namespace NetEvolve.Schemas.Schematron.Bindings.Registry;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A bound XPath 2.0 sequence type that a <see langword="let"/> declares with <see langword="as"/>: a value is converted by the function
/// conversion rules (XPath 2.0 section 3.1.5) and matched against the type (#392). It reuses the matcher and the conversion of the XPath
/// package. The layering rule keeps the XSLT folders out of reach of a binding, so the few lines of <c>XsltSequenceType</c> are repeated here.
/// </summary>
/// <remarks>Limitation: the item types are the built-in ones; schema-aware types await DEF-11 (#23).</remarks>
internal sealed class SequenceTypeCheck
{
    private readonly SequenceTypeMatcher _matcher;
    private readonly XPathParameterType _conversion;

    private SequenceTypeCheck(SequenceTypeMatcher matcher, XPathParameterType conversion)
    {
        _matcher = matcher;
        _conversion = conversion;
    }

    /// <summary>Determines whether a declared type is one of the four canonical atomic types that have a dedicated check.</summary>
    /// <param name="declared">The declared type, canonical when it is one of the four.</param>
    /// <returns><see langword="true"/> for <c>xs:string</c>, <c>xs:boolean</c>, <c>xs:double</c>, and <c>xs:integer</c>.</returns>
    internal static bool IsCanonicalAtomic(string declared) =>
        declared is "xs:string" or "xs:boolean" or "xs:double" or "xs:integer";

    /// <summary>Parses and binds a sequence type.</summary>
    /// <param name="text">The type as written.</param>
    /// <param name="context">The static context that binds the prefixes of the type.</param>
    /// <param name="check">The type when the result is <see langword="true"/>.</param>
    /// <param name="diagnostic">The static error when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the text is exactly one sequence type of the built-in types.</returns>
    internal static bool TryCreate(
        string text,
        XPathStaticContext context,
        out SequenceTypeCheck check,
        out XPathDiagnostic diagnostic
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(context);

        check = null!;
        // The type is the right operand of instance of; anything that is not exactly one sequence type changes the shape of the tree.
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
            check = new SequenceTypeCheck(
                SequenceTypeMatcher.Create(syntax, context),
                XPathParameterType.FromSequenceType(syntax, context)
            );
            return true;
        }
        catch (XPathException exception)
        {
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    /// <summary>Converts a value by the function conversion rules and checks it against the type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="converted">The converted value when the result is <see langword="true"/>.</param>
    /// <param name="context">The context that holds the calls of the run, for the initial values and constraints of a labeled record type.</param>
    /// <returns><see langword="true"/> when the value matches the type after the conversion.</returns>
    internal bool TryConvert(in XdmSequence value, out XdmSequence converted, XPathEvaluationContext context)
    {
        converted = value;
        try
        {
            converted = FunctionConversion.Convert(
                in value,
                _conversion,
                UntypedAnnotationSource.Instance,
                context: context
            );
        }
        catch (XPathException)
        {
            return false;
        }

        return _matcher.Matches(in converted);
    }
}
