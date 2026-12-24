namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Threading;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An initial value (<see langword="select"/> of <c>xsl:field</c>) or an integrity constraint (<see langword="where"/>) of a labeled record type. The XPath package
/// calls them wherever a record is made, by the constructor function, coercion, cast, or <c>but with</c>, and passes no frame of the
/// stylesheet; so the expression runs in an evaluation of its own, with the static context of its element (namespaces and the named types
/// of the stylesheet) and the XPath 4.0 core function library. The initial value has no focus, and the constraint has the candidate record
/// as its context item. A stylesheet variable, parameter, or function is not in scope; the build reports the use as a static error.
/// </summary>
internal sealed class XsltRecordExpression
{
    private readonly XPathNode _element;
    private readonly string _text;
    private readonly Lazy<(XPathExpression? Expression, XPathDiagnostic Diagnostic)> _compiled;

    internal XsltRecordExpression(XPathNode element, string text, string description)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(description);

        _element = element;
        _text = text;
        Description = description;
        _compiled = new(Compile, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Gets the text for messages, for example <c>the initial value of the field 'r'</c>.</summary>
    internal string Description { get; }

    /// <summary>Gets the element that holds the expression.</summary>
    internal XPathNode Element => _element;

    /// <summary>Gets the static context of an element for the types and expressions of a record type: XPath 4.0 with the namespaces and named types of the module.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The static context.</returns>
    internal static XPathStaticContext StaticsOf(XPathNode element) =>
        XsltElementReader.StaticContext(element).ToBuilder().WithVersion(XPathVersion.V40).Build();

    /// <summary>Compiles the expression once.</summary>
    /// <param name="diagnostic">The static error when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the expression compiles.</returns>
    internal bool TryCompile(out XPathDiagnostic diagnostic)
    {
        var (expression, found) = _compiled.Value;
        diagnostic = found;
        return expression is not null;
    }

    /// <summary>Evaluates the initial value of a field, with no focus.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error.</exception>
    internal XdmSequence Evaluate()
    {
        using var context = new XPathEvaluationContext();
        return Expression().Evaluate(context);
    }

    /// <summary>Evaluates the constraint with a record as the context item.</summary>
    /// <param name="candidate">The candidate record.</param>
    /// <returns>The effective boolean value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error.</exception>
    internal bool Holds(XdmMap candidate)
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromFunction(candidate));
        return Expression().EvaluateBoolean(context);
    }

    private XPathExpression Expression() =>
        _compiled.Value.Expression
        ?? throw new InvalidOperationException(
            $"The expression of {Description} did not compile; the build reports it."
        );

    private (XPathExpression? Expression, XPathDiagnostic Diagnostic) Compile()
    {
        var result = XPathExpression.TryCompile(
            _text.AsSpan(),
            _text,
            StaticsOf(_element),
            XPathEngine.AllSlots,
            out _
        );
        return (result.Expression, result.Diagnostic);
    }
}
