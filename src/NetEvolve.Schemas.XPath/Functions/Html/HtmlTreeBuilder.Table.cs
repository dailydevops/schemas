namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;

/// <summary>The insertion modes for tables, selects, and templates (WHATWG HTML, 13.2.6.4.9 to 13.2.6.4.19).</summary>
internal sealed partial class HtmlTreeBuilder
{
    private void ClearStackTo(string first, string second, string third)
    {
        while (_open.Count > 1)
        {
            var node = Current;
            if (
                node.NamespaceUri == HtmlNames.Html
                && (node.Name == first || node.Name == second || node.Name == third)
            )
            {
                return;
            }

            _ = PopCurrent();
        }
    }

    private void ClearToTableContext() => ClearStackTo("table", "template", "html");

    private void ClearToTableRowContext() => ClearStackTo("tr", "template", "html");

    // The body-context clearing stops at template and html as well.
    private void ClearToBodyContext()
    {
        while (_open.Count > 1)
        {
            var node = Current;
            if (
                node.NamespaceUri == HtmlNames.Html
                && node.Name is "tbody" or "tfoot" or "thead" or "template" or "html"
            )
            {
                return;
            }

            _ = PopCurrent();
        }
    }

    private bool InTable(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character
                when Current.NamespaceUri == HtmlNames.Html
                    && Current.Name is "table" or "tbody" or "tfoot" or "thead" or "tr":
                _ = _pendingTableText.Clear();
                _originalMode = _mode;
                _mode = HtmlInsertionMode.InTableText;
                return true;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag:
                return TableStartTag(token);
            case HtmlTokenKind.EndTag:
                return TableEndTag(token);
            case HtmlTokenKind.EndOfFile:
                return InBody(token);
            default:
                return TableAnythingElse(token);
        }
    }

    private bool TableAnythingElse(HtmlToken token)
    {
        Error("unexpected-token-in-table");
        _foster = true;
        var reprocess = InBody(token);
        _foster = false;
        return reprocess;
    }

    private bool TableStartTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "caption":
                ClearToTableContext();
                _formatting.Add(null);
                _ = InsertElement(token);
                _mode = HtmlInsertionMode.InCaption;
                return false;
            case "colgroup":
                ClearToTableContext();
                _ = InsertElement(token);
                _mode = HtmlInsertionMode.InColumnGroup;
                return false;
            case "col":
                ClearToTableContext();
                _ = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "colgroup" });
                _mode = HtmlInsertionMode.InColumnGroup;
                return true;
            case "tbody" or "tfoot" or "thead":
                ClearToTableContext();
                _ = InsertElement(token);
                _mode = HtmlInsertionMode.InTableBody;
                return false;
            case "td" or "th" or "tr":
                ClearToTableContext();
                _ = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "tbody" });
                _mode = HtmlInsertionMode.InTableBody;
                return true;
            case "table":
                Error("nested-table");
                if (!InScope("table", Scope.Table))
                {
                    return false;
                }

                PopUntil("table");
                ResetInsertionMode();
                return true;
            case "style" or "script" or "template":
                return InHead(token);
            case "input":
                if (!string.Equals(token.Attribute("type"), "hidden", StringComparison.OrdinalIgnoreCase))
                {
                    return TableAnythingElse(token);
                }

                Error("unexpected-hidden-input-in-table");
                InsertVoid(token);
                return false;
            case "form":
                Error("unexpected-form-in-table");
                // Browsers ignore the tag only for an open form, not for an open template (the standard says both).
                if (_form is not null && !HasOpen("template"))
                {
                    return false;
                }

                var form = InsertElement(token);
                if (!HasOpen("template"))
                {
                    _form = form;
                }

                _ = PopCurrent();
                return false;
            default:
                return TableAnythingElse(token);
        }
    }

    private bool TableEndTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "table":
                if (!InScope("table", Scope.Table))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                PopUntil("table");
                ResetInsertionMode();
                return false;
            case "body"
            or "caption"
            or "col"
            or "colgroup"
            or "html"
            or "tbody"
            or "td"
            or "tfoot"
            or "th"
            or "thead"
            or "tr":
                Error("unexpected-end-tag");
                return false;
            case "template":
                return InHead(token);
            default:
                return TableAnythingElse(token);
        }
    }

    private bool InTableText(HtmlToken token)
    {
        if (token.Kind == HtmlTokenKind.Character)
        {
            if (IsNullRun(token))
            {
                Error("unexpected-null-character");
            }
            else
            {
                _ = _pendingTableText.Append(token.Data);
            }

            return false;
        }

        var pending = _pendingTableText.ToString();
        _ = _pendingTableText.Clear();
        if (pending.Length > 0)
        {
            var allSpace = true;
            foreach (var c in pending)
            {
                if (!IsSpace(c))
                {
                    allSpace = false;
                    break;
                }
            }

            if (allSpace)
            {
                InsertCharacters(pending);
            }
            else
            {
                Error("unexpected-character-in-table");
                _foster = true;
                ReconstructFormatting();
                InsertCharacters(pending);
                _foster = false;
            }
        }

        _mode = _originalMode;
        return true;
    }

    private bool InCaption(HtmlToken token)
    {
        if (token.Kind == HtmlTokenKind.EndTag && token.Data == "caption")
        {
            _ = CloseCaption();
            return false;
        }

        if (
            (
                token.Kind == HtmlTokenKind.StartTag
                && token.Data
                    is "caption"
                        or "col"
                        or "colgroup"
                        or "tbody"
                        or "td"
                        or "tfoot"
                        or "th"
                        or "thead"
                        or "tr"
            ) || (token.Kind == HtmlTokenKind.EndTag && token.Data == "table")
        )
        {
            return CloseCaption();
        }

        if (
            token.Kind == HtmlTokenKind.EndTag
            && token.Data
                is "body"
                    or "col"
                    or "colgroup"
                    or "html"
                    or "tbody"
                    or "td"
                    or "tfoot"
                    or "th"
                    or "thead"
                    or "tr"
        )
        {
            Error("unexpected-end-tag");
            return false;
        }

        return InBody(token);
    }

    // Closes the caption; the result tells the caller whether the token that caused it is processed again.
    private bool CloseCaption()
    {
        if (!InScope("caption", Scope.Table))
        {
            Error("unexpected-end-tag");
            return false;
        }

        GenerateImpliedEndTags();
        if (!CurrentIs("caption"))
        {
            Error("unclosed-element-before-caption-end");
        }

        PopUntil("caption");
        ClearFormattingToMarker();
        _mode = HtmlInsertionMode.InTable;
        return true;
    }

    private bool InColumnGroup(HtmlToken token)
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
            case HtmlTokenKind.StartTag when token.Data == "col":
                InsertVoid(token);
                return false;
            case HtmlTokenKind.EndTag when token.Data == "colgroup":
                if (!CurrentIs("colgroup"))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                _ = PopCurrent();
                _mode = HtmlInsertionMode.InTable;
                return false;
            case HtmlTokenKind.EndTag when token.Data == "col":
                Error("unexpected-end-tag");
                return false;
            case HtmlTokenKind.StartTag when token.Data == "template":
            case HtmlTokenKind.EndTag when token.Data == "template":
                return InHead(token);
            case HtmlTokenKind.EndOfFile:
                return InBody(token);
            default:
                if (!CurrentIs("colgroup"))
                {
                    Error("unexpected-token-in-column-group");
                    return false;
                }

                _ = PopCurrent();
                _mode = HtmlInsertionMode.InTable;
                return true;
        }
    }

    private bool InTableBody(HtmlToken token)
    {
        if (token.Kind == HtmlTokenKind.StartTag)
        {
            switch (token.Data)
            {
                case "tr":
                    ClearToBodyContext();
                    _ = InsertElement(token);
                    _mode = HtmlInsertionMode.InRow;
                    return false;
                case "th" or "td":
                    Error("unexpected-cell-in-table-body");
                    ClearToBodyContext();
                    _ = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "tr" });
                    _mode = HtmlInsertionMode.InRow;
                    return true;
                case "caption" or "col" or "colgroup" or "tbody" or "tfoot" or "thead":
                    return CloseTableBody();
                default:
                    break;
            }
        }
        else if (token.Kind == HtmlTokenKind.EndTag)
        {
            switch (token.Data)
            {
                case "tbody" or "tfoot" or "thead":
                    if (!InScope(token.Data, Scope.Table))
                    {
                        Error("unexpected-end-tag");
                        return false;
                    }

                    ClearToBodyContext();
                    _ = PopCurrent();
                    _mode = HtmlInsertionMode.InTable;
                    return false;
                case "table":
                    return CloseTableBody();
                case "body" or "caption" or "col" or "colgroup" or "html" or "td" or "th" or "tr":
                    Error("unexpected-end-tag");
                    return false;
                default:
                    break;
            }
        }

        return InTable(token);
    }

    private bool CloseTableBody()
    {
        if (!InScope("tbody", Scope.Table) && !InScope("thead", Scope.Table) && !InScope("tfoot", Scope.Table))
        {
            Error("unexpected-token-in-table-body");
            return false;
        }

        ClearToBodyContext();
        _ = PopCurrent();
        _mode = HtmlInsertionMode.InTable;
        return true;
    }

    private bool InRow(HtmlToken token)
    {
        if (token.Kind == HtmlTokenKind.StartTag)
        {
            switch (token.Data)
            {
                case "th" or "td":
                    ClearToTableRowContext();
                    _ = InsertElement(token);
                    _mode = HtmlInsertionMode.InCell;
                    _formatting.Add(null);
                    return false;
                case "caption" or "col" or "colgroup" or "tbody" or "tfoot" or "thead" or "tr":
                    return CloseRow();
                default:
                    break;
            }
        }
        else if (token.Kind == HtmlTokenKind.EndTag)
        {
            switch (token.Data)
            {
                case "tr":
                    _ = CloseRow();
                    return false;
                case "table":
                    return CloseRow();
                case "tbody" or "tfoot" or "thead":
                    if (!InScope(token.Data, Scope.Table))
                    {
                        Error("unexpected-end-tag");
                        return false;
                    }

                    return CloseRow();
                case "body" or "caption" or "col" or "colgroup" or "html" or "td" or "th":
                    Error("unexpected-end-tag");
                    return false;
                default:
                    break;
            }
        }

        return InTable(token);
    }

    private bool CloseRow()
    {
        if (!InScope("tr", Scope.Table))
        {
            Error("unexpected-token-in-row");
            return false;
        }

        ClearToTableRowContext();
        _ = PopCurrent();
        _mode = HtmlInsertionMode.InTableBody;
        return true;
    }

    private bool InCell(HtmlToken token)
    {
        if (token.Kind == HtmlTokenKind.EndTag)
        {
            switch (token.Data)
            {
                case "td" or "th":
                    if (!InScope(token.Data, Scope.Table))
                    {
                        Error("unexpected-end-tag");
                        return false;
                    }

                    GenerateImpliedEndTags();
                    if (!CurrentIs(token.Data))
                    {
                        Error("unclosed-element-before-cell-end");
                    }

                    PopUntil(token.Data);
                    ClearFormattingToMarker();
                    _mode = HtmlInsertionMode.InRow;
                    return false;
                case "body" or "caption" or "col" or "colgroup" or "html":
                    Error("unexpected-end-tag");
                    return false;
                case "table" or "tbody" or "tfoot" or "thead" or "tr":
                    if (!InScope(token.Data, Scope.Table))
                    {
                        Error("unexpected-end-tag");
                        return false;
                    }

                    CloseCell();
                    return true;
                default:
                    break;
            }
        }
        else if (
            token.Kind == HtmlTokenKind.StartTag
            && token.Data is "caption" or "col" or "colgroup" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr"
        )
        {
            if (!InScope("td", Scope.Table) && !InScope("th", Scope.Table))
            {
                Error("unexpected-start-tag");
                return false;
            }

            CloseCell();
            return true;
        }

        return InBody(token);
    }

    private void CloseCell()
    {
        GenerateImpliedEndTags();
        if (!CurrentIs("td") && !CurrentIs("th"))
        {
            Error("unclosed-element-before-cell-end");
        }

        while (_open.Count > 0)
        {
            var node = PopCurrent();
            if (node.IsHtml("td") || node.IsHtml("th"))
            {
                break;
            }
        }

        ClearFormattingToMarker();
        _mode = HtmlInsertionMode.InRow;
    }

    private bool InSelect(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character:
                if (IsNullRun(token))
                {
                    Error("unexpected-null-character");
                    return false;
                }

                InsertCharacters(token.Data);
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.Doctype:
                Error("unexpected-doctype");
                return false;
            case HtmlTokenKind.StartTag:
                return SelectStartTag(token);
            case HtmlTokenKind.EndTag:
                return SelectEndTag(token);
            default:
                return InBody(token);
        }
    }

    private bool SelectStartTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "html":
                return InBody(token);
            case "option":
                CloseOpenItem();
                if (CurrentIs("option"))
                {
                    _ = PopCurrent();
                }

                _ = InsertElement(token);
                return false;
            case "optgroup":
                CloseOpenItem();
                if (CurrentIs("option"))
                {
                    _ = PopCurrent();
                }

                if (CurrentIs("optgroup"))
                {
                    _ = PopCurrent();
                }

                _ = InsertElement(token);
                return false;
            case "hr":
                // Browsers end the open item (option, optgroup, p, li, dd, dt) that the rule is in, which the implied end tags do.
                GenerateImpliedEndTags();
                InsertVoid(token);
                return false;
            case "select":
                Error("nested-select");
                if (InScope("select"))
                {
                    PopUntil("select");
                    ResetInsertionMode();
                }

                return false;
            case "input":
                Error("unexpected-start-tag-in-select");
                if (!InScope("select"))
                {
                    return false;
                }

                PopUntil("select");
                ResetInsertionMode();
                return true;
            case "script" or "template":
                return InHead(token);
            default:
                // The Living Standard lets any other start tag through to the rules for the body, so a select can hold markup.
                return InBody(token);
        }
    }

    // Browsers end an open p, list item, or ruby annotation that an option or optgroup starts in, as for an hr.
    private void CloseOpenItem()
    {
        while (
            _open.Count > 0
            && Current.NamespaceUri == HtmlNames.Html
            && Current.Name is "p" or "li" or "dd" or "dt" or "rb" or "rp" or "rt" or "rtc"
        )
        {
            _ = PopCurrent();
        }
    }

    private bool SelectEndTag(HtmlToken token)
    {
        switch (token.Data)
        {
            case "optgroup":
                if (CurrentIs("option") && _open.Count > 1 && _open[_open.Count - 2].IsHtml("optgroup"))
                {
                    _ = PopCurrent();
                }

                if (CurrentIs("optgroup"))
                {
                    _ = PopCurrent();
                }
                else
                {
                    Error("unexpected-end-tag");
                }

                return false;
            case "option":
                if (CurrentIs("option"))
                {
                    _ = PopCurrent();
                }
                else
                {
                    Error("unexpected-end-tag");
                }

                return false;
            case "select":
                if (!InScope("select"))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                PopUntil("select");
                ResetInsertionMode();
                return false;
            case "template":
                return InHead(token);
            default:
                return InBody(token);
        }
    }

    private bool InSelectInTable(HtmlToken token)
    {
        if (
            token.Kind == HtmlTokenKind.StartTag
            && token.Data is "caption" or "table" or "tbody" or "tfoot" or "thead" or "tr" or "td" or "th"
        )
        {
            Error("unexpected-table-start-tag-in-select");
            PopUntil("select");
            ResetInsertionMode();
            return true;
        }

        if (
            token.Kind == HtmlTokenKind.EndTag
            && token.Data is "caption" or "table" or "tbody" or "tfoot" or "thead" or "tr" or "td" or "th"
        )
        {
            Error("unexpected-table-end-tag-in-select");
            if (!InScope(token.Data, Scope.Table))
            {
                return false;
            }

            PopUntil("select");
            ResetInsertionMode();
            return true;
        }

        return InSelect(token);
    }

    private bool InTemplate(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character:
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.Doctype:
                return InBody(token);
            case HtmlTokenKind.StartTag:
                switch (token.Data)
                {
                    case "base"
                    or "basefont"
                    or "bgsound"
                    or "link"
                    or "meta"
                    or "noframes"
                    or "script"
                    or "style"
                    or "template"
                    or "title":
                        return InHead(token);
                    case "caption" or "colgroup" or "tbody" or "tfoot" or "thead":
                        SwitchTemplateMode(HtmlInsertionMode.InTable);
                        return true;
                    case "col":
                        SwitchTemplateMode(HtmlInsertionMode.InColumnGroup);
                        return true;
                    case "tr":
                        SwitchTemplateMode(HtmlInsertionMode.InTableBody);
                        return true;
                    case "td" or "th":
                        SwitchTemplateMode(HtmlInsertionMode.InRow);
                        return true;
                    default:
                        SwitchTemplateMode(HtmlInsertionMode.InBody);
                        return true;
                }

            case HtmlTokenKind.EndTag:
                if (token.Data == "template")
                {
                    return InHead(token);
                }

                Error("unexpected-end-tag");
                return false;
            default:
                if (!HasOpen("template"))
                {
                    _stopped = true;
                    return false;
                }

                Error("eof-in-template");
                PopUntil("template");
                ClearFormattingToMarker();
                if (_templateModes.Count > 0)
                {
                    _templateModes.RemoveAt(_templateModes.Count - 1);
                }

                ResetInsertionMode();
                return true;
        }
    }

    private void SwitchTemplateMode(HtmlInsertionMode mode)
    {
        if (_templateModes.Count > 0)
        {
            _templateModes.RemoveAt(_templateModes.Count - 1);
        }

        _templateModes.Add(mode);
        _mode = mode;
    }
}
