namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Collections.Generic;

/// <summary>The rules of the insertion mode "in body", the active formatting elements, and the adoption agency algorithm (WHATWG HTML, 13.2.6.4.7).</summary>
internal sealed partial class HtmlTreeBuilder
{
    private bool InBody(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character:
                if (IsNullRun(token))
                {
                    Error("unexpected-null-character");
                    return false;
                }

                ReconstructFormatting();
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
                return BodyStartTag(token);
            case HtmlTokenKind.EndTag:
                return BodyEndTag(token);
            default:
                return BodyEndOfFile();
        }
    }

    private bool BodyEndOfFile()
    {
        if (_templateModes.Count > 0)
        {
            return InTemplate(new HtmlToken(HtmlTokenKind.EndOfFile));
        }

        foreach (var node in _open)
        {
            if (
                !(
                    node.NamespaceUri == HtmlNames.Html
                    && node.Name
                        is "dd"
                            or "dt"
                            or "li"
                            or "optgroup"
                            or "option"
                            or "p"
                            or "rb"
                            or "rp"
                            or "rt"
                            or "rtc"
                            or "tbody"
                            or "td"
                            or "tfoot"
                            or "th"
                            or "thead"
                            or "tr"
                            or "body"
                            or "html"
                )
            )
            {
                Error("eof-with-open-elements");
                break;
            }
        }

        _stopped = true;
        return false;
    }

    private bool BodyStartTag(HtmlToken token)
    {
        var name = token.Data;
        switch (name)
        {
            case "html":
                Error("unexpected-html-start-tag");
                if (!HasOpen("template"))
                {
                    AddMissingAttributes(_open[0], token);
                }

                return false;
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
            case "body":
                Error("unexpected-body-start-tag");
                if (_open.Count > 1 && _open[1].IsHtml("body") && !HasOpen("template"))
                {
                    _framesetOk = false;
                    AddMissingAttributes(_open[1], token);
                }

                return false;
            case "frameset":
                Error("frameset-not-supported");
                return false;
            case "address"
            or "article"
            or "aside"
            or "blockquote"
            or "center"
            or "details"
            or "dialog"
            or "dir"
            or "div"
            or "dl"
            or "fieldset"
            or "figcaption"
            or "figure"
            or "footer"
            or "header"
            or "hgroup"
            or "main"
            or "menu"
            or "nav"
            or "ol"
            or "p"
            or "search"
            or "section"
            or "summary"
            or "ul":
                ClosePIfInButtonScope();
                _ = InsertElement(token);
                return false;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                ClosePIfInButtonScope();
                if (Current.NamespaceUri == HtmlNames.Html && IsHeading(Current.Name))
                {
                    Error("nested-heading");
                    _ = PopCurrent();
                }

                _ = InsertElement(token);
                return false;
            case "pre" or "listing":
                ClosePIfInButtonScope();
                _ = InsertElement(token);
                _skipNewline = true;
                _framesetOk = false;
                return false;
            case "form":
                if (_form is not null && !HasOpen("template"))
                {
                    Error("nested-form");
                    return false;
                }

                ClosePIfInButtonScope();
                var form = InsertElement(token);
                if (!HasOpen("template"))
                {
                    _form = form;
                }

                return false;
            case "li":
                ListItem(token, "li");
                return false;
            case "dd" or "dt":
                ListItem(token, "dd", "dt");
                return false;
            case "plaintext":
                ClosePIfInButtonScope();
                _ = InsertElement(token);
                _tokenizer.State = HtmlTokenizerState.Plaintext;
                return false;
            case "button":
                if (InScope("button"))
                {
                    Error("nested-button");
                    GenerateImpliedEndTags();
                    PopUntil("button");
                }

                ReconstructFormatting();
                _ = InsertElement(token);
                _framesetOk = false;
                return false;
            case "a":
                AnchorStart(token);
                return false;
            case "b"
            or "big"
            or "code"
            or "em"
            or "font"
            or "i"
            or "s"
            or "small"
            or "strike"
            or "strong"
            or "tt"
            or "u":
                ReconstructFormatting();
                PushFormatting(InsertElement(token));
                return false;
            case "nobr":
                ReconstructFormatting();
                if (InScope("nobr"))
                {
                    Error("nested-nobr");
                    _ = AdoptionAgency("nobr");
                    ReconstructFormatting();
                }

                PushFormatting(InsertElement(token));
                return false;
            case "applet" or "marquee" or "object":
                ReconstructFormatting();
                _ = InsertElement(token);
                _formatting.Add(null);
                _framesetOk = false;
                return false;
            case "table":
                if (!_quirks)
                {
                    ClosePIfInButtonScope();
                }

                _ = InsertElement(token);
                _framesetOk = false;
                _mode = HtmlInsertionMode.InTable;
                return false;
            case "area" or "br" or "embed" or "img" or "keygen" or "wbr":
                ReconstructFormatting();
                InsertVoid(token);
                _framesetOk = false;
                return false;
            case "input":
                ReconstructFormatting();
                InsertVoid(token);
                if (!string.Equals(token.Attribute("type"), "hidden", StringComparison.OrdinalIgnoreCase))
                {
                    _framesetOk = false;
                }

                return false;
            case "param" or "source" or "track":
                InsertVoid(token);
                return false;
            case "hr":
                ClosePIfInButtonScope();
                InsertVoid(token);
                _framesetOk = false;
                return false;
            case "image":
                Error("image-start-tag");
                token.Data = "img";
                return true;
            case "textarea":
                _ = InsertElement(token);
                _skipNewline = true;
                _tokenizer.State = HtmlTokenizerState.RcData;
                _originalMode = _mode;
                _framesetOk = false;
                _mode = HtmlInsertionMode.Text;
                return false;
            case "xmp":
                ClosePIfInButtonScope();
                ReconstructFormatting();
                _framesetOk = false;
                GenericText(token, HtmlTokenizerState.RawText);
                return false;
            case "iframe":
                _framesetOk = false;
                GenericText(token, HtmlTokenizerState.RawText);
                return false;
            case "noembed":
                GenericText(token, HtmlTokenizerState.RawText);
                return false;
            case "select":
                ReconstructFormatting();
                _ = InsertElement(token);
                _framesetOk = false;
                _mode = _mode
                    is HtmlInsertionMode.InTable
                        or HtmlInsertionMode.InCaption
                        or HtmlInsertionMode.InTableBody
                        or HtmlInsertionMode.InRow
                        or HtmlInsertionMode.InCell
                    ? HtmlInsertionMode.InSelectInTable
                    : HtmlInsertionMode.InSelect;
                return false;
            case "optgroup" or "option":
                if (CurrentIs("option"))
                {
                    _ = PopCurrent();
                }

                ReconstructFormatting();
                _ = InsertElement(token);
                return false;
            case "rb" or "rtc":
                if (InScope("ruby"))
                {
                    GenerateImpliedEndTags();
                    if (!CurrentIs("ruby"))
                    {
                        Error("unexpected-ruby-start-tag");
                    }
                }

                _ = InsertElement(token);
                return false;
            case "rp" or "rt":
                if (InScope("ruby"))
                {
                    GenerateImpliedEndTags("rtc");
                    if (!CurrentIs("rtc") && !CurrentIs("ruby"))
                    {
                        Error("unexpected-ruby-start-tag");
                    }
                }

                _ = InsertElement(token);
                return false;
            case "math":
                ReconstructFormatting();
                ForeignRoot(token, HtmlNames.MathMl);
                return false;
            case "svg":
                ReconstructFormatting();
                ForeignRoot(token, HtmlNames.Svg);
                return false;
            case "caption"
            or "col"
            or "colgroup"
            or "frame"
            or "head"
            or "tbody"
            or "td"
            or "tfoot"
            or "th"
            or "thead"
            or "tr":
                Error("unexpected-start-tag");
                return false;
            default:
                ReconstructFormatting();
                _ = InsertElement(token);
                return false;
        }
    }

    private void ForeignRoot(HtmlToken token, string namespaceUri)
    {
        _ = InsertElement(token, namespaceUri);
        _acknowledged = true;
        if (token.SelfClosing)
        {
            _ = PopCurrent();
        }
    }

    private static void AddMissingAttributes(HtmlNode element, HtmlToken token)
    {
        foreach (var attribute in token.Attributes)
        {
            var present = false;
            foreach (var existing in element.Attributes)
            {
                if (existing.Name == attribute.Name)
                {
                    present = true;
                    break;
                }
            }

            if (!present)
            {
                element.Attributes.Add(attribute);
            }
        }
    }

    // The start tags li, dd, and dt: they close an open item of their own kind (13.2.6.4.7).
    private void ListItem(HtmlToken token, string first, string? second = null)
    {
        _framesetOk = false;
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            if (node.IsHtml(first) || (second is not null && node.IsHtml(second)))
            {
                GenerateImpliedEndTags(node.Name);
                if (!CurrentIs(node.Name))
                {
                    Error("unclosed-element-before-list-item");
                }

                PopUntil(node.Name);
                break;
            }

            if (IsSpecial(node) && !(node.NamespaceUri == HtmlNames.Html && node.Name is "address" or "div" or "p"))
            {
                break;
            }
        }

        ClosePIfInButtonScope();
        _ = InsertElement(token);
    }

    private void AnchorStart(HtmlToken token)
    {
        for (var i = _formatting.Count - 1; i >= 0; i--)
        {
            if (_formatting[i] is not { } entry)
            {
                break;
            }

            if (entry.Element.IsHtml("a"))
            {
                Error("nested-anchor");
                _ = AdoptionAgency("a");
                RemoveFormatting(entry.Element);
                RemoveOpen(entry.Element);
                break;
            }
        }

        ReconstructFormatting();
        PushFormatting(InsertElement(token));
    }

    private bool BodyEndTag(HtmlToken token)
    {
        var name = token.Data;
        switch (name)
        {
            case "template":
                return InHead(token);
            case "body":
                if (!InScope("body"))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                CheckClosedAtBodyEnd();
                _mode = HtmlInsertionMode.AfterBody;
                return false;
            case "html":
                if (!InScope("body"))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                CheckClosedAtBodyEnd();
                _mode = HtmlInsertionMode.AfterBody;
                return true;
            case "address"
            or "article"
            or "aside"
            or "blockquote"
            or "button"
            or "center"
            or "details"
            or "dialog"
            or "dir"
            or "div"
            or "dl"
            or "fieldset"
            or "figcaption"
            or "figure"
            or "footer"
            or "header"
            or "hgroup"
            or "listing"
            or "main"
            or "menu"
            or "nav"
            or "ol"
            or "pre"
            or "search"
            or "section"
            or "summary"
            or "ul":
                CloseElement(name, Scope.Default);
                return false;
            case "form":
                CloseForm();
                return false;
            case "p":
                if (!InScope("p", Scope.Button))
                {
                    Error("unexpected-end-tag");
                    _ = InsertElement(new HtmlToken(HtmlTokenKind.StartTag) { Data = "p" });
                }

                ClosePElement();
                return false;
            case "li":
                CloseElement("li", Scope.ListItem, "li");
                return false;
            case "dd" or "dt":
                CloseElement(name, Scope.Default, name);
                return false;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                if (!HeadingInScope())
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                GenerateImpliedEndTags();
                if (!CurrentIs(name))
                {
                    Error("unclosed-element-before-heading-end");
                }

                PopUntilHeading();
                return false;
            case "a"
            or "b"
            or "big"
            or "code"
            or "em"
            or "font"
            or "i"
            or "nobr"
            or "s"
            or "small"
            or "strike"
            or "strong"
            or "tt"
            or "u":
                if (!AdoptionAgency(name))
                {
                    AnyOtherEndTag(name);
                }

                return false;
            case "applet" or "marquee" or "object":
                if (!InScope(name))
                {
                    Error("unexpected-end-tag");
                    return false;
                }

                GenerateImpliedEndTags();
                if (!CurrentIs(name))
                {
                    Error("unclosed-element-before-end-tag");
                }

                PopUntil(name);
                ClearFormattingToMarker();
                return false;
            case "br":
                Error("end-tag-br");
                return BodyStartTag(new HtmlToken(HtmlTokenKind.StartTag) { Data = "br" });
            default:
                AnyOtherEndTag(name);
                return false;
        }
    }

    private void CheckClosedAtBodyEnd()
    {
        foreach (var node in _open)
        {
            if (
                !(
                    node.NamespaceUri == HtmlNames.Html
                    && node.Name
                        is "dd"
                            or "dt"
                            or "li"
                            or "optgroup"
                            or "option"
                            or "p"
                            or "rb"
                            or "rp"
                            or "rt"
                            or "rtc"
                            or "tbody"
                            or "td"
                            or "tfoot"
                            or "th"
                            or "thead"
                            or "tr"
                            or "body"
                            or "html"
                )
            )
            {
                Error("element-open-at-body-end");
                return;
            }
        }
    }

    // The end tags of the block elements, li, dd, and dt: the element must be in scope, and its implied end tags are generated.
    private void CloseElement(string name, Scope scope, string? exceptImplied = null)
    {
        if (!InScope(name, scope))
        {
            Error("unexpected-end-tag");
            return;
        }

        GenerateImpliedEndTags(exceptImplied);
        if (!CurrentIs(name))
        {
            Error("unclosed-element-before-end-tag");
        }

        PopUntil(name);
    }

    private void CloseForm()
    {
        if (!HasOpen("template"))
        {
            var node = _form;
            _form = null;
            if (node is null || !NodeInScope(node))
            {
                Error("unexpected-end-tag");
                return;
            }

            GenerateImpliedEndTags();
            if (!ReferenceEquals(Current, node))
            {
                Error("unclosed-element-before-form-end");
            }

            RemoveOpen(node);
            return;
        }

        if (!InScope("form"))
        {
            Error("unexpected-end-tag");
            return;
        }

        GenerateImpliedEndTags();
        if (!CurrentIs("form"))
        {
            Error("unclosed-element-before-form-end");
        }

        PopUntil("form");
    }

    private void AnyOtherEndTag(string name)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var node = _open[i];
            if (node.IsHtml(name))
            {
                GenerateImpliedEndTags(name);
                if (!ReferenceEquals(node, Current))
                {
                    Error("unclosed-element-before-end-tag");
                }

                PopUntilNode(node);
                return;
            }

            if (IsSpecial(node))
            {
                Error("unexpected-end-tag");
                return;
            }
        }
    }

    private static bool IsSpecial(HtmlNode node) =>
        node.NamespaceUri == HtmlNames.Html ? HtmlNames.Special.Contains(node.Name) : IsForeignSpecial(node);

    private static bool IsForeignSpecial(HtmlNode node) =>
        node.NamespaceUri == HtmlNames.MathMl
            ? node.Name is "mi" or "mo" or "mn" or "ms" or "mtext" or "annotation-xml"
            : node.NamespaceUri == HtmlNames.Svg && node.Name is "foreignObject" or "desc" or "title";

    // ---- The list of active formatting elements (13.2.4.3) ----

    private void ClearFormattingToMarker()
    {
        while (_formatting.Count > 0)
        {
            var entry = _formatting[_formatting.Count - 1];
            _formatting.RemoveAt(_formatting.Count - 1);
            if (entry is null)
            {
                return;
            }
        }
    }

    private void RemoveFormatting(HtmlNode element)
    {
        var index = FormattingIndex(element);
        if (index >= 0)
        {
            _formatting.RemoveAt(index);
        }
    }

    private int FormattingIndex(HtmlNode element)
    {
        for (var i = _formatting.Count - 1; i >= 0; i--)
        {
            if (_formatting[i] is { } entry && ReferenceEquals(entry.Element, element))
            {
                return i;
            }
        }

        return -1;
    }

    // The Noah's Ark clause: three elements with the same name, namespace, and attributes are the most that the list holds after a marker.
    private void PushFormatting(HtmlNode element)
    {
        var same = 0;
        var earliest = -1;
        for (var i = _formatting.Count - 1; i >= 0; i--)
        {
            if (_formatting[i] is not { } entry)
            {
                break;
            }

            if (SameFormatting(entry.Element, element))
            {
                same++;
                earliest = i;
            }
        }

        if (same >= 3)
        {
            _formatting.RemoveAt(earliest);
        }

        _formatting.Add(new FormattingEntry(element));
    }

    private static bool SameFormatting(HtmlNode left, HtmlNode right)
    {
        if (
            left.Name != right.Name
            || left.NamespaceUri != right.NamespaceUri
            || left.Attributes.Count != right.Attributes.Count
        )
        {
            return false;
        }

        foreach (var attribute in left.Attributes)
        {
            var found = false;
            foreach (var other in right.Attributes)
            {
                if (other.Name == attribute.Name && other.Value == attribute.Value)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    private void ReconstructFormatting()
    {
        if (_formatting.Count == 0)
        {
            return;
        }

        var index = _formatting.Count - 1;
        if (_formatting[index] is not { } last || IsOpen(last.Element))
        {
            return;
        }

        while (index > 0)
        {
            var previous = _formatting[index - 1];
            if (previous is null || IsOpen(previous.Element))
            {
                break;
            }

            index--;
        }

        for (; index < _formatting.Count; index++)
        {
            var entry = _formatting[index]!;
            var clone = Clone(entry.Element);
            var (parent, before) = InsertionPoint();
            parent.InsertBefore(clone, before);
            Push(clone);
            entry.Element = clone;
        }
    }

    private static HtmlNode Clone(HtmlNode element)
    {
        var clone = new HtmlNode(HtmlNodeKind.Element) { Name = element.Name, NamespaceUri = element.NamespaceUri };
        clone.Attributes.AddRange(element.Attributes);
        return clone;
    }

    // The adoption agency algorithm; false means that the caller treats the tag as an "any other end tag" (13.2.6.4.7).
    private bool AdoptionAgency(string subject)
    {
        if (CurrentIs(subject) && FormattingIndex(Current) < 0)
        {
            _ = PopCurrent();
            return true;
        }

        for (var outer = 0; outer < 8; outer++)
        {
            var formattingIndex = -1;
            for (var i = _formatting.Count - 1; i >= 0; i--)
            {
                if (_formatting[i] is not { } entry)
                {
                    break;
                }

                if (entry.Element.IsHtml(subject))
                {
                    formattingIndex = i;
                    break;
                }
            }

            if (formattingIndex < 0)
            {
                return false;
            }

            var formatting = _formatting[formattingIndex]!.Element;
            if (!IsOpen(formatting))
            {
                Error("adoption-agency-element-not-open");
                _formatting.RemoveAt(formattingIndex);
                return true;
            }

            if (!NodeInScope(formatting))
            {
                Error("adoption-agency-element-not-in-scope");
                return true;
            }

            if (!ReferenceEquals(formatting, Current))
            {
                Error("adoption-agency-element-not-current");
            }

            var stackIndex = OpenIndex(formatting);
            HtmlNode? furthest = null;
            for (var i = stackIndex + 1; i < _open.Count; i++)
            {
                if (IsSpecial(_open[i]))
                {
                    furthest = _open[i];
                    break;
                }
            }

            if (furthest is null)
            {
                PopUntilNode(formatting);
                _formatting.RemoveAt(formattingIndex);
                return true;
            }

            AdoptionRound(formatting, furthest, formattingIndex);
        }

        return true;
    }

    private int OpenIndex(HtmlNode node)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_open[i], node))
            {
                return i;
            }
        }

        return -1;
    }

    private void AdoptionRound(HtmlNode formatting, HtmlNode furthest, int formattingIndex)
    {
        var commonAncestor = _open[OpenIndex(formatting) - 1];
        var bookmark = formattingIndex;
        var node = furthest;
        var lastNode = furthest;
        var nodeIndex = OpenIndex(furthest);
        var inner = 0;
        while (true)
        {
            inner++;
            nodeIndex--;
            node = _open[nodeIndex];
            if (ReferenceEquals(node, formatting))
            {
                break;
            }

            var listIndex = FormattingIndex(node);
            if (inner > 3 && listIndex >= 0)
            {
                _formatting.RemoveAt(listIndex);
                if (listIndex < bookmark)
                {
                    bookmark--;
                }

                listIndex = -1;
            }

            if (listIndex < 0)
            {
                _open.RemoveAt(nodeIndex);
                continue;
            }

            var replacement = Clone(node);
            _formatting[listIndex]!.Element = replacement;
            _open[nodeIndex] = replacement;
            node = replacement;
            if (ReferenceEquals(lastNode, furthest))
            {
                bookmark = listIndex + 1;
            }

            node.Append(lastNode);
            lastNode = node;
        }

        var (parent, before) = InsertionPoint(commonAncestor);
        parent.InsertBefore(lastNode, before);

        var fresh = Clone(formatting);
        var moved = furthest.Children.ToArray();
        foreach (var child in moved)
        {
            fresh.Append(child);
        }

        furthest.Append(fresh);

        var oldIndex = FormattingIndex(formatting);
        if (oldIndex >= 0)
        {
            _formatting.RemoveAt(oldIndex);
            if (oldIndex < bookmark)
            {
                bookmark--;
            }
        }

        if (bookmark > _formatting.Count)
        {
            bookmark = _formatting.Count;
        }

        _formatting.Insert(bookmark, new FormattingEntry(fresh));
        RemoveOpen(formatting);
        _open.Insert(OpenIndex(furthest) + 1, fresh);
    }
}
