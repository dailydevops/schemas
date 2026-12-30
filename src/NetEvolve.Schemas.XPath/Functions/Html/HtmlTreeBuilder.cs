namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

/// <summary>The insertion modes of the tree construction (WHATWG HTML, 13.2.6.4).</summary>
internal enum HtmlInsertionMode
{
    Initial,
    BeforeHtml,
    BeforeHead,
    InHead,
    InHeadNoscript,
    AfterHead,
    InBody,
    Text,
    InTable,
    InTableText,
    InCaption,
    InColumnGroup,
    InTableBody,
    InRow,
    InCell,
    InSelect,
    InSelectInTable,
    InTemplate,
    AfterBody,
    AfterAfterBody,
}

/// <summary>
/// The tree construction of the HTML parsing algorithm (WHATWG HTML, 13.2.6): it consumes the tokens of <see cref="HtmlTokenizer"/> and
/// builds the intermediate tree. Every loop is iterative and bounded, so a deeply nested or hostile input cannot overflow the stack.
/// </summary>
/// <remarks>
/// <para>
/// Limitations of this first slice: <c>frameset</c> documents are not modeled, so <c>frameset</c> and <c>frame</c> tags are ignored as a
/// browser ignores them after a <c>body</c>; the select modes are those of the classic algorithm, before the customizable select; foreign content
/// follows the rules for SVG and MathML elements, but the integration of every attribute table of the specification is limited to the
/// names that SVG and XLink define; scripting is disabled, so <c>noscript</c> content is parsed as markup; the template insertion modes are
/// complete, and the content of a <c>template</c> element is an ordinary child of it, as the XDM mapping of the draft says.
/// </para>
/// <para>The nesting depth is limited to <see cref="MaxDepth"/> open elements; a document that goes deeper is refused.</para>
/// </remarks>
internal sealed partial class HtmlTreeBuilder
{
    /// <summary>The largest number of open elements.</summary>
    internal const int MaxDepth = 4096;

    private const int MaxReprocess = 64;

    private readonly HtmlTokenizer _tokenizer;
    private readonly HtmlParseErrors _errors;
    private readonly CancellationToken _cancellation;
    private readonly HtmlNode _document = new(HtmlNodeKind.Document);
    private readonly List<HtmlNode> _open = [];
    private readonly List<FormattingEntry?> _formatting = [];
    private readonly List<HtmlInsertionMode> _templateModes = [];
    private readonly StringBuilder _pendingTableText = new();
    private HtmlInsertionMode _mode = HtmlInsertionMode.Initial;
    private HtmlInsertionMode _originalMode;
    private HtmlNode? _head;
    private HtmlNode? _form;
    private bool _quirks;
    private bool _framesetOk = true;
    private bool _foster;
    private bool _acknowledged;
    private bool _skipNewline;
    private bool _stopped;

    /// <summary>Initializes a new instance of the <see cref="HtmlTreeBuilder"/> class.</summary>
    /// <param name="tokenizer">The tokenizer.</param>
    /// <param name="errors">The collector of the parse errors.</param>
    /// <param name="cancellation">A token to cancel the parse.</param>
    internal HtmlTreeBuilder(HtmlTokenizer tokenizer, HtmlParseErrors errors, CancellationToken cancellation)
    {
        _tokenizer = tokenizer;
        _errors = errors;
        _cancellation = cancellation;
    }

    private sealed class FormattingEntry
    {
        internal FormattingEntry(HtmlNode element) => Element = element;

        internal HtmlNode Element { get; set; }
    }

    private HtmlNode Current => _open[_open.Count - 1];

    /// <summary>Runs the parse.</summary>
    /// <returns>The document node of the intermediate tree.</returns>
    /// <exception cref="Errors.XPathException">The nesting is too deep (FODC0011), or the parse is cancelled.</exception>
    internal HtmlNode Parse()
    {
        var count = 0;
        while (!_stopped)
        {
            if ((++count & 0xFF) == 0)
            {
                _cancellation.ThrowIfCancellationRequested();
            }

            var adjusted = _open.Count > 0 ? Current : null;
            _tokenizer.AllowCData = adjusted is not null && adjusted.NamespaceUri != HtmlNames.Html;
            var token = _tokenizer.Next();
            if (token.Kind == HtmlTokenKind.Character)
            {
                Characters(token.Data);
            }
            else
            {
                _skipNewline = false;
                Dispatch(token);
            }
        }

        return _document;
    }

