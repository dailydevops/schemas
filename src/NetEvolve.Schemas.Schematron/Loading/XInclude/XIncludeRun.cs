namespace NetEvolve.Schemas.Schematron.Loading.XInclude;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;

/// <summary>
/// The state of one resolution: a sink between the traversal of a document and a tree builder. It forwards every event, except
/// that an <c>xi:include</c> element, which it reads, is replaced by the content of its resource, or by its <c>xi:fallback</c>
/// content when the resource cannot be used (see <see cref="XIncludeResolver"/>).
/// </summary>
internal sealed class XIncludeRun : IXmlAttributeInfoSink, IDisposable
{
    private const string XIncludeNamespace = "http://www.w3.org/2001/XInclude";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    // Each nested include costs a few stack frames, so the nesting is capped apart from MaxDepth, which can be raised to the
    // ceiling. The path holds the root document too, hence the cap counts the includes below it.
    // The value is the default MaxDepth: the nesting of a document within the default limits is never refused by it.
    private const int MaxIncludeNesting = 256;
    private const int MinElementLength = 4;

    private readonly XIncludeResolver _owner;
    private readonly IProblemSink _problems;
    private readonly CancellationToken _cancellationToken;
    private readonly XmlTreeBuilder _builder;
    private readonly List<Frame> _stack = [];
    private readonly List<string> _path = [];
    private readonly XmlSymbol _xiNamespace;
    private readonly XmlSymbol _includeName;
    private readonly XmlSymbol _fallbackName;
    private readonly XmlSymbol _xmlNamespace;
    private readonly XmlSymbol _baseName;
    private readonly XmlSymbol _langName;
    private readonly XmlSymbol _hrefName;
    private readonly XmlSymbol _parseName;
    private readonly XmlSymbol _xpointerName;
    private readonly XmlSymbol _encodingName;
    private readonly XmlSymbol _acceptName;
    private readonly XmlSymbol _acceptLanguageName;
    private readonly XmlName _xmlBase;
    private readonly XmlName _xmlLang;
    private readonly List<XmlNode> _active = [];
    private XmlNode _source;
    private string? _base;
    private string? _sourceBase;
    private Uri? _includingBase;
    private string _includingLang = string.Empty;
    private int _documentBase;
    private int _skip;
    private int _depth;
    private long _splicedElements;
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _heldDeclarations = [];
    private readonly List<(XmlName Name, string Value, DtdAttributeType? Type, bool IsSpecified)> _heldAttributes = [];
    private LastPut _lastPut;
    private IncludeState? _carrier;
    private bool _failed;
    private bool _baseSeen;
    private bool _langSeen;
    private bool _positionFixed;
    private XmlPosition _fixedPosition;

    internal XIncludeRun(
        XIncludeResolver owner,
        IProblemSink problems,
        string? systemId,
        Uri? documentUri,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(problems);

        _owner = owner;
        _problems = problems;
        _base = systemId;
        _cancellationToken = cancellationToken;
        _builder = new XmlTreeBuilder(null, documentUri);
        var names = _builder.Names;
        _xiNamespace = names.Intern(XIncludeNamespace.AsSpan());
        _includeName = names.Intern("include".AsSpan());
        _fallbackName = names.Intern("fallback".AsSpan());
        _xmlNamespace = names.Intern(XmlNamespace.AsSpan());
        _baseName = names.Intern("base".AsSpan());
        _langName = names.Intern("lang".AsSpan());
        _hrefName = names.Intern("href".AsSpan());
        _parseName = names.Intern("parse".AsSpan());
        _xpointerName = names.Intern("xpointer".AsSpan());
        _encodingName = names.Intern("encoding".AsSpan());
        _acceptName = names.Intern("accept".AsSpan());
        _acceptLanguageName = names.Intern("accept-language".AsSpan());
        _xmlBase = names.Intern("xml".AsSpan(), "base".AsSpan(), XmlNamespace.AsSpan());
        _xmlLang = names.Intern("xml".AsSpan(), "lang".AsSpan(), XmlNamespace.AsSpan());
    }

    public XmlNameTable Names => _builder.Names;

    internal bool Run(XmlNode document, out XmlNode result, List<string>? outerPath = null)
    {
        if (outerPath is not null)
        {
            _path.AddRange(outerPath);
        }

        if (_base is not null)
        {
            _path.Add(_base);
        }

        _source = document;
        _sourceBase = _base;
        XmlTreePump.Pump(document, this);
        if (_failed)
        {
            result = default;
            return false;
        }

        result = _builder.Complete().Document;
        return true;
    }

