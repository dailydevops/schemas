namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Merges the fields of the record types of a stylesheet along <c>extends</c> and creates the nominal <see cref="LabeledRecordType"/> of every
/// declaration that is in effect (XSLT 4.0 draft, "Extending Record Types"). The static error XTSE4055 is reported when the base is not a
/// record type, when a record type extends itself, directly or indirectly, when a field is redeclared that is not fixed in both, and, once
/// the names of the types resolve, when the type of a redeclared field is not a subtype of the type of the base field.
/// </summary>
internal static class XsltRecordResolver
{
    private const string BaseConstraint = "XTSE4055";

    /// <summary>Resolves the record types that are in effect.</summary>
    /// <param name="winners">The declaration of each name that is in effect.</param>
    /// <param name="records">Receives the merged record of each valid declaration, by its element.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <returns><see langword="true"/> when every record type resolved.</returns>
    internal static bool TryResolve(
        Dictionary<XPathQName, (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)> winners,
        Dictionary<XPathNode, XsltRecordInfo> records,
        IProblemSink problems
    )
    {
        ArgumentNullException.ThrowIfNull(winners);
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(problems);

        var failed = new HashSet<XPathNode>();
        var ok = true;
        foreach (var pair in winners)
        {
            if (pair.Value.Declaration.Record is not null)
            {
                ok &= Resolve(pair.Value, winners, records, failed, [], problems) is not null;
            }
        }

        return ok;
    }

    /// <summary>Compiles every initial value and constraint, now that the names of the stylesheet resolve, and checks the redeclared fields.</summary>
    /// <param name="records">The resolved records.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <returns><see langword="true"/> when there is no static error.</returns>
    internal static bool Check(Dictionary<XPathNode, XsltRecordInfo> records, IProblemSink problems)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(problems);

        var ok = true;
        foreach (var info in records.Values)
        {
            foreach (var expression in info.Expressions)
            {
                if (!expression.TryCompile(out var diagnostic))
                {
                    problems.Add(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.ExpressionInvalid,
                            $"The {expression.Description} of the record type '{info.Declaration.Name}' is not valid: {diagnostic.Message} ({diagnostic.QName.LocalName}). "
                                + "It sees the XPath 4.0 core functions and the types of the stylesheet; stylesheet variables, parameters, and functions are not available there yet.",
                            XsltElementResolver.LocationOf(expression.Element, null),
                            diagnostic.QName.LocalName
                        )
                    );
                    ok = false;
                }
            }