    // Splits a run of characters into runs of white space, of a NUL, and of anything else, because the modes treat them differently.
    private void Characters(string data)
    {
        if (_skipNewline)
        {
            _skipNewline = false;
            if (data.Length > 0 && data[0] == '\n')
            {
                data = data.Substring(1);
            }
        }

        var start = 0;
        while (start < data.Length && !_stopped)
        {
            var kind = CharacterKind(data[start]);
            var end = start + 1;
            while (end < data.Length && CharacterKind(data[end]) == kind)
            {
                end++;
            }

            Dispatch(new HtmlToken(HtmlTokenKind.Character) { Data = data.Substring(start, end - start) });
            start = end;
        }
    }

    private static int CharacterKind(char c) =>
        c == '\0' ? 0
        : IsSpace(c) ? 1
        : 2;

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r';

    private static bool IsSpaceRun(HtmlToken token) => token.Data.Length > 0 && IsSpace(token.Data[0]);

    private static bool IsNullRun(HtmlToken token) => token.Data.Length > 0 && token.Data[0] == '\0';

    private void Error(string reason) => _errors.Report(reason);

    // The tree construction dispatcher (13.2.6): the rules of the insertion mode apply in HTML content, the rules of foreign content elsewhere.
    private void Dispatch(HtmlToken token)
    {
        _acknowledged = false;
        var rounds = 0;
        while (!_stopped)
        {
            // A token is processed again a few times at most; a loop that does not end would be a defect, and a hostile input must not hang the caller.
            if (++rounds > MaxReprocess)
            {
                throw HtmlErrors.NotWellFormed("the token cannot be processed");
            }

            var reprocess = UsesInsertionMode(token) ? ProcessMode(token) : ProcessForeign(token);
            if (!reprocess)
            {
                break;
            }
        }

        if (token.Kind == HtmlTokenKind.StartTag && token.SelfClosing && !_acknowledged)
        {
            Error("non-void-html-element-start-tag-with-trailing-solidus");
        }
    }

    private bool UsesInsertionMode(HtmlToken token)
    {
        if (_open.Count == 0 || token.Kind == HtmlTokenKind.EndOfFile)
        {
            return true;
        }

        var node = Current;
        if (node.NamespaceUri == HtmlNames.Html)
        {
            return true;
        }

        var start = token.Kind == HtmlTokenKind.StartTag;
        var text = token.Kind == HtmlTokenKind.Character;
        if (IsMathTextIntegrationPoint(node) && (text || (start && token.Data is not ("mglyph" or "malignmark"))))
        {
            return true;
        }

        if (node.NamespaceUri == HtmlNames.MathMl && node.Name == "annotation-xml" && start && token.Data == "svg")
        {
            return true;
        }

        return IsHtmlIntegrationPoint(node) && (start || text);
    }

    private static bool IsMathTextIntegrationPoint(HtmlNode node) =>
        node.NamespaceUri == HtmlNames.MathMl && node.Name is "mi" or "mo" or "mn" or "ms" or "mtext";

