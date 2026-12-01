namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Scapval;

using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;

/// <summary>
/// Applies the edit operations of a SCAPVal decima unit-test template to its base document.
/// </summary>
/// <remarks>
/// Supports <c>delete</c>, <c>insert-child</c>, <c>replace</c>, <c>modify-attribute</c>, <c>insert-sibling</c> (after the match, before with <c>before="true"</c>) and <c>add-attribute</c>; any other operation throws <see cref="NotSupportedException"/>. The selecting XPath
/// expressions are XPath 1.0 plus the <c>*:name</c> wildcard-prefix test of XPath 2.0, which is rewritten to a <c>local-name()</c> test.
/// </remarks>
internal static partial class ScapvalTemplate
{
    /// <summary>The operations this interpreter applies.</summary>
    public static readonly IReadOnlyCollection<string> SupportedOperations =
    [
        "delete",
        "insert-child",
        "replace",
        "modify-attribute",
        "insert-sibling",
        "add-attribute",
    ];

    /// <summary>Applies the operations of a template element to a document.</summary>
    /// <param name="document">The base document, edited in place.</param>
    /// <param name="template">The template element holding the operations.</param>
    public static void Apply(XDocument document, XElement template)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(template);

        var namespaces = new XmlNamespaceManager(new NameTable());
        foreach (var attribute in template.Attributes().Where(a => a.IsNamespaceDeclaration))
        {
            namespaces.AddNamespace(
                attribute.Name.Namespace == XNamespace.None ? string.Empty : attribute.Name.LocalName,
                attribute.Value
            );
        }

        foreach (var operation in template.Elements())
        {
            var matches = (
                (IEnumerable<object>)document.XPathEvaluate(Rewrite(operation.Attribute("xpath")?.Value), namespaces)
            ).ToList();
            switch (operation.Name.LocalName)
            {
                case "delete":
                    foreach (var match in matches)
                    {
                        switch (match)
                        {
                            case XAttribute attribute:
                                attribute.Remove();
                                break;
                            case XNode node:
                                node.Remove();
                                break;
                        }
                    }

                    break;
                case "insert-child":
                    foreach (var parent in matches.OfType<XElement>())
                    {
                        parent.Add(operation.Nodes().Select(n => n is XElement e ? new XElement(e) : n));
                    }

                    break;
                case "replace":
                    foreach (var node in matches.OfType<XNode>())
                    {
                        node.ReplaceWith(operation.Nodes().Select(n => n is XElement e ? new XElement(e) : n));
                    }

                    break;
                case "modify-attribute":
                    foreach (var attribute in matches.OfType<XAttribute>())
                    {
                        attribute.Value = (string?)operation.Attribute("value") ?? string.Empty;
                    }

                    break;
                case "insert-sibling":
                    var before = string.Equals(
                        (string?)operation.Attribute("before"),
                        "true",
                        StringComparison.Ordinal
                    );
                    foreach (var node in matches.OfType<XNode>())
                    {
                        var content = operation.Nodes().Select(n => n is XElement e ? new XElement(e) : n).ToList();
                        if (before)
                        {
                            node.AddBeforeSelf(content);
                        }
                        else
                        {
                            node.AddAfterSelf(content);
                        }
                    }

                    break;
                case "add-attribute":
                    foreach (var element in matches.OfType<XElement>())
                    {
                        element.SetAttributeValue(
                            XName.Get((string)operation.Attribute("name")!),
                            (string?)operation.Attribute("value") ?? string.Empty
                        );
                    }

                    break;
                default:
                    throw new NotSupportedException(
                        $"The template operation '{operation.Name.LocalName}' is not interpreted."
                    );
            }
        }
    }

    private static string Rewrite(string? xpath) =>
        WildcardPrefix()
            .Replace(
                xpath ?? throw new InvalidOperationException("An operation has no xpath."),
                "*[local-name() = '$1']"
            );

    [GeneratedRegex(@"\*:([A-Za-z_][\w.-]*)")]
    private static partial Regex WildcardPrefix();
}