            foreach (var (own, inherited) in info.Redeclarations)
            {
                if (own.TypeText is not null && !IsSubtype(own, inherited, out var message))
                {
                    problems.Add(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.AttributeInvalid,
                            $"The record type '{info.Declaration.Name}' redeclares the field '{own.Name}'{message} ({BaseConstraint}).",
                            XsltElementResolver.LocationOf(own.Element, null),
                            BaseConstraint
                        )
                    );
                    ok = false;
                }
            }
        }

        return ok;
    }

    private static bool IsSubtype(XsltRecordField own, XsltRecordField inherited, out string message)
    {
        message = " with a type that is not a subtype of the type of the base field";
        if (
            !XsltRecordTypeInstruction.TryParseType(own.TypeText, out var ownSyntax, out _)
            || !XsltRecordTypeInstruction.TryParseType(inherited.TypeText, out var baseSyntax, out _)
        )
        {
            message = " with a type that is not valid";
            return false;
        }

        try
        {
            var derived = ownSyntax is null
                ? SequenceTypeInfo.AnyItems
                : SequenceTypeInfo.Bind(ownSyntax, XsltRecordExpression.StaticsOf(own.TypeElement));
            var original = baseSyntax is null
                ? SequenceTypeInfo.AnyItems
                : SequenceTypeInfo.Bind(baseSyntax, XsltRecordExpression.StaticsOf(inherited.TypeElement));
            return derived.IsSubtypeOf(original);
        }
        catch (XPathException exception)
        {
            message = $" with a type that is not valid: {exception.Diagnostic.Message}";
            return false;
        }
    }

    private static XsltRecordInfo? Resolve(
        (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration) entry,
        Dictionary<XPathQName, (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)> winners,
        Dictionary<XPathNode, XsltRecordInfo> records,
        HashSet<XPathNode> failed,
        HashSet<XPathNode> visiting,
        IProblemSink problems
    )
    {
        var element = entry.Placement.Element;
        if (records.TryGetValue(element, out var known))
        {
            return known;
        }

        if (failed.Contains(element))
        {
            return null;
        }

        var record = entry.Declaration.Record!;
        _ = visiting.Add(element);
        var fields = new List<XsltRecordField>();
        var typed = new List<LabeledRecordField>();
        var redeclared = new List<(XsltRecordField Own, XsltRecordField Base)>();
        LabeledRecordType? baseType = null;
        string? error = null;
        if (record.Extends is { } baseName)
        {
            if (!winners.TryGetValue(baseName, out var baseEntry) || baseEntry.Declaration.Record is null)
            {
                error = $"The record type '{record.Name}' extends '{baseName}', which is not a record type";
            }
            else if (visiting.Contains(baseEntry.Placement.Element))
            {
                error = $"The record type '{record.Name}' extends itself, directly or indirectly";
            }
            else if (Resolve(baseEntry, winners, records, failed, visiting, problems) is { } baseInfo)
            {
                baseType = baseInfo.Type;
                fields.AddRange(baseInfo.Fields);
                typed.AddRange(baseInfo.Type.Fields);
            }
            else
            {
                // The base reported its own problem.
                _ = failed.Add(element);
                _ = visiting.Remove(element);
                return null;
            }
        }

        var expressions = new List<XsltRecordExpression>();
        if (error is null)
        {
            error = Merge(record, fields, typed, redeclared, expressions);
        }

        _ = visiting.Remove(element);
        if (error is not null)
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"{error} ({BaseConstraint}).",
                    XsltElementResolver.LocationOf(element, entry.Placement.SystemId),
                    BaseConstraint
                )
            );
            _ = failed.Add(element);
            return null;
        }

        Func<NetEvolve.Schemas.XPath.Xdm.Maps.XdmMap, bool>? constraint = null;
        if (record.Where is { } where)
        {
            var expression = new XsltRecordExpression(element, where, "where constraint");
            expressions.Add(expression);
            constraint = expression.Holds;
        }

        var type = new LabeledRecordType(
            record.Name,
            baseType,
            typed,
            () => XsltRecordExpression.StaticsOf(element),
            constraint
        );
        var info = new XsltRecordInfo(record, fields, type, expressions, redeclared);
        records.Add(element, info);
        return info;
    }

    private static string? Merge(
        XsltRecordTypeDeclaration record,
        List<XsltRecordField> fields,
        List<LabeledRecordField> typed,
        List<(XsltRecordField Own, XsltRecordField Base)> redeclared,
        List<XsltRecordExpression> expressions
    )
    {
        foreach (var own in record.Fields)
        {
            var index = IndexOf(fields, own.Name);
            if (index < 0)
            {
                fields.Add(own);
                typed.Add(ToLabeled(own, expressions));
                continue;
            }

            var inherited = fields[index];
            if (!inherited.IsFixed || !own.IsFixed)
            {
                return $"The record type '{record.Name}' redeclares the field '{own.Name}', which is not fixed in both the base and the derived record type";
            }

            // The redeclaration takes the place of the base field and inherits its type when it has none.
            var merged = new XsltRecordField(
                own.Name,
                own.TypeText ?? inherited.TypeText,
                true,
                own.Select,
                own.Element,
                own.TypeText is null ? inherited.TypeElement : own.Element
            );
            fields[index] = merged;
            typed[index] = ToLabeled(merged, expressions);
            redeclared.Add((merged, inherited));
        }

        return null;
    }

    private static int IndexOf(List<XsltRecordField> fields, string name)
    {
        for (var i = 0; i < fields.Count; i++)
        {
            if (string.Equals(fields[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static LabeledRecordField ToLabeled(XsltRecordField field, List<XsltRecordExpression> expressions)
    {
        _ = XsltRecordTypeInstruction.TryParseType(field.TypeText, out var syntax, out _);
        Func<NetEvolve.Schemas.XPath.Xdm.Values.XdmSequence>? initializer = null;
        if (field.Select is { } select)
        {
            var expression = new XsltRecordExpression(
                field.Element,
                select,
                $"initial value of the field '{field.Name}'"
            );
            expressions.Add(expression);
            initializer = expression.Evaluate;
        }

        var typeElement = field.TypeElement;
        return new LabeledRecordField(field.Name, syntax, field.IsFixed, initializer, () =>
            XsltRecordExpression.StaticsOf(typeElement)
        );
    }
}