    private static bool IsHtmlIntegrationPoint(HtmlNode node)
    {
        if (node.NamespaceUri == HtmlNames.Svg)
        {
            return node.Name is "foreignObject" or "desc" or "title";
        }

        if (node.NamespaceUri == HtmlNames.MathMl && node.Name == "annotation-xml")
        {
            foreach (var attribute in node.Attributes)
            {
                if (attribute.Name == "encoding")
                {
                    return string.Equals(attribute.Value, "text/html", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(attribute.Value, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        return false;
    }

    // Returns true when the token has to be processed again, in the insertion mode that the call has set.
    private bool ProcessMode(HtmlToken token)
    {
        switch (_mode)
        {
            case HtmlInsertionMode.Initial:
                return Initial(token);
            case HtmlInsertionMode.BeforeHtml:
                return BeforeHtml(token);
            case HtmlInsertionMode.BeforeHead:
                return BeforeHead(token);
            case HtmlInsertionMode.InHead:
                return InHead(token);
            case HtmlInsertionMode.InHeadNoscript:
                return InHeadNoscript(token);
            case HtmlInsertionMode.AfterHead:
                return AfterHead(token);
            case HtmlInsertionMode.InBody:
                return InBody(token);
            case HtmlInsertionMode.Text:
                return TextMode(token);
            case HtmlInsertionMode.InTable:
                return InTable(token);
            case HtmlInsertionMode.InTableText:
                return InTableText(token);
            case HtmlInsertionMode.InCaption:
                return InCaption(token);
            case HtmlInsertionMode.InColumnGroup:
                return InColumnGroup(token);
            case HtmlInsertionMode.InTableBody:
                return InTableBody(token);
            case HtmlInsertionMode.InRow:
                return InRow(token);
            case HtmlInsertionMode.InCell:
                return InCell(token);
            case HtmlInsertionMode.InSelect:
                return InSelect(token);
            case HtmlInsertionMode.InSelectInTable:
                return InSelectInTable(token);
            case HtmlInsertionMode.InTemplate:
                return InTemplate(token);
            case HtmlInsertionMode.AfterBody:
                return AfterBody(token);
            case HtmlInsertionMode.AfterAfterBody:
            default:
                return AfterAfterBody(token);
        }
    }

    // ---- Tree operations (13.2.6.1) ----

    // The appropriate place for inserting a node: a parent and the child to insert before, null to append.
    private (HtmlNode Parent, HtmlNode? Before) InsertionPoint(HtmlNode? target = null)
    {
        target ??= Current;
        if (
            _foster
            && target.NamespaceUri == HtmlNames.Html
            && target.Name is "table" or "tbody" or "tfoot" or "thead" or "tr"
        )
        {
            var lastTable = LastIndexOf("table");
            var lastTemplate = LastIndexOf("template");
            if (lastTemplate >= 0 && (lastTable < 0 || lastTemplate > lastTable))
            {
                return (_open[lastTemplate], null);
            }

            if (lastTable < 0)
            {
                return (_open[0], null);
            }

            var table = _open[lastTable];
            return table.Parent is { } parent ? (parent, table) : (_open[lastTable - 1], null);
        }

        return (target, null);
    }

    private int LastIndexOf(string name)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            if (_open[i].IsHtml(name))
            {
                return i;
            }
        }

        return -1;
    }

    private static HtmlNode CreateElement(HtmlToken token, string namespaceUri)
    {
        var element = new HtmlNode(HtmlNodeKind.Element) { Name = token.Data, NamespaceUri = namespaceUri };
        element.Attributes.AddRange(token.Attributes);
        return element;
    }

    private HtmlNode InsertElement(HtmlToken token, string namespaceUri = HtmlNames.Html)
    {
        var element = CreateElement(token, namespaceUri);
        if (namespaceUri != HtmlNames.Html)
        {
            if (namespaceUri == HtmlNames.Svg)
            {
                element.Name = HtmlNames.AdjustSvgElement(token.Data);
            }

            element.Attributes.Clear();
            element.Attributes.AddRange(HtmlNames.AdjustForeignAttributes(token.Attributes, namespaceUri));
        }

        var (parent, before) = InsertionPoint();
        parent.InsertBefore(element, before);
        Push(element);
        return element;
    }

    private void Push(HtmlNode element)
    {
        if (_open.Count >= MaxDepth)
        {
            throw HtmlErrors.NotWellFormed("the elements are nested too deeply");
        }

        _open.Add(element);
    }

    // An element that has no content: inserted and popped at once; the self-closing flag is acknowledged.
    private void InsertVoid(HtmlToken token)
    {
        _ = InsertElement(token);
        _ = PopCurrent();
        _acknowledged = true;
    }

    private HtmlNode PopCurrent()
    {
        var node = _open[_open.Count - 1];
        _open.RemoveAt(_open.Count - 1);
        return node;
    }

    private void InsertCharacters(string data)
    {
        var (parent, before) = InsertionPoint();
        if (parent.Kind == HtmlNodeKind.Document)
        {
            return;
        }

        var siblings = parent.Children;
        var index = before is null ? siblings.Count : siblings.IndexOf(before);
        if (index > 0 && siblings[index - 1].Kind == HtmlNodeKind.Text)
        {
            siblings[index - 1].Text += data;
            return;
        }

        parent.InsertBefore(new HtmlNode(HtmlNodeKind.Text) { Text = data }, before);
    }

    private void InsertComment(HtmlToken token, HtmlNode? parent = null)
    {
        var comment = new HtmlNode(HtmlNodeKind.Comment) { Text = token.Data };
        if (parent is not null)
        {
            parent.Append(comment);
            return;
        }

        var (target, before) = InsertionPoint();
        target.InsertBefore(comment, before);
    }

    private bool IsOpen(HtmlNode node)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_open[i], node))
            {
                return true;
            }
        }

