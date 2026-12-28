namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An initial value (<see langword="select"/> or the sequence constructor of <c>xsl:field</c>) or an integrity constraint
/// (<see langword="where"/>) of a labeled record type. It compiles in the scope of the stylesheet, so it sees the global variables,
/// parameters, and functions, into a function without parameters. The XPath package calls it wherever a record is made, by the
/// constructor function, coercion, cast, or <c>but with</c>, and passes its evaluation context, whose host state holds the calls of
/// the run. The initial value has no focus, and the constraint has the candidate record as its context item.
/// </summary>
internal sealed class XsltRecordExpression
{
    private readonly string? _text;
    private XsltFunctionComponent? _component;

    internal XsltRecordExpression(XPathNode element, string? text, string description)
    {
        ArgumentNullException.ThrowIfNull(description);

        Element = element;
        _text = text;
        Description = description;
    }

    /// <summary>Gets the text for messages, for example <c>the initial value of the field 'r'</c>.</summary>
    internal string Description { get; }

    /// <summary>Gets the element that holds the expression: the text of an attribute of it, or its content when there is no text.</summary>
    internal XPathNode Element { get; }

    /// <summary>Gets the static context of an element for the types of a record type: XPath 4.0 with the namespaces and named types of the module.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The static context.</returns>
    internal static XPathStaticContext StaticsOf(XPathNode element) =>
        XsltElementReader.StaticContext(element).ToBuilder().WithVersion(XPathVersion.V40).Build();

    /// <summary>Compiles the expression; a problem is reported through the context.</summary>
    /// <param name="context">The compile context of the record type that wrote the expression.</param>
    /// <param name="recordName">The name of the record type, for messages.</param>
    /// <param name="constraint"><see langword="true"/> for <see langword="where"/>, which is an effective boolean value.</param>
    /// <param name="slotEnd">Receives the first slot above the local variables of a sequence constructor, else zero.</param>
    /// <returns><see langword="true"/> when the expression compiled.</returns>
    internal bool TryCompile(XsltCompileContext context, string recordName, bool constraint, out int slotEnd)
    {
        ArgumentNullException.ThrowIfNull(context);

        slotEnd = 0;
        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var location = XsltElementResolver.LocationOf(Element, null);
        var scope = ScopeOf(context);
        var slotBase = scope.VariableNames.Count;
        var names = new List<string>(scope.VariableNames);
        XsltBodyExecutable body;
        if (_text is null)
        {
            if (!XsltSequenceConstructor.TryCompile(context, Element.Node.FirstChild, names, out body))
            {
                return false;
            }

            slotEnd = names.Count;
        }
        else if (
            !binding.TryCompile(
                constraint ? $"boolean(({_text}))" : _text,
                QueryExpressionKind.Value,
                scope,
                out var value,
                out var problem
            )
        )
        {
            context.Problems.Add(
                new SchematronProblem(
                    problem.Code,
                    $"The {Description} of the record type '{recordName}' is not valid: {problem.Message}",
                    location,
                    problem.Constraint
                )
            );
            return false;
        }
        else
        {
            body = new XsltBodyExecutable([new XsltSelectExecutable(value, null, location)]);
        }

        var slots = new List<int>();
        foreach (var slot in body.ReferencedSlots)
        {
            if (slot < slotBase)
            {
                slots.Add(slot);
            }
        }

        _component = new XsltFunctionComponent(
            default,
            Description,
            [],
            null,
            body,
            slotBase,
            names.Count - slotBase,
            slots.ToArray(),
            true,
            location
        )
        {
            Owner = context.Owner,
        };
        return true;
    }

    /// <summary>Evaluates the initial value of a field, with no focus.</summary>
    /// <param name="context">The evaluation context of the coercion or cast.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error, or the context holds no calls of a run.</exception>
    internal XdmSequence Evaluate(XPathEvaluationContext? context) => Call(context, null);

    /// <summary>Evaluates the constraint with a record as the context item.</summary>
    /// <param name="candidate">The candidate record.</param>
    /// <param name="context">The evaluation context of the coercion or cast.</param>
    /// <returns>The effective boolean value.</returns>
    /// <exception cref="XPathException">The evaluation raises a dynamic error, or the context holds no calls of a run.</exception>
    internal bool Holds(XdmMap candidate, XPathEvaluationContext? context)
    {
        var item = XdmItem.FromFunction(candidate);
        var result = Call(context, QueryFocus.ForItem(in item, 1, 1));
        return result.Count == 1 && result[0].TryGetBoolean(out var holds) && holds;
    }

    private XdmSequence Call(XPathEvaluationContext? context, QueryFocus? focus)
    {
        if (context?.Host.HostState is not XsltFunctionHost host || _component is null)
        {
            throw Error("XPST0017", $"The {Description} is not available in this evaluation.");
        }

        if (host.Caller.TryCall(_component, [], out var result, bodyFocus: focus) == QueryStatus.Ok)
        {
            return result;
        }

        var problem = host.Caller.GetProblem();
        host.Run.FailWith(in problem);
        throw Error("FOER0000", problem.Message);
    }

    private static XPathException Error(string code, string message) =>
        new(new XPathDiagnostic(new XPathErrorCode(code), XPathErrorKind.Dynamic, message, -1, 0));

    // The namespaces of the element of the expression, which can add to those of the record type (xsl:field).
    private QueryStaticScope ScopeOf(XsltCompileContext context)
    {
        var outer = context.Scope;
        if (Element.Equals(context.Element) || XsltFixedNamespaces.Of(Element) is not null)
        {
            return outer;
        }

        var names = Element.Tree!.Names;
        var namespaces = new List<SchematronNamespace>(outer.Namespaces);
        for (var ns = Element.Node.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            var prefix = ns.Name.Local.IsEmpty ? string.Empty : names.GetString(ns.Name.Local);
            if (prefix.Length == 0 || string.Equals(prefix, "xml", StringComparison.Ordinal))
            {
                continue;
            }

            _ = namespaces.RemoveAll(n => string.Equals(n.Prefix, prefix, StringComparison.Ordinal));
            namespaces.Add(
                new SchematronNamespace(XsltElementResolver.LocationOf(Element, null), prefix, ns.StringValue)
            );
        }

        return outer.WithNamespaces(namespaces);
    }
}
