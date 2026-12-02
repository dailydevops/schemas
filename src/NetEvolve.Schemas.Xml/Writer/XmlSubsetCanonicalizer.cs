namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Canonicalizes a subset of a document: the document model plus an inclusion predicate stand for the node-set input of
/// Canonical XML 1.0/1.1 and Exclusive XML Canonicalization 1.0, next to the whole-document
/// <see cref="XmlWriterOptions.Canonicalization"/> of the <see cref="XmlWriter"/>.
/// </summary>
/// <remarks>
/// <para>
/// The predicate decides the membership of element, attribute, text, comment and processing instruction nodes. Namespace
/// nodes are not asked: an included element carries all of its in-scope namespace nodes, which are then rendered only where
/// the nearest included ancestor does not already have them. The predicate may also be asked about ancestors of the node
/// that is canonicalized.
/// </para>
/// <para>
/// For the inclusive methods an included element whose parent is omitted inherits the <c>xml:*</c> attributes of its
/// ancestors (<c>xml:lang</c> and <c>xml:space</c> only for Canonical XML 1.1, which also fixes up <c>xml:base</c> and never
/// inherits <c>xml:id</c>). Exclusive canonicalization inherits nothing. Output is UTF-8 without a byte order mark.
/// </para>
/// </remarks>
public static class XmlSubsetCanonicalizer
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private static readonly Regex UriParts = new(
        @"^(?:([^:/?#]+):)?(?://([^/?#]*))?([^?#]*)(?:\?([^#]*))?(?:#(.*))?$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline,
        TimeSpan.FromSeconds(1)
    );

    /// <summary>Writes the canonical form of the included nodes of the subtree of <paramref name="root"/>.</summary>
    /// <param name="root">The document or element whose subtree is the candidate node set.</param>
    /// <param name="isIncluded">Tells whether a node belongs to the node set.</param>
    /// <param name="method">The canonicalization method; <see cref="XmlCanonicalizationMethod.None"/> is not allowed.</param>
    /// <param name="output">The sink for the UTF-8 bytes.</param>
    /// <param name="inclusiveNamespacePrefixes">The prefixes (<c>#default</c> for the default namespace) that exclusive canonicalization treats as inclusive; only valid with an exclusive method.</param>
    /// <exception cref="ArgumentNullException"><paramref name="root"/> is empty, or <paramref name="isIncluded"/> or <paramref name="output"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="method"/> is <see cref="XmlCanonicalizationMethod.None"/> or not a defined value, or prefixes are given for a method that is not exclusive.</exception>
    public static void Canonicalize(
        XmlNode root,
        Func<XmlNode, bool> isIncluded,
        XmlCanonicalizationMethod method,
        IBufferWriter<byte> output,
        IReadOnlyCollection<string>? inclusiveNamespacePrefixes = null
    )
    {
        ArgumentNullException.ThrowIfNull(isIncluded);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(root.Tree, nameof(root));

        ArgumentOutOfRangeException.ThrowIfLessThan((int)method, (int)XmlCanonicalizationMethod.Xml10, nameof(method));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            (int)method,
            (int)XmlCanonicalizationMethod.Exclusive10WithComments,
            nameof(method)
        );

        var exclusive =
            method is XmlCanonicalizationMethod.Exclusive10 or XmlCanonicalizationMethod.Exclusive10WithComments;
        if (!exclusive)
        {
            // Inclusive namespace prefixes are only valid with exclusive canonicalization.
            ArgumentOutOfRangeException.ThrowIfNotEqual(
                inclusiveNamespacePrefixes?.Count ?? 0,
                0,
                nameof(inclusiveNamespacePrefixes)
            );
        }

        var run = new Run(
            isIncluded,
            exclusive,
            method is XmlCanonicalizationMethod.Xml11 or XmlCanonicalizationMethod.Xml11WithComments,
            method
                is XmlCanonicalizationMethod.Xml10WithComments
                    or XmlCanonicalizationMethod.Xml11WithComments
                    or XmlCanonicalizationMethod.Exclusive10WithComments,
            inclusiveNamespacePrefixes
        );
        run.Walk(root, new Dictionary<string, string>(StringComparer.Ordinal), false);

        var bytes = new UTF8Encoding(false).GetBytes(run.Text.ToString());
        bytes.CopyTo(output.GetSpan(bytes.Length));
        output.Advance(bytes.Length);
    }

    private readonly struct Attr(string uri, string local, string prefix, string value)
    {
        internal string Uri { get; } = uri;

        internal string Local { get; } = local;

        internal string Prefix { get; } = prefix;

        internal string Value { get; } = value;
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct Frame(XmlNode next, Dictionary<string, string> state, bool childrenIncluded, string? qName)
    {
        internal XmlNode Next { get; } = next;

        internal Dictionary<string, string> State { get; } = state;

        internal bool ChildrenIncluded { get; } = childrenIncluded;

        internal string? QName { get; } = qName;
    }

    private sealed class Run
    {
        private readonly Func<XmlNode, bool> _included;
        private readonly bool _exclusive;
        private readonly bool _v11;
        private readonly bool _comments;
        private readonly List<string> _inclusive = [];

        internal Run(
            Func<XmlNode, bool> included,
            bool exclusive,
            bool v11,
            bool comments,
            IReadOnlyCollection<string>? inclusive
        )
        {
            _included = included;
            _exclusive = exclusive;
            _v11 = v11;
            _comments = comments;
            foreach (var prefix in inclusive ?? [])
            {
                _inclusive.Add(prefix == "#default" ? "" : prefix);
            }
        }

        internal StringBuilder Text { get; } = new();

        private static string Str(XmlNode node, XmlSymbol symbol) => node.Tree!.Names.GetString(symbol);

        internal void Walk(XmlNode node, Dictionary<string, string> state, bool parentIncluded)
        {
            switch (node.Kind)
            {
                case XmlNodeKind.Document:
                    WalkDocument(node, state);
                    break;
                case XmlNodeKind.Element:
                    WalkElement(node, state, parentIncluded);
                    break;
                case XmlNodeKind.Text when _included(node):
                    Escape(node.StringValue, false);
                    break;
                case XmlNodeKind.Comment when _comments && _included(node):
                    _ = Text.Append("<!--").Append(node.StringValue).Append("-->");
                    break;
                case XmlNodeKind.ProcessingInstruction when _included(node):
                    _ = Text.Append("<?").Append(Str(node, node.Name.Local));
                    var data = node.StringValue;
                    if (data.Length > 0)
                    {
                        _ = Text.Append(' ').Append(data);
                    }

                    _ = Text.Append("?>");
                    break;
                default:
                    break;
            }
        }

        // Nodes outside the document element are separated by line feeds: after each in the prolog, before each in the epilog.
        private void WalkDocument(XmlNode document, Dictionary<string, string> state)
        {
            var afterRoot = false;
            for (var child = document.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (child.Kind == XmlNodeKind.Element)
                {
                    Walk(child, state, false);
                    afterRoot = true;
                    continue;
                }

                var before = Text.Length;
                Walk(child, state, false);
                if (Text.Length == before)
                {
                    continue;
                }

                _ = afterRoot ? Text.Insert(before, '\n') : Text.Append('\n');
            }
        }

        // Iterative, so the depth of the tree cannot overflow the stack: one frame per open element or skipped element.
        private void WalkElement(XmlNode root, Dictionary<string, string> state, bool parentIncluded)
        {
            var stack = new Stack<Frame>();
            Open(root, state, parentIncluded, stack);
            while (stack.Count > 0)
            {
                var frame = stack.Pop();
                var child = frame.Next;
                if (child.IsEmpty)
                {
                    if (frame.QName is not null)
                    {
                        _ = Text.Append("</").Append(frame.QName).Append('>');
                    }

                    continue;
                }

                stack.Push(new Frame(child.NextSibling, frame.State, frame.ChildrenIncluded, frame.QName));
                if (child.Kind == XmlNodeKind.Element)
                {
                    Open(child, frame.State, frame.ChildrenIncluded, stack);
                }
                else
                {
                    Walk(child, frame.State, frame.ChildrenIncluded);
                }
            }
        }

        private void Open(XmlNode element, Dictionary<string, string> state, bool parentIncluded, Stack<Frame> stack)
        {
            if (!_included(element))
            {
                stack.Push(new Frame(element.FirstChild, state, false, null));
                return;
            }

            var attributes = CollectAttributes(element, parentIncluded);
            var next = new Dictionary<string, string>(state, StringComparer.Ordinal);
            var declarations = Declarations(element, attributes, state, next);

            var qname = QName(Str(element, element.Name.Prefix), Str(element, element.Name.Local));
            _ = Text.Append('<').Append(qname);
            declarations.Sort(static (l, r) => CompareCodePoints(l.Prefix, r.Prefix));
            foreach (var (prefix, uri) in declarations)
            {
                _ = Text.Append(prefix.Length == 0 ? " xmlns" : $" xmlns:{prefix}").Append("=\"");
                Escape(uri, true);
                _ = Text.Append('"');
            }

            attributes.Sort(
                static (l, r) =>
                {
                    var byUri = CompareCodePoints(l.Uri, r.Uri);
                    return byUri != 0 ? byUri : CompareCodePoints(l.Local, r.Local);
                }
            );
            foreach (var attribute in attributes)
            {
                _ = Text.Append(' ').Append(QName(attribute.Prefix, attribute.Local)).Append("=\"");
                Escape(attribute.Value, true);
                _ = Text.Append('"');
            }

            _ = Text.Append('>');
            stack.Push(new Frame(element.FirstChild, next, true, qname));
        }

        private static string QName(string prefix, string local) => prefix.Length == 0 ? local : $"{prefix}:{local}";

        private List<Attr> CollectAttributes(XmlNode element, bool parentIncluded)
        {
            var result = new List<Attr>();
            var own = new HashSet<string>(StringComparer.Ordinal);
            var fixUpBase = _v11 && !_exclusive;
            string? ownBase = null;
            var ownBaseIncluded = false;
            for (var a = element.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
            {
                var uri = Str(a, a.Name.NamespaceUri);
                var local = Str(a, a.Name.Local);
                var isXml = uri == XmlNamespace;
                if (isXml)
                {
                    _ = own.Add(local);
                }

                var included = _included(a);
                if (isXml && local == "base" && fixUpBase)
                {
                    ownBase = a.StringValue;
                    ownBaseIncluded = included;
                }
                else if (included)
                {
                    result.Add(new Attr(uri, local, Str(a, a.Name.Prefix), a.StringValue));
                }
            }

            if (_exclusive || parentIncluded)
            {
                if (ownBaseIncluded)
                {
                    result.Add(new Attr(XmlNamespace, "base", "xml", ownBase!));
                }

                return result;
            }

            // Inherit the nearest xml:* attributes of the ancestors (all for 1.0; lang and space for 1.1).
            var seen = new HashSet<string>(own, StringComparer.Ordinal);
            var bases = new List<string>();
            var baseDone = false;
            for (
                var ancestor = element.Parent;
                !ancestor.IsEmpty && ancestor.Kind == XmlNodeKind.Element;
                ancestor = ancestor.Parent
            )
            {
                baseDone |= _included(ancestor) && HasIncludedBase(ancestor);
                for (var a = ancestor.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
                {
                    if (Str(a, a.Name.NamespaceUri) != XmlNamespace)
                    {
                        continue;
                    }

                    var local = Str(a, a.Name.Local);
                    if (fixUpBase && local == "base")
                    {
                        if (!baseDone)
                        {
                            bases.Add(a.StringValue);
                        }
                    }
                    else if ((!_v11 || local is "lang" or "space") && seen.Add(local))
                    {
                        result.Add(new Attr(XmlNamespace, local, "xml", a.StringValue));
                    }
                }
            }

            if (bases.Count > 0 || ownBaseIncluded)
            {
                var joined = "";
                for (var i = bases.Count - 1; i >= 0; i--)
                {
                    joined = Join(joined, bases[i]);
                }

                var value = ownBaseIncluded ? Join(joined, ownBase!) : joined;
                if (value.Length > 0)
                {
                    result.Add(new Attr(XmlNamespace, "base", "xml", value));
                }
            }

            return result;
        }

        // An included element ends the xml:base chain only when it renders its own xml:base.
        private bool HasIncludedBase(XmlNode element)
        {
            for (var a = element.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
            {
                if (Str(a, a.Name.NamespaceUri) == XmlNamespace && Str(a, a.Name.Local) == "base" && _included(a))
                {
                    return true;
                }
            }

            return false;
        }

        // Namespace declarations to render for an included element; updates the rendered state that its descendants compare with.
        private List<(string Prefix, string Uri)> Declarations(
            XmlNode element,
            List<Attr> attributes,
            Dictionary<string, string> state,
            Dictionary<string, string> next
        )
        {
            var scope = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
            {
                var prefix = Str(ns, ns.Name.Local);
                if (prefix != "xml")
                {
                    scope[prefix] = ns.StringValue;
                }
            }

            var candidates = new List<string>();
            if (_exclusive)
            {
                candidates.Add(Str(element, element.Name.Prefix));
                foreach (var attribute in attributes)
                {
                    if (attribute.Prefix.Length > 0)
                    {
                        candidates.Add(attribute.Prefix);
                    }
                }

                candidates.AddRange(_inclusive);
            }
            else
            {
                candidates.AddRange(scope.Keys);
                if (state.TryGetValue("", out var current) && current.Length > 0)
                {
                    candidates.Add("");
                }
            }

            var result = new List<(string, string)>();
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prefix in candidates)
            {
                if (prefix == "xml" || !done.Add(prefix))
                {
                    continue;
                }

                var found = scope.TryGetValue(prefix, out var uri);
                if (!found && prefix.Length > 0)
                {
                    continue;
                }

                var target = found ? uri! : "";
                var differs = state.TryGetValue(prefix, out var rendered) ? rendered != target : target.Length > 0;
                if (differs)
                {
                    result.Add((prefix, target));
                    next[prefix] = target;
                }
            }

            return result;
        }

        private void Escape(string value, bool attribute)
        {
            foreach (var c in value)
            {
                _ = c switch
                {
                    '&' => Text.Append("&amp;"),
                    '<' => Text.Append("&lt;"),
                    '>' when !attribute => Text.Append("&gt;"),
                    '"' when attribute => Text.Append("&quot;"),
                    '\t' when attribute => Text.Append("&#x9;"),
                    '\n' when attribute => Text.Append("&#xA;"),
                    '\r' => Text.Append("&#xD;"),
                    _ => Text.Append(c),
                };
            }
        }
    }

    // A lone surrogate compares as its own code unit instead of throwing.
    private static int CodePoint(string value, int index) =>
        char.IsSurrogatePair(value, index) ? char.ConvertToUtf32(value, index) : value[index];

    private static int CompareCodePoints(string left, string right)
    {
        int i = 0,
            j = 0;
        while (i < left.Length && j < right.Length)
        {
            var a = CodePoint(left, i);
            var b = CodePoint(right, j);
            if (a != b)
            {
                return a < b ? -1 : 1;
            }

            i += char.IsSurrogatePair(left, i) ? 2 : 1;
            j += char.IsSurrogatePair(right, j) ? 2 : 1;
        }

        return i < left.Length ? 1
            : j < right.Length ? -1
            : 0;
    }

    // RFC 3986 section 5.2.2 reference resolution.
    private static string Join(string baseUri, string reference)
    {
        if (baseUri.Length == 0)
        {
            return reference;
        }

        var r = UriParts.Match(reference);
        var b = UriParts.Match(baseUri);
        string? scheme,
            authority,
            query;
        string path;
        if (r.Groups[1].Success)
        {
            scheme = r.Groups[1].Value;
            authority = Opt(r.Groups[2]);
            path = RemoveDots(r.Groups[3].Value);
            query = Opt(r.Groups[4]);
        }
        else if (r.Groups[2].Success)
        {
            scheme = Opt(b.Groups[1]);
            authority = r.Groups[2].Value;
            path = RemoveDots(r.Groups[3].Value);
            query = Opt(r.Groups[4]);
        }
        else
        {
            scheme = Opt(b.Groups[1]);
            authority = Opt(b.Groups[2]);
            var rp = r.Groups[3].Value;
            query = Opt(r.Groups[4]);
            if (rp.Length == 0)
            {
                path = b.Groups[3].Value;
                query ??= Opt(b.Groups[4]);
            }
            else if (rp[0] == '/')
            {
                path = RemoveDots(rp);
            }
            else
            {
                var bp = b.Groups[3].Value;
                path = RemoveDots(
                    authority is not null && bp.Length == 0
                        ? $"/{rp}"
                        : bp.AsSpan(0, bp.AsSpan().LastIndexOf('/') + 1).ToString() + rp
                );
            }
        }

        var result = new StringBuilder();
        if (scheme is not null)
        {
            _ = result.Append(scheme).Append(':');
        }

        if (authority is not null)
        {
            _ = result.Append("//").Append(authority);
        }

        _ = result.Append(path);
        if (query is not null)
        {
            _ = result.Append('?').Append(query);
        }

        if (r.Groups[5].Success)
        {
            _ = result.Append('#').Append(r.Groups[5].Value);
        }

        return result.ToString();
    }

    private static string? Opt(Group group) => group.Success ? group.Value : null;

    // RFC 3986 section 5.2.4.
    private static string RemoveDots(string path)
    {
        var output = new List<string>();
        var segments = path.Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            var last = i == segments.Length - 1;
            switch (segments[i])
            {
                case ".":
                    if (last)
                    {
                        output.Add("");
                    }

                    break;
                case "..":
                    if (output.Count > 1)
                    {
                        output.RemoveAt(output.Count - 1);
                    }

                    if (last)
                    {
                        output.Add("");
                    }

                    break;
                default:
                    output.Add(segments[i]);
                    break;
            }
        }

        return string.Join("/", output);
    }
}