        return false;
    }

    private void RemoveOpen(HtmlNode node)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_open[i], node))
            {
                _open.RemoveAt(i);
                return;
            }
        }
    }

    private void PopUntil(string name)
    {
        while (_open.Count > 0)
        {
            if (PopCurrent().IsHtml(name))
            {
                return;
            }
        }
    }

    private void PopUntilNode(HtmlNode node)
    {
        while (_open.Count > 0)
        {
            if (ReferenceEquals(PopCurrent(), node))
            {
                return;
            }
        }
    }

    private void PopUntilHeading()
    {
        while (_open.Count > 0)
        {
            var node = PopCurrent();
            if (node.NamespaceUri == HtmlNames.Html && IsHeading(node.Name))
            {
                return;
            }
        }
    }

    private static bool IsHeading(string name) => name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6";

    private bool CurrentIs(string name) => _open.Count > 0 && Current.IsHtml(name);

    private bool HasOpen(string name) => LastIndexOf(name) >= 0;

    private static bool IsImpliedEndTag(HtmlNode node, bool thoroughly) =>
        node.NamespaceUri == HtmlNames.Html
        && (
            node.Name is "dd" or "dt" or "li" or "optgroup" or "option" or "p" or "rb" or "rp" or "rt" or "rtc"
            || (
                thoroughly
                && node.Name is "caption" or "colgroup" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr"
            )
        );

    private void GenerateImpliedEndTags(string? except = null, bool thoroughly = false)
    {
        while (
            _open.Count > 0 && IsImpliedEndTag(Current, thoroughly) && !(except is not null && Current.IsHtml(except))
        )
        {
            _ = PopCurrent();
        }
    }

    // ---- Scopes (13.2.4.2) ----

    private enum Scope
    {
        Default,
        ListItem,
        Button,
        Table,
        Select,
    }

    private static bool IsScopeBoundary(HtmlNode node, Scope scope)
    {
        if (scope == Scope.Select)
        {
            return !(node.NamespaceUri == HtmlNames.Html && node.Name is "optgroup" or "option");
        }

        if (node.NamespaceUri == HtmlNames.Html)
        {
            if (node.Name is "html" or "table" or "template")
            {
                return true;
            }

            if (scope == Scope.Table)
            {
                return false;
            }

            // The select element is a boundary as well, as in the browsers that implement the customizable select.
            return node.Name is "applet" or "caption" or "td" or "th" or "marquee" or "object" or "select"
                || (scope == Scope.ListItem && node.Name is "ol" or "ul")
                || (scope == Scope.Button && node.Name == "button");
        }

        if (scope == Scope.Table)
        {
            return false;
        }

        return node.NamespaceUri == HtmlNames.MathMl
            ? node.Name is "mi" or "mo" or "mn" or "ms" or "mtext" or "annotation-xml"
            : node.NamespaceUri == HtmlNames.Svg && node.Name is "foreignObject" or "desc" or "title";
    }

    private bool InScope(string name, Scope scope = Scope.Default)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            if (node.IsHtml(name))
            {
                return true;
            }

            if (IsScopeBoundary(node, scope))
            {
                return false;
            }
        }

        return false;
    }

    private bool NodeInScope(HtmlNode target, Scope scope = Scope.Default)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            if (ReferenceEquals(node, target))
            {
                return true;
            }

            if (IsScopeBoundary(node, scope))
            {
                return false;
            }
        }

        return false;
    }

    private bool HeadingInScope()
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            if (node.NamespaceUri == HtmlNames.Html && IsHeading(node.Name))
            {
                return true;
            }

            if (IsScopeBoundary(node, Scope.Default))
            {
                return false;
            }
        }

        return false;
    }

    private void ClosePElement()
    {
        GenerateImpliedEndTags("p");
        if (!CurrentIs("p"))
        {
            Error("unclosed-element-before-p-end");
        }

        PopUntil("p");
    }

    private void ClosePIfInButtonScope()
    {
        if (InScope("p", Scope.Button))
        {
            ClosePElement();
        }
    }

    // ---- The insertion modes up to the body ----

    private bool Initial(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token, _document);
                return false;
            case HtmlTokenKind.Doctype:
                _quirks = IsQuirks(token);
                _mode = HtmlInsertionMode.BeforeHtml;
                return false;
            default:
                Error("missing-doctype");
                _quirks = true;
                _mode = HtmlInsertionMode.BeforeHtml;
                return true;
        }
    }

    private static bool IsQuirks(HtmlToken token)
    {
        if (token.ForceQuirks || token.Data != "html")
        {
            return true;
        }

        if (token.PublicId is not { } publicId)
        {
            return false;
        }

        var id = HtmlNames.AsciiLower(publicId);
        if (id == "html" || token.SystemId == "http://www.ibm.com/data/dtd/v11/ibmxhtml1-transitional.dtd")
        {
            return true;
        }

        foreach (var prefix in QuirkyPublicIdentifiers)
        {
            if (id.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return token.SystemId is null
            && (
                id.StartsWith("-//w3c//dtd html 4.01 frameset//", StringComparison.Ordinal)
                || id.StartsWith("-//w3c//dtd html 4.01 transitional//", StringComparison.Ordinal)
            );
    }

    private static readonly string[] QuirkyPublicIdentifiers =
    [
        "+//silmaril//dtd html pro v0r11 19970101//",
        "-//as//dtd html 3.0 aswedit + extensions//",
        "-//advasoft ltd//dtd html 3.0 aswedit + extensions//",
        "-//ietf//dtd html",
        "-//microsoft//dtd internet explorer",
        "-//netscape comm. corp.//dtd html",
        "-//o'reilly and associates//dtd html",
        "-//softquad",
        "-//spyglass//dtd html 2.0 extended//",
        "-//sun microsystems corp.//dtd hotjava",
        "-//w3c//dtd html 3",
        "-//w3c//dtd html 4.0 frameset//",
        "-//w3c//dtd html 4.0 transitional//",
        "-//w3o//dtd w3 html",
        "-//webtechs//dtd mozilla html",
    ];

    private bool BeforeHtml(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token, _document);
                return false;
            case HtmlTokenKind.Character when IsSpaceRun(token):
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                AppendRoot(CreateElement(token, HtmlNames.Html));
                return false;
            case HtmlTokenKind.EndTag when token.Data is not ("head" or "body" or "html" or "br"):
                Error("unexpected-end-tag");
                return false;
            default:
                AppendRoot(new HtmlNode(HtmlNodeKind.Element) { Name = "html" });
                return true;
        }
    }

    private void AppendRoot(HtmlNode root)
    {
        _document.Append(root);
        Push(root);
        _mode = HtmlInsertionMode.BeforeHead;
    }

    private bool BeforeHead(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.StartTag when token.Data == "head":
                _head = InsertElement(token);
                _mode = HtmlInsertionMode.InHead;
                return false;
            case HtmlTokenKind.EndTag when token.Data is not ("head" or "body" or "html" or "br"):
                Error("unexpected-end-tag");
                return false;
            default:
                _head = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "head" });
                _mode = HtmlInsertionMode.InHead;
                return true;
        }
    }

    private bool InHead(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                InsertCharacters(token.Data);
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag:
                return InHeadStartTag(token);
            case HtmlTokenKind.EndTag:
                return InHeadEndTag(token);
            default:
                _ = PopCurrent();
                _mode = HtmlInsertionMode.AfterHead;
                return true;
        }
    }

    private bool InHeadStartTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "html":
                return InBody(token);
            case "base" or "basefont" or "bgsound" or "link" or "meta":
                InsertVoid(token);
                return false;
            case "title":
                GenericText(token, HtmlTokenizerState.RcData);
                return false;
            case "noscript":
                _ = InsertElement(token);
                _mode = HtmlInsertionMode.InHeadNoscript;
                return false;
            case "noframes" or "style":
                GenericText(token, HtmlTokenizerState.RawText);
                return false;
            case "script":
                GenericText(token, HtmlTokenizerState.ScriptData);
                return false;
            case "template":
                _ = InsertElement(token);
                _formatting.Add(null);
                _framesetOk = false;
                _mode = HtmlInsertionMode.InTemplate;
                _templateModes.Add(HtmlInsertionMode.InTemplate);
                return false;
            case "head":
                Error("unexpected-start-tag");
                return false;
            default:
                _ = PopCurrent();
                _mode = HtmlInsertionMode.AfterHead;
                return true;
        }
    }

    private bool InHeadEndTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "head":
                _ = PopCurrent();
                _mode = HtmlInsertionMode.AfterHead;
                return false;
            case "template":
                CloseTemplate();
                return false;
            case "body" or "html" or "br":
                _ = PopCurrent();
                _mode = HtmlInsertionMode.AfterHead;
                return true;
            default:
                Error("unexpected-end-tag");
                return false;
        }
    }

    private void CloseTemplate()
    {
        if (!HasOpen("template"))
        {
            Error("unexpected-end-tag");
            return;
        }

        GenerateImpliedEndTags(thoroughly: true);
        if (!CurrentIs("template"))
        {
            Error("unclosed-element-before-template-end");
        }

        PopUntil("template");
        ClearFormattingToMarker();
        if (_templateModes.Count > 0)
        {
            _templateModes.RemoveAt(_templateModes.Count - 1);
        }

        ResetInsertionMode();
    }

    // The generic RCDATA, raw text, and script data algorithms.
    private void GenericText(HtmlToken token, HtmlTokenizerState state)
    {
        _ = InsertElement(token);
        _tokenizer.State = state;
        _originalMode = _mode;
        _mode = HtmlInsertionMode.Text;
    }

    private bool InHeadNoscript(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.EndTag when token.Data == "noscript":
                _ = PopCurrent();
                _mode = HtmlInsertionMode.InHead;
                return false;
            case HtmlTokenKind.Character when IsSpaceRun(token):
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.StartTag
                when token.Data is "basefont" or "bgsound" or "link" or "meta" or "noframes" or "style":
                return InHead(token);
            case HtmlTokenKind.StartTag when token.Data is "head" or "noscript":
                Error("unexpected-start-tag");
                return false;
            case HtmlTokenKind.EndTag when token.Data != "br":
                Error("unexpected-end-tag");
                return false;
            default:
                Error("unexpected-token-in-head-noscript");
                _ = PopCurrent();
                _mode = HtmlInsertionMode.InHead;
                return true;
        }
    }

    private bool AfterHead(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                InsertCharacters(token.Data);
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.StartTag when token.Data == "body":
                _ = InsertElement(token);
                _framesetOk = false;
                _mode = HtmlInsertionMode.InBody;
                return false;
            case HtmlTokenKind.StartTag when token.Data == "frameset":
                Error("frameset-not-supported");
                return false;
            case HtmlTokenKind.StartTag
                when token.Data
                    is "base"
                        or "basefont"
                        or "bgsound"
                        or "link"
                        or "meta"
                        or "noframes"
                        or "script"
                        or "style"
                        or "template"
                        or "title":
                Error("unexpected-start-tag");
                if (_head is not null)
                {
                    Push(_head);
                    _ = InHead(token);
                    RemoveOpen(_head);
                }

                return false;
            case HtmlTokenKind.EndTag when token.Data == "template":
                return InHead(token);
            case HtmlTokenKind.StartTag when token.Data == "head":
                Error("unexpected-start-tag");
                return false;
            case HtmlTokenKind.EndTag when token.Data is not ("body" or "html" or "br"):
                Error("unexpected-end-tag");
                return false;
            default:
                _ = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "body" });
                _mode = HtmlInsertionMode.InBody;
                return true;
        }
    }

    private bool TextMode(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character:
                InsertCharacters(token.Data);
                return false;
            case HtmlTokenKind.EndOfFile:
                Error("eof-in-text");
                _ = PopCurrent();
                _mode = _originalMode;
                return true;
            default:
                _ = PopCurrent();
                _mode = _originalMode;
                return false;
        }
    }

    private bool AfterBody(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                return InBody(token);
            case HtmlTokenKind.Comment:
                InsertComment(token, _open[0]);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.EndTag when token.Data == "html":
                _mode = HtmlInsertionMode.AfterAfterBody;
                return false;
            case HtmlTokenKind.EndOfFile:
                _stopped = true;
                return false;
            default:
                Error("unexpected-token-after-body");
                _mode = HtmlInsertionMode.InBody;
                return true;
        }
    }

    private bool AfterAfterBody(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Comment:
                InsertComment(token, _document);
                return false;
            case HtmlTokenKind.Doctype:
            case HtmlTokenKind.Character when IsSpaceRun(token):
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.EndOfFile:
                _stopped = true;
                return false;
            default:
                Error("unexpected-token-after-after-body");
                _mode = HtmlInsertionMode.InBody;
                return true;
        }
    }

    private void ResetInsertionMode()
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            var last = i == 0;
            if (node.NamespaceUri != HtmlNames.Html)
            {
                if (last)
                {
                    break;
                }

                continue;
            }

            switch (node.Name)
            {
                case "select":
                    _mode = SelectMode(i);
                    return;
                case "td" or "th" when !last:
                    _mode = HtmlInsertionMode.InCell;
                    return;
                case "tr":
                    _mode = HtmlInsertionMode.InRow;
                    return;
                case "tbody" or "thead" or "tfoot":
                    _mode = HtmlInsertionMode.InTableBody;
                    return;
                case "caption":
                    _mode = HtmlInsertionMode.InCaption;
                    return;
                case "colgroup":
                    _mode = HtmlInsertionMode.InColumnGroup;
                    return;
                case "table":
                    _mode = HtmlInsertionMode.InTable;
                    return;
                case "template":
                    _mode =
                        _templateModes.Count > 0 ? _templateModes[_templateModes.Count - 1] : HtmlInsertionMode.InBody;
                    return;
                case "head" when !last:
                    _mode = HtmlInsertionMode.InHead;
                    return;
                case "body":
                    _mode = HtmlInsertionMode.InBody;
                    return;
                case "html":
                    _mode = _head is null ? HtmlInsertionMode.BeforeHead : HtmlInsertionMode.AfterHead;
                    return;
                default:
                    break;
            }
        }

        _mode = HtmlInsertionMode.InBody;
    }

    private HtmlInsertionMode SelectMode(int selectIndex)
    {
        for (var i = selectIndex - 1; i > 0; i--)
        {
            var ancestor = _open[i];
            if (ancestor.IsHtml("template"))
            {
                break;
            }

            if (ancestor.IsHtml("table"))
            {
                return HtmlInsertionMode.InSelectInTable;
            }
        }

        return HtmlInsertionMode.InSelect;
    }

    // ---- Foreign content (13.2.6.5) ----

    private bool ProcessForeign(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character:
                if (IsNullRun(token))
                {
                    Error("unexpected-null-character");
                    InsertCharacters(new string('\uFFFD', token.Data.Length));
                    return false;
                }

                InsertCharacters(token.Data);
                if (!IsSpaceRun(token))
                {
                    _framesetOk = false;
                }

                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag:
                return ForeignStartTag(token);
            case HtmlTokenKind.EndTag when token.Data is "br" or "p":
                return BreakOutOfForeign(token);
            case HtmlTokenKind.EndTag:
                ForeignEndTag(token);
                return false;
            default:
                return true;
        }
    }

    // A start tag or an end tag that belongs to HTML content pops the foreign elements and is processed by the rules of the insertion mode.
    private bool BreakOutOfForeign(HtmlToken token)
    {
        Error("unexpected-html-tag-in-foreign-content");
        while (_open.Count > 1)
        {
            var node = Current;
            if (node.NamespaceUri == HtmlNames.Html || IsMathTextIntegrationPoint(node) || IsHtmlIntegrationPoint(node))
            {
                break;
            }

            _ = PopCurrent();
        }

        return ProcessMode(token);
    }

    private bool ForeignStartTag(HtmlToken token)
    {
        var breakout = HtmlNames.Breakout.Contains(token.Data);
        if (
            token.Data == "font"
            && (
                token.Attribute("color") is not null
                || token.Attribute("face") is not null
                || token.Attribute("size") is not null
            )
        )
        {
            breakout = true;
        }

        if (breakout)
        {
            return BreakOutOfForeign(token);
        }

        var namespaceUri = Current.NamespaceUri;
        _ = InsertElement(token, namespaceUri);
        _acknowledged = true;
        if (token.SelfClosing)
        {
            _ = PopCurrent();
        }

        return false;
    }

    private void ForeignEndTag(HtmlToken token)
    {
        var index = _open.Count - 1;
        if (!string.Equals(_open[index].Name, token.Data, StringComparison.OrdinalIgnoreCase))
        {
            Error("unexpected-end-tag-in-foreign-content");
        }

        while (index > 0)
        {
            var node = _open[index];
            if (
                string.Equals(node.Name, token.Data, StringComparison.OrdinalIgnoreCase)
                && node.NamespaceUri != HtmlNames.Html
            )
            {
                while (_open.Count > index)
                {
                    _ = PopCurrent();
                }

                return;
            }

            index--;
            if (_open[index].NamespaceUri == HtmlNames.Html)
            {
                _ = ProcessMode(token);
                return;
            }
        }
    }
}
