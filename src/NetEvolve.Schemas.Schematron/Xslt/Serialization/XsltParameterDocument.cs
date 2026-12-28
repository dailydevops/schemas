namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>parameter-document</c> attribute of <c>xsl:output</c> (XSLT 3.0 section 26.1, #2768): the value is a URI reference that is
/// resolved against the module that holds the declaration and loaded through the resource resolver of the run, which denies every
/// resource until the host configures one. The document is an <c>output:serialization-parameters</c> element (XSLT and XQuery
/// Serialization 3.1, section 3.2); its parameters are read into the same map as the attributes of the declaration.
/// </summary>
/// <remarks>
/// A document that cannot be retrieved or parsed, that is not an <c>output:serialization-parameters</c> element, or that has an invalid
/// parameter is the error SEPM0017. Only the parameters that the output definitions carry are read; the others are ignored.
/// </remarks>
internal static class XsltParameterDocument
{
    /// <summary>The error code of a parameter document that cannot be loaded or is invalid.</summary>
    internal const string Constraint = "SEPM0017";

    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    /// <summary>Loads and reads a parameter document; a failure is reported to <paramref name="problems"/> as SEPM0017.</summary>
    /// <param name="declaration">The <c>xsl:output</c> declaration that holds the attribute.</param>
    /// <param name="href">The value of <c>parameter-document</c>.</param>
    /// <param name="loader">The loader of the run, or <see langword="null"/> for none.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <param name="parameters">The parameters when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the document was read.</returns>
    internal static bool TryRead(
        XsltModuleDeclaration declaration,
        string href,
        IModuleLoader? loader,
        IProblemSink problems,
        CancellationToken cancellationToken,
        out XdmMap parameters
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        parameters = XdmMap.Empty;
        if (loader is null)
        {
            return Fail(
                problems,
                declaration,
                $"The parameter-document '{href}' cannot be loaded: no resource resolver."
            );
        }

        var location = XsltElementResolver.LocationOf(declaration.Element, declaration.SystemId);
        var reference = new ModuleReference(ModuleKind.XsltInclude, href.Trim(), declaration.SystemId, location);
        if (!loader.TryLoad(in reference, cancellationToken, out var loaded, out var problem))
        {
            return Fail(problems, declaration, $"The parameter-document '{href}' cannot be loaded: {problem.Message}");
        }

        var root = loaded.Root.Node;
        root = root.Kind == XmlNodeKind.Element ? root : root.FirstChild;
        while (!root.IsEmpty && root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        if (root.IsEmpty || !IsOutput(root, "serialization-parameters"))
        {
            return Fail(
                problems,
                declaration,
                $"The parameter-document '{href}' is not an output:serialization-parameters element."
            );
        }

        try
        {
            parameters = Read(new XPathNode(root));
            // The serializer reads the map like the second argument of fn:serialize: a value it rejects is invalid here as well.
            _ = SerializationParameters.Read(parameters.ToSequence());
            return true;
        }
        catch (XPathException failure)
        {
            parameters = XdmMap.Empty;
            return Fail(problems, declaration, $"The parameter-document '{href}' is invalid: {failure.Message}");
        }
    }

    private static XdmMap Read(XPathNode root)
    {
        var map = XdmMap.Empty;
        for (var child = root.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element || !IsOutput(child, null))
            {
                continue;
            }

            var element = new XPathNode(child);
            var name = child.Tree!.Names.GetString(child.Name.Local);
            if (name == "use-character-maps")
            {
                map = map.Put(XdmItem.FromString(name), ReadCharacters(child).ToSequence());
                continue;
            }

            if (
                name
                is not (
                    "method"
                    or "indent"
                    or "omit-xml-declaration"
                    or "item-separator"
                    or "version"
                    or "standalone"
                    or "doctype-public"
                    or "doctype-system"
                    or "cdata-section-elements"
                    or "suppress-indentation"
                )
            )
            {
                continue;
            }

            if (!XsltElementReader.TryGetAttribute(element, "value", out var value))
            {
                throw new XPathException(Constraint, $"The element output:{name} has no value attribute.", null);
            }

            map = name switch
            {
                "indent" or "omit-xml-declaration" => Put(map, name, XdmItem.FromBoolean(ParseBoolean(name, value))),
                "cdata-section-elements" or "suppress-indentation" => PutNames(map, name, element, value),
                "item-separator" => Put(map, name, XdmItem.FromString(value)),
                _ => Put(map, name, XdmItem.FromString(value.Trim())),
            };
        }

        return map;
    }

    private static bool ParseBoolean(string name, string value) =>
        value.Trim() switch
        {
            "yes" or "true" or "1" => true,
            "no" or "false" or "0" => false,
            _ => throw new XPathException(Constraint, $"The value '{value}' of output:{name} is not a boolean.", null),
        };

    private static XdmMap PutNames(XdmMap map, string name, XPathNode element, string value)
    {
        var names = new List<XdmItem>();
        XsltOutputDefinitions.AddNames(names, element, value);
        return names.Count == 0 ? map : map.Put(XdmItem.FromString(name), XdmSequence.FromOwnedArray(names.ToArray()));
    }

    // <output:use-character-maps><output:character-map character="x" map-string="y"/></output:use-character-maps>
    private static XdmMap ReadCharacters(XmlNode element)
    {
        var characters = XdmMap.Empty;
        for (var entry = element.FirstChild; !entry.IsEmpty; entry = entry.NextSibling)
        {
            if (entry.Kind != XmlNodeKind.Element || !IsOutput(entry, "character-map"))
            {
                continue;
            }

            var node = new XPathNode(entry);
            if (
                XsltElementReader.TryGetAttribute(node, "character", out var character)
                && XsltElementReader.TryGetAttribute(node, "map-string", out var replacement)
            )
            {
                characters = characters.Put(
                    XdmItem.FromString(character),
                    XdmSequence.Create(XdmItem.FromString(replacement))
                );
            }
        }

        return characters;
    }

    private static XdmMap Put(XdmMap map, string key, XdmItem value) =>
        map.Put(XdmItem.FromString(key), XdmSequence.Create(value));

    private static bool IsOutput(XmlNode node, string? local)
    {
        if (node.Kind != XmlNodeKind.Element || node.Name.NamespaceUri.IsEmpty)
        {
            return false;
        }

        var names = node.Tree!.Names;
        return string.Equals(names.GetString(node.Name.NamespaceUri), OutputNamespace, StringComparison.Ordinal)
            && (local is null || string.Equals(names.GetString(node.Name.Local), local, StringComparison.Ordinal));
    }

    private static bool Fail(IProblemSink problems, XsltModuleDeclaration declaration, string message)
    {
        XsltProblems.Report(
            problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"{message} ({Constraint}).",
            declaration.Element,
            Constraint
        );
        return false;
    }
}
