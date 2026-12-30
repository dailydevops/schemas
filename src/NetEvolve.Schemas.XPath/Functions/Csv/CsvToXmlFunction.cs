namespace NetEvolve.Schemas.XPath.Functions.Csv;

using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.Json;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:csv-to-xml($value as xs:string?, $options as map(*)? := {}) as document-node(fn:csv)?</c> (Functions and Operators 4.0).
/// </summary>
/// <remarks>Errors: those of <see cref="ParseCsvFunction"/>. Limitations: the result is untyped; a character that XML cannot hold becomes U+FFFD.</remarks>
internal sealed class CsvToXmlFunction : Delta4Function
{
    public CsvToXmlFunction()
        : base("csv-to-xml", 1, 2, [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)])
    { }

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The input or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = CsvOptions.Read(ref invocation);
        var argument = invocation.Arguments[0];
        if (!argument.IsEmpty)
        {
            _ = argument[0].TryGetString(out var text);
            var xml = Write(CsvTable.Parse(text!, options, invocation.Context));
            var tree = XmlDocumentLoader.LoadFromMemory(xml.AsMemory(), XmlReaderOptions.Default);
            invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree.Document)));
        }

        return XPathEvaluationStatus.Ok;
    }

    private static string Write(CsvTable table)
    {
        var xml = new StringBuilder("<csv xmlns=\"").Append(JsonXml.Namespace).Append("\">");
        var columns = table.Columns;
        var last = columns.Length;
        while (last > 0 && columns[last - 1].Length == 0)
        {
            last--;
        }

        if (last > 0)
        {
            _ = xml.Append("<columns>");
            for (var i = 0; i < last; i++)
            {
                _ = xml.Append("<column>");
                JsonXml.Escape(xml, columns[i], attribute: false);
                _ = xml.Append("</column>");
            }

            _ = xml.Append("</columns>");
        }

        _ = xml.Append("<rows>");
        foreach (var row in table.Rows)
        {
            _ = xml.Append("<row>");
            for (var i = 0; i < row.Length; i++)
            {
                _ = xml.Append("<field");
                if (i < columns.Length && columns[i].Length > 0)
                {
                    _ = xml.Append(" column=\"");
                    JsonXml.Escape(xml, columns[i], attribute: true);
                    _ = xml.Append('"');
                }

                _ = xml.Append('>');
                JsonXml.Escape(xml, row[i], attribute: false);
                _ = xml.Append("</field>");
            }

            _ = xml.Append("</row>");
        }

        return xml.Append("</rows></csv>").ToString();
    }
}
