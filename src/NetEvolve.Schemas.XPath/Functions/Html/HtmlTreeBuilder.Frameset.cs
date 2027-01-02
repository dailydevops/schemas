namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>The rules of frameset documents: the insertion modes "in frameset", "after frameset" and "after after frameset" (WHATWG HTML, 13.2.6.4).</summary>
internal sealed partial class HtmlTreeBuilder
{
    // A frameset start tag in the body replaces the body, as long as the body holds nothing that counts as content.
    private void FramesetInBody(HtmlToken token)
    {
        Error("unexpected-frameset-start-tag");
        if (!_framesetOk || _open.Count < 2 || !_open[1].IsHtml("body"))
        {
            return;
        }

        _open[1].Detach();
        while (_open.Count > 1)
        {
            _ = PopCurrent();
        }

        _ = InsertElement(token);
        _mode = HtmlInsertionMode.InFrameset;
    }

    private bool InFrameset(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.StartTag when token.Data == "frameset":
                _ = InsertElement(token);
                return false;
            case HtmlTokenKind.StartTag when token.Data == "frame":
                InsertVoid(token);
                return false;
            case HtmlTokenKind.EndTag when token.Data == "frameset" && _open.Count > 1:
                _ = PopCurrent();
                if (!CurrentIs("frameset"))
                {
                    _mode = HtmlInsertionMode.AfterFrameset;
                }

                return false;
            case HtmlTokenKind.EndOfFile:
                if (_open.Count > 1)
                {
                    Error("eof-in-frameset");
                }

                _stopped = true;
                return false;
            default:
                return FramesetCommon(token);
        }
    }

    private bool AfterFrameset(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.EndTag when token.Data == "html":
                _mode = HtmlInsertionMode.AfterAfterFrameset;
                return false;
            case HtmlTokenKind.EndOfFile:
                _stopped = true;
                return false;
            default:
                return FramesetCommon(token);
        }
    }

    private bool AfterAfterFrameset(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Comment:
                InsertComment(token, _document);
                return false;
            case HtmlTokenKind.Doctype:
                return InBody(token);
            case HtmlTokenKind.Character when IsSpaceRun(token):
                return InBody(token);
            case HtmlTokenKind.EndOfFile:
                _stopped = true;
                return false;
            case HtmlTokenKind.StartTag when token.Data is "html" or "noframes":
                return FramesetCommon(token);
            default:
                Error("unexpected-token-after-frameset");
                return false;
        }
    }

    // White space, comments, html and noframes are the same in the frameset modes; anything else is an error and is ignored.
    private bool FramesetCommon(HtmlToken token)
    {
        switch (token.Kind)
        {
            case HtmlTokenKind.Character when IsSpaceRun(token):
                InsertCharacters(token.Data);
                return false;
            case HtmlTokenKind.Comment:
                InsertComment(token);
                return false;
            case HtmlTokenKind.StartTag when token.Data == "html":
                return InBody(token);
            case HtmlTokenKind.StartTag when token.Data == "noframes":
                return InHead(token);
            default:
                Error("unexpected-token-in-frameset");
                return false;
        }
    }
}