    public void Dispose() => _builder.Dispose();

    public void StartDocument(in XmlDeclaration declaration) => _builder.StartDocument(in declaration);

    public void EndDocument()
    {
        if (!_failed)
        {
            _builder.EndDocument();
        }
    }

    public void Doctype(in XmlDoctypeInfo doctype)
    {
        // The document type declaration of a pumped model is never reported; included ones are dropped.
    }

    public void StartElement(XmlName name, XmlPosition position)
    {
        _lastPut = LastPut.None;
        if (_failed)
        {
            return;
        }

        if (_skip > 0)
        {
            _skip++;
            return;
        }

        if (name.NamespaceUri == _xiNamespace)
        {
            StartXInclude(name.Local, position);
        }
        else if (IsSuppressed())
        {
            _skip = 1;
        }
        else
        {
            Forward(name, position);
        }
    }

    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        _lastPut = LastPut.None;
        if (_failed || _skip > 0)
        {
            return;
        }

        if (_stack.Count > 0 && Top.Kind is FrameKind.Include or FrameKind.Fallback)
        {
            // The declarations of xi:include and xi:fallback are dropped with them, but fallback content inherits them.
            // The default namespace and the XInclude namespace are not carried.
            if (!prefix.IsEmpty && uri != _xiNamespace)
            {
                Top.Include?.Declare(prefix, uri);
            }
        }
        else if (Forwarding())
        {
            if (_carrier is null)
            {
                _builder.NamespaceDeclaration(prefix, uri);
            }
            else
            {
                _heldDeclarations.Add((prefix, uri));
            }
        }
    }

    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        _lastPut = LastPut.None;
        if (_failed || _skip > 0)
        {
            return;
        }

        var top = Top;
        if (
            name.Local == _langName
            && name.NamespaceUri == _xmlNamespace
            && top.Kind is FrameKind.Include or FrameKind.Plain
        )
        {
            _stack[_stack.Count - 1] = top.WithLang(value.ToString());
            if (top.Kind == FrameKind.Plain)
            {
                _langSeen = true;
                PutAttribute(name, value);
            }

            return;
        }

        var isBase = name.Local == _baseName && name.NamespaceUri == _xmlNamespace;
        if (isBase && top.Kind is FrameKind.Include or FrameKind.Plain)
        {
            // The xml:base of an element, an xi:include included, is resolved against the base of its parent.
            var resolved = UriReference.Resolve(value.ToString(), EffectiveBase(_stack.Count - 2)).Uri
                ?? value.ToString();
            _stack[_stack.Count - 1] = top.WithBase(resolved);
            if (top.Kind == FrameKind.Plain)
            {
                _baseSeen = true;
                // The xml:base of an included top-level element is relative to the including document.
                PutAttribute(name, top.FixBase ? RelativeToIncluding(resolved).AsSpan() : value);
            }
        }
        else if (top.Kind == FrameKind.Include)
        {
            Collect(top.Include!, name, value);
        }
        else if (top.Kind == FrameKind.Plain)
        {
            PutAttribute(name, value);
        }
    }

    private void PutAttribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_carrier is null)
        {
            _builder.Attribute(name, value);
            _lastPut = LastPut.Builder;
        }
        else
        {
            _heldAttributes.Add((name, value.ToString(), null, true));
            _lastPut = LastPut.Held;
        }
    }

    /// <summary>Passes the declaration facts of the attribute that was written last on to the tree; an attribute that was dropped has none.</summary>
    public void AttributeInfo(in ValidationAttributeInfo attribute)
    {
        switch (_lastPut)
        {
            case LastPut.Builder:
                _builder.AttributeInfo(in attribute);
                break;
            case LastPut.Held when _heldAttributes.Count > 0:
                var last = _heldAttributes.Count - 1;
                _heldAttributes[last] = (
                    _heldAttributes[last].Name,
                    _heldAttributes[last].Value,
                    attribute.DeclaredType,
                    attribute.IsSpecified
                );
                break;
            case LastPut.None:
            default:
                break;
        }
    }

    private enum LastPut
    {
        None,
        Builder,
        Held,
    }

    /// <summary>
    /// Writes the held start tag of a top-level element of fallback content: the declarations of <c>xi:include</c> and
    /// <c>xi:fallback</c> come first, unless the content declares the prefix itself, then the held declarations and attributes.
    /// </summary>
    private void FlushHeldTag()
    {
        var carrier = _carrier!;
        _carrier = null;
        foreach (var (prefix, uri) in carrier.Declarations)
        {
            if (!IsHeld(prefix))
            {
                _builder.NamespaceDeclaration(prefix, uri);
            }
        }

        foreach (var (prefix, uri) in _heldDeclarations)
        {
            _builder.NamespaceDeclaration(prefix, uri);
        }

        foreach (var (name, value, type, isSpecified) in _heldAttributes)
        {
            _builder.Attribute(name, value.AsSpan());
            // The builder uses only the type and the flag, so the name, value, and position stay default.
            _builder.AttributeInfo(new ValidationAttributeInfo(default, default, type, isSpecified, default));
        }

        _heldDeclarations.Clear();
        _heldAttributes.Clear();
    }

    private bool IsHeld(XmlSymbol prefix)
    {
        foreach (var held in _heldDeclarations)
        {
            if (held.Prefix == prefix)
            {
                return true;
            }
        }

        return false;
    }

    public void EndAttributes()
    {
        if (_failed || _skip > 0)
        {
            return;
        }

        var top = Top;
        if (top.Kind == FrameKind.Plain)
        {
            if (top.FixBase && !_baseSeen)
            {
                PutAttribute(_xmlBase, RelativeToIncluding(_base!).AsSpan());
            }

            // XInclude 4.5.6: a top-level included element states the language of its source when it differs from the including one.
            if (!_langSeen && _stack.Count > 1 && _stack[_stack.Count - 2].Kind == FrameKind.Content)
            {
                var language = _stack[_stack.Count - 2].Lang!;
                if (!string.Equals(language, _includingLang, StringComparison.Ordinal))
                {
                    PutAttribute(_xmlLang, language.AsSpan());
                }
            }

            if (_carrier is not null)
            {
                FlushHeldTag();
            }

            _builder.EndAttributes();
        }
        else if (top.Kind == FrameKind.Include)
        {
            Include(top.Include!);
        }
    }

    public void EndElement(XmlName name)
    {
        if (_failed)
        {
            return;
        }

        if (_skip > 0)
        {
            _skip--;
            return;
        }

        var frame = Top;
        _stack.RemoveAt(_stack.Count - 1);
        if (frame.Kind == FrameKind.Plain)
        {
            _depth--;
            _builder.EndElement(name);
        }
        else if (frame.Kind == FrameKind.Include && frame.Include!.Failed && !frame.Include.HasFallback)
        {
            Fail(frame.Include.Problem);
        }
    }

    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        if (Forwarding())
        {
            _builder.Text(text, kind);
        }
    }

    public void Comment(ReadOnlySpan<char> text)
    {
        if (Forwarding())
        {
            _builder.Comment(text);
        }
    }

    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        if (Forwarding())
        {
            _builder.ProcessingInstruction(target, data);
        }
    }

    private Frame Top => _stack[_stack.Count - 1];

    /// <summary>Gets a value indicating whether the parent drops its content: an <c>xi:include</c>, or a <c>xi:fallback</c> not in use.</summary>
    private bool IsSuppressed() =>
        _stack.Count > 0 && (Top.Kind == FrameKind.Include || (Top.Kind == FrameKind.Fallback && !Top.Active));

    private bool Forwarding() => !_failed && _skip == 0 && !IsSuppressed();

    private DocumentLocation At(XmlPosition position) =>
        new(_base, position.Line, position.Column, position.CharOffset);

    private void Fail(DiagnosticCode code, string message, XmlPosition position) =>
        Fail(new SchematronProblem(code, message, At(position)));

    private void Fail(in SchematronProblem problem)
    {
        _failed = true;
        _problems.Add(in problem);
    }

    private void Forward(XmlName name, XmlPosition position)
    {
        // An element that a splice copies counts against the budget of the run: a source document of MaxInputSize characters holds at
        // most one element per four characters (<a/>), so the expansion may not exceed what such a document could carry.
        if (_active.Count > 0 && ++_splicedElements > _owner.Limits.MaxInputSize / MinElementLength)
        {
            Fail(
                CoreDiagnosticCodes.InputSizeLimitExceeded,
                $"The elements copied by inclusion exceed the budget of {_owner.Limits.MaxInputSize / MinElementLength} elements.",
                position
            );
            return;
        }

        if (++_depth > _owner.Limits.MaxDepth)
        {
            Fail(
                CoreDiagnosticCodes.DepthLimitExceeded,
                $"The element nesting after inclusion exceeds {_owner.Limits.MaxDepth}.",
                position
            );
            return;
        }

        if (_stack.Count > 0 && Top.Kind == FrameKind.Fallback && Top.Active && Top.Include!.Declarations.Count > 0)
        {
            _carrier = Top.Include;
        }

        _stack.Add(
            new Frame(FrameKind.Plain, false, null, _stack.Count > 0 && Top.Kind == FrameKind.Content && Top.Active)
        );
        _baseSeen = false;
        _langSeen = false;
        _builder.StartElement(name, _positionFixed ? _fixedPosition : position);
    }

    private void StartXInclude(XmlSymbol local, XmlPosition position)
    {
        if (local == _includeName)
        {
            if (_stack.Count > 0 && Top.Kind == FrameKind.Include)
            {
                Fail(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xi:include element is only allowed in the xi:fallback child of an xi:include element.",
                    position
                );
            }
            else if (IsSuppressed())
            {
                _skip = 1;
            }
            else
            {
                var state = new IncludeState(position);
                if (_stack.Count > 0 && Top.Kind == FrameKind.Fallback && Top.Active)
                {
                    // An include that is a direct child of used fallback content sees the declarations of the outer ones.
                    state.Inherit(Top.Include!);
                }

                _stack.Add(new Frame(FrameKind.Include, false, state, false));
            }
        }
        else if (local == _fallbackName)
        {
            var include = _stack.Count == _documentBase || Top.Kind != FrameKind.Include ? null : Top.Include;
            if (include is null && IsSuppressed())
            {
                // XInclude 3.2: a fallback that is not used must not generate errors, even if it is broken.
                _skip = 1;
            }
            else if (include is null || include.HasFallback)
            {
                Fail(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xi:fallback element must be the only xi:fallback child of an xi:include element.",
                    position
                );
            }
            else
            {
                include.HasFallback = true;
                _stack.Add(new Frame(FrameKind.Fallback, include.Failed, include, false));
            }
        }
        else
        {
            Fail(
                SchematronDiagnosticCodes.ElementUnknown,
                "The element is in the XInclude namespace, which has only xi:include and xi:fallback.",
                position
            );
        }
    }

    private void Collect(IncludeState include, XmlName name, ReadOnlySpan<char> value)
    {
        if (!name.NamespaceUri.IsEmpty)
        {
            return;
        }

        if (name.Local == _hrefName)
        {
            include.Href = value.ToString();
        }
        else if (name.Local == _parseName)
        {
            include.Parse = value.ToString();
        }
        else if (name.Local == _xpointerName)
        {
            include.XPointer = value.ToString();
        }
        else if (name.Local == _encodingName)
        {
            include.Encoding = value.ToString();
        }
        else if (name.Local == _acceptName)
        {
            include.Accept = value.ToString();
        }
        else if (name.Local == _acceptLanguageName)
        {
            include.AcceptLanguage = value.ToString();
        }
    }

    /// <summary>Reads the attributes of an <c>xi:include</c> element, loads its resource, and merges it.</summary>
    private void Include(IncludeState include)
    {
        var at = At(include.Position);
        var parse = include.Parse ?? "xml";
        var text = string.Equals(parse, "text", StringComparison.Ordinal);
        if (include.XPointer is not null && text)
        {
            Fail(
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xpointer attribute of xi:include must not be used with parse='text'.",
                include.Position
            );
        }
        else if (!text && !string.Equals(parse, "xml", StringComparison.Ordinal))
        {
            Fail(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The parse attribute of xi:include must be 'xml' or 'text', not '{parse}'.",
                include.Position
            );
        }
        else if (include.Accept is not null && !IsPrintableAscii(include.Accept))
        {
            Fail(
                SchematronDiagnosticCodes.AttributeInvalid,
                "The accept attribute of xi:include must only hold the characters #x20 through #x7E.",
                include.Position
            );
        }
        else if (include.AcceptLanguage is not null && !IsPrintableAscii(include.AcceptLanguage))
        {
            Fail(
                SchematronDiagnosticCodes.AttributeInvalid,
                "The accept-language attribute of xi:include must only hold the characters #x20 through #x7E.",
                include.Position
            );
        }
        else if (include.Href is null && include.XPointer is null)
        {
            Fail(
                SchematronDiagnosticCodes.AttributeMissing,
                "The xi:include element has no href attribute.",
                include.Position
            );
        }
        else if (include.XPointer is not null && string.IsNullOrEmpty(include.Href))
        {
            // XInclude 4.1: an omitted or empty href addresses the including document.
            if (PreparePointer(include, at))
            {
                IncludeSameDocument(include, at);
            }
        }
        else if (UriReference.Resolve(include.Href!, _base).Code == CoreDiagnosticCodes.ResourceReferenceInvalid)
        {
            Fail(
                CoreDiagnosticCodes.ResourceReferenceInvalid,
                $"The reference '{include.Href}' is not a valid IRI reference.",
                include.Position
            );
        }
        else if (include.Href.AsSpan().IndexOf('#') >= 0)
        {
            Fail(
                SchematronDiagnosticCodes.Unsupported,
                $"The reference '{include.Href}' has a fragment identifier, which is not supported yet.",
                include.Position
            );
        }
        else if (include.XPointer is null || PreparePointer(include, at))
        {
            Load(include, text, at);
        }
    }

    private static bool IsPrintableAscii(string value)
    {
        foreach (var c in value)
        {
            if (c is < ' ' or > '~')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Parses the pointer before the load: a syntax error is a resource error.</summary>
    private static bool PreparePointer(IncludeState include, DocumentLocation at)
    {
        if (!XPointerExpression.TryParse(include.XPointer!, out var pointer, out var error))
        {
            include.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The xpointer '{include.XPointer}' is not valid: {error}",
                    at
                )
            );
        }
        else
        {
            include.Pointer = pointer;
            return true;
        }

        return false;
    }

    private void Load(IncludeState include, bool text, DocumentLocation at)
    {
        var status = _owner.TryFetch(
            include.Href!,
            EffectiveBase(_stack.Count - 1),
            at,
            _cancellationToken,
            out var content,
            out var systemId,
            out var problem,
            include.Accept,
            include.AcceptLanguage
        );
        if (status == FetchStatus.Fatal)
        {
            Fail(in problem);
        }
        else if (status == FetchStatus.Recoverable)
        {
            include.Fail(in problem);
        }
        else if (text)
        {
            IncludeText(include, content, at);
        }
        else
        {
            IncludeXml(include, content, systemId, at);
        }
    }

    private void IncludeText(IncludeState include, ReadOnlyMemory<byte> content, DocumentLocation at)
    {
        if (XIncludeText.TryDecode(content, include.Encoding, out var text, out var code))
        {
            _builder.Text(text.AsSpan(), XmlTextKind.Text);
        }
        else
        {
            include.Fail(
                new SchematronProblem(
                    code,
                    code == SchematronDiagnosticCodes.Unsupported
                        ? $"The encoding '{include.Encoding}' is not supported."
                        : "The text resource of xi:include cannot be decoded or holds a character XML does not allow.",
                    at
                )
            );
        }
    }

    private void IncludeXml(IncludeState include, ReadOnlyMemory<byte> content, string systemId, DocumentLocation at)
    {
        if (IsOnPath(systemId))
        {
            Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.IncludeCycle,
                    $"The reference closes a cycle through the document '{systemId}'.",
                    at
                )
            );
        }
        else if (_path.Count > MaxIncludeNesting)
        {
            Fail(
                CoreDiagnosticCodes.DepthLimitExceeded,
                $"The nesting of xi:include elements exceeds {MaxIncludeNesting}.",
                include.Position
            );
        }
        else if (
            !IncludeFetcher.TryParse(
                content.Span,
                "document",
                systemId,
                at,
                out var document,
                out var problem,
                IncludeFetcher.EntityOptions(_owner.Limits)
            )
        )
        {
            include.Fail(in problem);
        }
        else if (include.Pointer is null)
        {
            Splice(document, document, systemId, include.Position);
        }
        else if (!Acquire(document, systemId, out var acquired))
        {
            // The nested includes of the resource failed and reported the problem.
            _failed = true;
        }
        else if (include.Pointer.TryEvaluate(acquired, _cancellationToken, out var selected))
        {
            SpliceAll(acquired, selected, systemId, include.Position);
        }
        else
        {
            include.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The xpointer '{include.XPointer}' addresses no node in the document '{systemId}'.",
                    at
                )
            );
        }
    }

    // The xpointer addresses the acquired infoset: the resource after its own includes are processed (XInclude 1.0, 4.2).
    private bool Acquire(XmlNode document, string systemId, out XmlNode acquired)
    {
        _ = Uri.TryCreate(systemId, UriKind.Absolute, out var documentUri);
        using var run = new XIncludeRun(_owner, _problems, systemId, documentUri, _cancellationToken);
        return run.Run(document, out acquired, _path);
    }

    private void IncludeSameDocument(IncludeState include, DocumentLocation at)
    {
        if (!include.Pointer!.TryEvaluate(_source, _cancellationToken, out var selected))
        {
            include.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The xpointer '{include.XPointer}' addresses no node in the including document.",
                    at
                )
            );
        }
        else if (selected.Exists(_active.Contains))
        {
            Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.IncludeCycle,
                    $"The xpointer '{include.XPointer}' includes a node that is being included already.",
                    at
                )
            );
        }
        else if (_path.Count > MaxIncludeNesting)
        {
            Fail(
                CoreDiagnosticCodes.DepthLimitExceeded,
                $"The nesting of xi:include elements exceeds {MaxIncludeNesting}.",
                include.Position
            );
        }
        else
        {
            SpliceAll(_source, selected, _sourceBase, include.Position);
        }
    }

    private void SpliceAll(XmlNode document, List<XmlNode> selected, string? systemId, XmlPosition site)
    {
        foreach (var node in selected)
        {
            if (_failed)
            {
                return;
            }

            Splice(document, node, systemId, site);
        }
    }

    private void Splice(XmlNode document, XmlNode selected, string? systemId, XmlPosition site)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        var outerSource = _source;
        var outerBase = _base;
        var outerSourceBase = _sourceBase;
        var outerIncluding = _includingBase;
        var outerLang = _includingLang;
        var outerDocumentBase = _documentBase;
        var outerFixed = _positionFixed;
        var outerPosition = _fixedPosition;

        _source = document;
        _sourceBase = systemId;
        _path.Add(systemId ?? string.Empty);
        // The selected node keeps the base URI it has in its document, which its ancestors may change.
        systemId = InheritedBase(selected, systemId);
        _active.Add(selected);

        var parentBase = EffectiveBase(_stack.Count - 2);
        var sourceLang = InheritedLang(selected);
        var includingLang = EffectiveLang(_stack.Count - 1);
        // Content of the including document keeps its base unless its ancestors change it: otherwise the base fixup applies.
        var content = new Frame(
            FrameKind.Content,
            !document.Equals(outerSource) || !string.Equals(systemId, parentBase, StringComparison.Ordinal),
            null,
            false
        );
        content = content.WithLang(sourceLang);
        _stack.Add(systemId is null ? content : content.WithBase(systemId));
        _includingLang = includingLang;
        _includingBase = Uri.TryCreate(parentBase, UriKind.Absolute, out var including) ? including : null;
        _base = systemId;
        _documentBase = _stack.Count;
        if (!_positionFixed)
        {
            _positionFixed = true;
            _fixedPosition = site;
        }

        if (selected.Kind == XmlNodeKind.Document)
        {
            for (var child = selected.FirstChild; !child.IsEmpty && !_failed; child = child.NextSibling)
            {
                XmlTreePump.Pump(child, this);
            }
        }
        else
        {
            // The pump of a subtree declares every namespace in scope at its root, which is the namespace fixup.
            XmlTreePump.Pump(selected, this);
        }

        if (_failed)
        {
            return;
        }

        _stack.RemoveAt(_stack.Count - 1);
        _path.RemoveAt(_path.Count - 1);
        _active.RemoveAt(_active.Count - 1);

        _source = outerSource;
        _base = outerBase;
        _sourceBase = outerSourceBase;
        _includingBase = outerIncluding;
        _includingLang = outerLang;
        _documentBase = outerDocumentBase;
        _positionFixed = outerFixed;
        _fixedPosition = outerPosition;
    }

    /// <summary>Gets the <c>xml:lang</c> in scope at the parent of the selected node, the empty string when there is none.</summary>
    private static string InheritedLang(XmlNode selected)
    {
        for (
            var parent = selected.Parent;
            !parent.IsEmpty && parent.Kind == XmlNodeKind.Element;
            parent = parent.Parent
        )
        {
            var names = parent.Tree!.Names;
            for (var a = parent.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
            {
                if (
                    !a.Name.NamespaceUri.IsEmpty
                    && string.Equals(names.GetString(a.Name.Local), "lang", StringComparison.Ordinal)
                    && string.Equals(names.GetString(a.Name.NamespaceUri), XmlNamespace, StringComparison.Ordinal)
                )
                {
                    return a.StringValue;
                }
            }
        }

        return string.Empty;
    }

    /// <summary>Gets the <c>xml:lang</c> in effect at a frame: the nearest one set at or below it, the empty string when none.</summary>
    private string EffectiveLang(int index)
    {
        for (; index >= 0; index--)
        {
            if (_stack[index].Lang is { } found)
            {
                return found;
            }
        }

        return string.Empty;
    }

    private static string? InheritedBase(XmlNode selected, string? documentBase)
    {
        var chain = new List<string>();
        for (
            var parent = selected.Parent;
            !parent.IsEmpty && parent.Kind == XmlNodeKind.Element;
            parent = parent.Parent
        )
        {
            var names = parent.Tree!.Names;
            for (var a = parent.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
            {
                if (
                    !a.Name.NamespaceUri.IsEmpty
                    && string.Equals(names.GetString(a.Name.Local), "base", StringComparison.Ordinal)
                    && string.Equals(names.GetString(a.Name.NamespaceUri), XmlNamespace, StringComparison.Ordinal)
                )
                {
                    chain.Add(a.StringValue);
                }
            }
        }

        var current = documentBase;
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            current = UriReference.Resolve(chain[i], current).Uri ?? chain[i];
        }

        return current;
    }

    // XInclude 4.5.5: the xml:base of included content is relative to the including document where possible.
    private string RelativeToIncluding(string absolute)
    {
        if (_includingBase is null || !Uri.TryCreate(absolute, UriKind.Absolute, out var target))
        {
            return absolute;
        }

        var relative = _includingBase.MakeRelativeUri(target);
        return relative.IsAbsoluteUri ? absolute : Uri.UnescapeDataString(relative.OriginalString);
    }

    /// <summary>Gets the base URI in effect at a frame: the nearest <c>xml:base</c> or included document at or below it.</summary>
    private string? EffectiveBase(int index)
    {
        for (; index >= 0; index--)
        {
            if (_stack[index].Base is { } found)
            {
                return found;
            }
        }

        return _base;
    }

    private bool IsOnPath(string systemId)
    {
        foreach (var entry in _path)
        {
            if (string.Equals(entry, systemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private enum FrameKind : byte
    {
        /// <summary>An element that was forwarded to the builder.</summary>
        Plain = 0,

        /// <summary>The content of an included document: its top-level elements get the base fixup.</summary>
        Content = 1,

        /// <summary>An open <c>xi:include</c> element.</summary>
        Include = 2,

        /// <summary>An open <c>xi:fallback</c> element.</summary>
        Fallback = 3,
    }

    private readonly struct Frame
    {
        internal Frame(
            FrameKind kind,
            bool active,
            IncludeState? include,
            bool fixBase,
            string? baseUri = null,
            string? lang = null
        )
        {
            Kind = kind;
            Active = active;
            Include = include;
            FixBase = fixBase;
            Base = baseUri;
            Lang = lang;
        }

        /// <summary>Gets the base URI this frame sets, or <see langword="null"/> when it inherits the base of its parent.</summary>
        internal string? Base { get; }

        internal Frame WithBase(string baseUri) => new(Kind, Active, Include, FixBase, baseUri, Lang);

        /// <summary>Gets the <c>xml:lang</c> this frame sets, or <see langword="null"/> when it inherits the language of its parent.</summary>
        internal string? Lang { get; }

        internal Frame WithLang(string lang) => new(Kind, Active, Include, FixBase, Base, lang);

        internal FrameKind Kind { get; }

        /// <summary>Gets a value indicating whether a fallback is in use, because its include failed; for content, whether it comes from another document.</summary>
        internal bool Active { get; }

        internal IncludeState? Include { get; }

        /// <summary>Gets a value indicating whether this is a top-level element of included content.</summary>
        internal bool FixBase { get; }
    }
}
