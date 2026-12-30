namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Linq;
using System.Text;
using System.Xml.Linq;

/// <summary>A canonical text of an XML fragment: attributes sorted by expanded name, namespace declarations dropped (names carry the namespace), adjacent text merged.</summary>
internal static class Xslt30CanonicalXml
{
    public static string Of(string fragment)
    {
        var wrapper = XElement.Parse($"<w>{fragment}</w>", LoadOptions.PreserveWhitespace);
        var builder = new StringBuilder();
        Append(builder, wrapper.Nodes());
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, System.Collections.Generic.IEnumerable<XNode> nodes)
    {
        var text = new StringBuilder();
        foreach (var node in nodes)
        {
            if (node is XText value)
            {
                _ = text.Append(value.Value);
                continue;
            }

            Flush(builder, text);
            switch (node)
            {
                case XElement element:
                    _ = builder.Append('<').Append(element.Name.ToString());
                    foreach (
                        var attribute in element
                            .Attributes()
                            .Where(a => !a.IsNamespaceDeclaration)
                            .OrderBy(a => a.Name.ToString(), System.StringComparer.Ordinal)
                    )
                    {
                        _ = builder
                            .Append(' ')
                            .Append(attribute.Name.ToString())
                            .Append("=\"")
                            .Append(attribute.Value)
                            .Append('"');
                    }

                    _ = builder.Append('>');
                    Append(builder, element.Nodes());
                    _ = builder.Append("</").Append(element.Name.ToString()).Append('>');
                    break;
                case XComment comment:
                    _ = builder.Append("<!--").Append(comment.Value).Append("-->");
                    break;
                case XProcessingInstruction instruction:
                    _ = builder
                        .Append("<?")
                        .Append(instruction.Target)
                        .Append(' ')
                        .Append(instruction.Data)
                        .Append("?>");
                    break;
            }
        }

        Flush(builder, text);
    }

    private static void Flush(StringBuilder builder, StringBuilder text)
    {
        if (text.Length > 0)
        {
            _ = builder.Append('"').Append(text).Append('"');
            _ = text.Clear();
        }
    }
}
