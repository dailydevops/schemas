namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;

/// <summary>
/// Builds the constructor functions of a labeled record type (XSLT 4.0 draft, "Constructor Functions for Record Types"): the name of the
/// record type, one parameter for each non-fixed field in order, and the record type as the result. A parameter of a field that has an
/// initial value may be left out, so one function is built for each number of arguments from the last field without an initial value to all
/// of them, as the function table has no optional parameters. The body is the map constructor of the arguments only; the result type is the
/// record type, so the coercion of the XPath package gives the map its label, applies the initial values of the fields that were left out,
/// the values of the fixed fields, and the integrity constraints (XPDY0157), as it does for any other map that is coerced to the type.
/// </summary>
/// <remarks>
/// A positional call leaves fields out only at the end; a call with keyword arguments is rewritten by the XPath package to a coercion of the
/// map of the supplied fields, so it can skip any field that has an initial value and does not call these functions.
/// </remarks>
internal static class XsltRecordConstructors
{
    /// <summary>Gets the numbers of arguments with which the constructor of a record type can be called.</summary>
    /// <param name="record">The merged record.</param>
    /// <returns>The arities, in ascending order.</returns>
    internal static IEnumerable<int> Arities(XsltRecordInfo record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var parameters = Parameters(record);
        var required = Required(parameters);
        var arities = new List<int>(parameters.Count - required + 1);
        for (var arity = required; arity <= parameters.Count; arity++)
        {
            arities.Add(arity);
        }

        return arities;
    }

    private static List<XsltRecordField> Parameters(XsltRecordInfo record)
    {
        var parameters = new List<XsltRecordField>(record.Fields.Count);
        foreach (var field in record.Fields)
        {
            if (!field.IsFixed)
            {
                parameters.Add(field);
            }
        }

        return parameters;
    }

    private static int Required(List<XsltRecordField> parameters)
    {
        var required = 0;
        for (var i = 0; i < parameters.Count; i++)
        {
            if (!parameters[i].HasInitialValue)
            {
                required = i + 1;
            }
        }

        return required;
    }

    /// <summary>Builds and compiles the constructors; every problem is reported through the context.</summary>
    /// <param name="context">The compile context of the declaration.</param>
    /// <param name="declaration">The declaration.</param>
    /// <param name="record">The merged record.</param>
    /// <param name="constructors">The functions when the result is <see langword="true"/>, none for <c>constructor="no"</c>.</param>
    /// <returns><see langword="true"/> when every function compiled.</returns>
    internal static bool TryBuild(
        XsltCompileContext context,
        XsltRecordTypeDeclaration declaration,
        XsltRecordInfo record,
        out IReadOnlyList<XsltFunctionComponent> constructors
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(record);

        constructors = [];
        if (!declaration.HasConstructor)
        {
            return true;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var parameters = Parameters(record);
        var required = Required(parameters);
        if (
            !XsltSequenceType.TryParse(
                declaration.WrittenName,
                XsltRecordExpression.StaticsOf(context.Element),
                out var result,
                out var diagnostic
            )
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The record type '{declaration.WrittenName}' is not valid as the result of its constructor: {diagnostic.Message}",
                context.Element,
                diagnostic.Code
            );
            return false;
        }

        var location = XsltElementResolver.LocationOf(context.Element, null);
        var components = new List<XsltFunctionComponent>();
        var ok = true;
        for (var arity = required; arity <= parameters.Count; arity++)
        {
            var names = new List<string>(context.Scope.VariableNames);
            var slotBase = names.Count;
            var slots = new List<XsltFunctionParameter>();
            for (var i = 0; i < arity; i++)
            {
                var field = parameters[i];
                if (
                    !XsltSequenceType.TryParse(
                        field.EffectiveType,
                        XsltRecordExpression.StaticsOf(field.TypeElement),
                        out var type,
                        out var found
                    )
                )
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ExpressionInvalid,
                        $"The type '{field.EffectiveType}' of the field '{field.Name}' is not valid: {found.Message}",
                        field.TypeElement,
                        found.Code
                    );
                    return false;
                }

                slots.Add(new XsltFunctionParameter(field.Name, names.Count, type, location));
                names.Add(field.Name);
            }

            var scope = new QueryStaticScope(
                context.Scope.Namespaces,
                names,
                context.Scope.BaseUri,
                context.Scope.Edition,
                context.Scope.DeclaredType,
                context.Scope.DefaultElementNamespace,
                context.Scope.DefaultCollation
            );
            if (
                !binding.TryCompile(
                    Expression(parameters.GetRange(0, arity)),
                    QueryExpressionKind.Value,
                    scope,
                    out var value,
                    out var invalid
                )
            )
            {
                context.Problems.Add(in invalid);
                ok = false;
                continue;
            }

            var body = new XsltBodyExecutable([new XsltSelectExecutable(value, null, location)]);
            var schemaSlots = new List<int>();
            foreach (var slot in body.ReferencedSlots)
            {
                if (slot < slotBase)
                {
                    schemaSlots.Add(slot);
                }
            }

            components.Add(
                new XsltFunctionComponent(
                    declaration.Name,
                    declaration.WrittenName,
                    slots,
                    result,
                    body,
                    slotBase,
                    names.Count - slotBase,
                    schemaSlots.ToArray(),
                    true,
                    location
                )
            );
        }

        constructors = components;
        return ok;
    }

    // map{'a': $a, 'b': $b}: the arguments only; the label, the initial values, and the constraints come from the coercion to the result type.
    private static string Expression(List<XsltRecordField> given)
    {
        var text = new StringBuilder("map{");
        for (var i = 0; i < given.Count; i++)
        {
            if (i > 0)
            {
                _ = text.Append(", ");
            }

            _ = text.Append('\'').Append(given[i].Name).Append("': $").Append(given[i].Name);
        }

        return text.Append('}').ToString();
    }
}
