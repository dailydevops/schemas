namespace NetEvolve.Schemas.XPath.Functions.Csv;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Builds the <c>parsed-csv-structure-record</c> of a table (Functions and Operators 4.0).</summary>
internal static class CsvRecord
{
    internal static XdmSequence Create(CsvTable table)
    {
        var names = new XdmItem[table.Columns.Length];
        var index = XdmMap.Empty;
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = XdmItem.FromString(table.Columns[i]);

            // The first occurrence of a name that is not empty wins.
            if (table.Columns[i].Length > 0 && !index.TryGet(names[i], out _))
            {
                index = index.Put(names[i], XdmSequence.Create(XdmItem.FromInteger(i + 1)));
            }
        }

        var rows = new XdmItem[table.Rows.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            var row = table.Rows[i];
            var members = new XdmSequence[row.Length];
            for (var j = 0; j < row.Length; j++)
            {
                members[j] = XdmSequence.Create(XdmItem.FromString(row[j]));
            }

            rows[i] = XdmItem.FromFunction(XdmArray.Create(members));
        }

        return XdmMap
            .Empty.Put(XdmItem.FromString("columns"), XdmSequence.Create(names))
            .Put(XdmItem.FromString("column-index"), XdmSequence.Create(XdmItem.FromFunction(index)))
            .Put(XdmItem.FromString("rows"), XdmSequence.Create(rows))
            .Put(XdmItem.FromString("get"), XdmSequence.Create(XdmItem.FromFunction(new GetFunction(table, index))))
            .WithLabel(BuiltInRecordTypes.Get("parsed-csv-structure-record"))
            .ToSequence();
    }

    // fn($r as xs:integer, $c as (xs:integer | xs:string)) as xs:string
    private sealed class GetFunction(CsvTable table, XdmMap index)
        : XdmFunction(
            null,
            new FunctionSignature(
                [DeclaredResultTypes.Bind("xs:integer"), DeclaredResultTypes.Bind("(xs:integer | xs:string)")],
                DeclaredResultTypes.Bind("xs:string")
            )
        )
    {
        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            var row = Argument(context, arguments, 0);
            var column = Argument(context, arguments, 1);
            if (!column.TryGetInteger(out var position))
            {
                position =
                    index.TryGet(column, out var found) && found[0].TryGetInteger(out var named)
                        ? named
                        : throw CsvErrors.UnknownColumn();
            }

            var value = string.Empty;
            if (row.TryGetInteger(out var number) && number >= 1 && number <= table.Rows.Count)
            {
                var fields = table.Rows[(int)number - 1];
                if (position >= 1 && position <= fields.Length)
                {
                    value = fields[position - 1];
                }
            }

            return XdmSequence.Create(XdmItem.FromString(value));
        }

        private XdmItem Argument(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments, int at) =>
            FunctionConversion.Convert(
                in arguments[at],
                Signature.Parameter(at).Conversion,
                context.Annotations,
                context.Limits,
                context
            )[0];
    }
}
