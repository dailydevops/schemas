namespace NetEvolve.Schemas.Schematron.Xslt.Embedding;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Builds the document node of a <see langword="let"/> with element content from the content as the parser kept it. The nodes go through
/// the content writer of the construction folder, which writes the start tag of an element once its attributes are known and runs the
/// namespace fixup (XSLT 2.0 section 5.7.3), so no second tree builder or fixup exists.
/// </summary>
internal static class LetContentTree
{
    /// <summary>Builds the tree.</summary>
    /// <param name="names">The name table of the temporary trees of the run.</param>
    /// <param name="content">The content of the <see langword="let"/>.</param>
    /// <param name="document">The document node when the result is <see langword="true"/>.</param>
    /// <param name="problem">The problem, without a location, when the result is <see langword="false"/>.</param>
    /// <param name="baseUri">The base URI of the tree, <see langword="null"/> or a relative URI for none (#1499).</param>
    /// <returns><see langword="false"/> when a name could not be interned or a node was not allowed.</returns>
    internal static bool TryBuild(
        XmlNameTable names,
        IReadOnlyList<SchematronNode> content,
        out XdmItem document,
        out SchematronProblem problem,
        string? baseUri = null
    )
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(content);

        using var sink = new TreeContentSink(names, UriReference.AbsoluteOrNull(baseUri));
        var pass = new Pass(sink);
        var writer = ContentWriter.ForDocument(sink, sink.Content);
        pass.Write(content, writer, false);
        pass.Note(writer);
        if (pass.Problem is { } found)
        {
            document = default;
            problem = found;
            return false;
        }

        document = sink.Document;
        problem = default;
        return true;
    }

    // The key of an attribute is its expanded name in Clark form: "{uri}local", or "local" without a namespace.
    private static void SplitName(string key, out string uri, out string local)
    {
        var end = key.Length > 0 && key[0] == '{' ? key.AsSpan().IndexOf('}') : -1;
        uri = end < 0 ? string.Empty : key.Substring(1, end - 1);
        local = end < 0 ? key : key.Substring(end + 1);
    }

    // One build: the first problem of any writer ends it, and nothing after it is written.
    private sealed class Pass
    {
        private readonly ISequenceSink _owner;

        internal Pass(ISequenceSink owner) => _owner = owner;

        internal SchematronProblem? Problem { get; private set; }

        internal void Note(ContentWriter writer) => Problem ??= writer.Problem;

        // White space text is formatting, except as a child of xsl:text, where it is content (XSLT 2.0 section 4.3).
        internal void Write(IReadOnlyList<SchematronNode> children, ContentWriter writer, bool keepWhitespace)
        {
            for (var i = 0; i < children.Count && Problem is null; i++)
            {
                switch (children[i])
                {
                    case SchematronText text:
                        if (keepWhitespace || !XsltElementReader.IsWhitespace(text.Text))
                        {
                            writer.Text(text.Text.AsSpan());
                        }

                        break;
                    case SchematronForeignElement element:
                        WriteElement(element, writer);
                        break;
                }

                Note(writer);
            }
        }

        private static bool IsXsltText(SchematronForeignElement element) =>
            string.Equals(element.NamespaceUri, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
            && string.Equals(element.LocalName, "text", StringComparison.Ordinal);

        private void WriteElement(SchematronForeignElement element, ContentWriter parent)
        {
            // Reading the content of the parent writes its start tag, which its attributes and namespaces are complete for.
            var target = parent.Content;
            Note(parent);
            if (Problem is not null)
            {
                return;
            }

            var writer = ContentWriter.ForElement(
                _owner,
                target,
                parent.ChildScope,
                element.Prefix,
                element.LocalName,
                element.NamespaceUri
            );
            foreach (var declaration in element.NamespaceDeclarations)
            {
                _ = writer.TryAddNamespace(declaration.Key, declaration.Value);
            }

            for (var i = 0; i < element.Attributes.Count; i++)
            {
                var attribute = element.Attributes[i];
                SplitName(attribute.Key, out var uri, out var local);
                var prefix = element.AttributePrefixes is { } prefixes && uri.Length > 0 ? prefixes[i] : string.Empty;
                _ = writer.TryAddAttribute(prefix, local, uri, attribute.Value);
            }

            Write(element.Children, writer, IsXsltText(element));
            writer.Finish();
            Note(writer);
        }
    }
}
