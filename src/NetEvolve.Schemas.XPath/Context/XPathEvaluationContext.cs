namespace NetEvolve.Schemas.XPath.Context;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The dynamic context of an evaluation (XPath 2.0, 2.1.2). Not thread-safe and reusable; use one per thread.</summary>
public sealed class XPathEvaluationContext : IDisposable
{
    private const int MaxTimezoneMinutes = 14 * 60;
    private const int TokenCheckInterval = 1024;

    private bool _disposed;
    private int _implicitTimezoneMinutes;
    private DateTimeOffset? _currentDateTime;
    private int _unitsSinceCheck;
    private long _fileBytesWritten;
    private int _fileEntriesCreated;
    private XPathLimits _limits = XPathLimits.Default;
    private int _maxExternalResources = ValidationLimits.Default.MaxExternalResources;
    private IXdmTypeAnnotationSource _annotations = UntypedAnnotationSource.Instance;
    private IXPathTypedDocument? _typedDocument;
    private TypedDocumentAnnotationSource? _typedSource;
    private ValidatedTreeAnnotationSource? _validatedSource;
    private CopiedAnnotationSource? _copiedSource;
    private readonly XPathHostSlots _host = new();
    private XPathHostSlots? _sandboxHost;
    private bool _sandboxed;
    private IXPathResourceResolver? _resourceResolver;
    private XPathFileAccess? _fileAccess;
    private bool _allowExternalEntities;
    private string? _defaultCollection;
    private readonly Dictionary<string, IReadOnlyList<string>> _collections = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="XPathEvaluationContext"/> class.</summary>
    public XPathEvaluationContext() => Variables = new XPathVariables();

    /// <summary>Gets the variables.</summary>
    public XPathVariables Variables { get; }

    /// <summary>Gets the host slots: current item, current group, regex groups, decimal formats, and keys.</summary>
    public XPathHostSlots Host => _sandboxed ? _sandboxHost ??= new XPathHostSlots(_host) : _host;

    // Set while code of an untrusted library module runs, and by the function items and lazy sequences that such code creates. The capabilities of the host are gated on
    // it here, so the restriction holds for whatever reads the context. A validate expression uses no resolver, and Trace only reports to the host: both stay.
    internal bool Sandboxed
    {
        get => _sandboxed;
        set => _sandboxed = value;
    }

    // Set while a function of an untrusted library module is on the stack: what is called then, a function item of the caller included, reads no external resource.
    internal bool SandboxedCall { get; set; }

    // Set while an XQuery query runs, which cannot import a schema; fn:system-properties reads it (#3510).
    internal bool SchemaImportRejected { get; set; }

    /// <summary>Gets or sets the resolver for external resources; <see langword="null"/> denies them (FODC0002).</summary>
    public IXPathResourceResolver? ResourceResolver
    {
        get => _sandboxed || SandboxedCall ? null : _resourceResolver;
        set => _resourceResolver = value;
    }

    /// <summary>
    /// Gets or sets the opt-in of the host to the file system functions of the EXPath File Module; <see langword="null"/>, the default, denies every one of
    /// them with <c>file:access-denied</c>. <see cref="Reset"/> drops it.
    /// </summary>
    /// <remarks>An expression cannot set or widen the policy. Everything that is evaluated on this context has the grant, an XQuery query included; a context that a processor creates itself has none.</remarks>
    public XPathFileAccess? FileAccess
    {
        get => _sandboxed ? null : _fileAccess;
        set => _fileAccess = value;
    }

    /// <summary>Counts what a write is about to do against the totals of the policy; <see langword="false"/>, with nothing counted, when a total would be passed.</summary>
    internal bool TryReserveFileWrite(XPathFileAccess policy, long bytes, int entries)
    {
        if (
            bytes > policy.MaxTotalWriteBytes - _fileBytesWritten
            || entries > policy.MaxCreatedEntries - _fileEntriesCreated
        )
        {
            return false;
        }

        _fileBytesWritten += bytes;
        _fileEntriesCreated += entries;
        return true;
    }

    /// <summary>Gets or sets a value indicating whether <c>fn:parse-xml</c> and <c>fn:parse-xml-fragment</c> may resolve external general entities.</summary>
    /// <remarks>
    /// <see langword="false"/> by default: an external entity is refused (FODC0006) and nothing is requested. When <see langword="true"/>,
    /// the entity is requested through <see cref="ResourceResolver"/>, resolved against the static base URI, and refused as before
    /// when there is no resolver or the resolver denies the URI. External subsets and parameter entities stay unread.
    /// Under XPath 4.0 the switch is necessary but not sufficient: the external subset, the external parameter entities, and the external
    /// general entities are read only when the option <c>trust-external</c> of the call is <see langword="true"/> as well, so an expression
    /// cannot widen the policy of the host; a document that needs one of them otherwise is FODC0016, and the resolver is not asked.
    /// </remarks>
    public bool AllowExternalEntities
    {
        get => !_sandboxed && !SandboxedCall && _allowExternalEntities;
        set => _allowExternalEntities = value;
    }

    /// <summary>
    /// Gets the available collections of the dynamic context (XPath 2.0, 2.1.2): collection URI to the absolute URIs of the member
    /// documents, which are loaded through <see cref="ResourceResolver"/>. Empty by default; a collection that is not declared here is
    /// asked of the resolver when it implements <see cref="NetEvolve.Schemas.Resources.ICollectionResourceResolver"/>, and is otherwise
    /// unavailable (FODC0002). Stays through <see cref="Reset"/>.
    /// </summary>
    public IDictionary<string, IReadOnlyList<string>> AvailableCollections =>
        _sandboxed ? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) : _collections;

    /// <summary>
    /// Gets or sets the absolute URI of the default collection that <c>fn:collection()</c> and <c>fn:uri-collection()</c> use without
    /// an argument; <see langword="null"/> for none (FODC0002). Stays through <see cref="Reset"/>.
    /// </summary>
    public string? DefaultCollection
    {
        get => _sandboxed ? null : _defaultCollection;
        set => _defaultCollection = value;
    }

    /// <summary>
    /// Gets or sets the number of resolver requests that this context may make through <see cref="ResourceResolver"/>: documents, texts,
    /// and collections count alike, and a refused or missing resource counts too. The default is 16 and stays through <see cref="Reset"/>.
    /// </summary>
    /// <remarks>
    /// Raising the number loads nothing by itself: the resolver is still <see langword="null"/>, and so denies every resource, until the
    /// host sets one. The size limit of a single resource is not affected.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int MaxExternalResources
    {
        get => _maxExternalResources;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxExternalResources = value;
        }
    }

    /// <summary>
    /// Gets or sets the evaluation limits: the recursion depth, the size of a sequence and of a range, and the length of a string. They
    /// start as <see cref="XPathLimits.Default"/>, the flow of the core validation limits, and stay through <see cref="Reset"/>.
    /// </summary>
    /// <remarks>Limitation: internal until the public evaluation API (XP-19) exposes the limits.</remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    internal XPathLimits Limits
    {
        get => _limits;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _limits = value;
        }
    }

    /// <summary>
    /// Gets or sets the work budget of the run; <see langword="null"/> for none. Every evaluation charges one unit per node an axis step
    /// visits, per function call, and per <see langword="for"/> iteration, and ends with the engine diagnostic XP0010 once the budget is spent.
    /// Stays through <see cref="Reset"/>, so the units of several evaluations add up.
    /// </summary>
    public XPathWorkBudget? WorkBudget { get; set; }

    /// <summary>
    /// Gets or sets the token that cancels an evaluation: it is checked every 1,024 charged units, and a cancelled token ends the
    /// evaluation with an <see cref="OperationCanceledException"/>. Stays through <see cref="Reset"/>.
    /// </summary>
    public CancellationToken CancellationToken { get; set; }

    /// <summary>
    /// Gets or sets the provider through which <c>fn:load-xquery-module</c> reaches an XQuery processor; <see langword="null"/>, the default, denies the function
    /// with FOQM0006. The XQuery package sets it for the span of an evaluation and puts the previous value back, so one context never carries the provider of
    /// another evaluation. It stays through <see cref="Reset"/>.
    /// </summary>
    internal IXQueryModuleProvider? ModuleProvider { get; set; }

    /// <summary>Charges work units to the budget and checks the token every 1,024 units.</summary>
    /// <param name="units">The number of units.</param>
    /// <exception cref="XPathException">The work budget is spent (XP0010).</exception>
    /// <exception cref="OperationCanceledException">The token is cancelled.</exception>
    internal void Charge(long units)
    {
        if (WorkBudget is { } budget && !budget.Charge(units))
        {
            throw XPathLimitErrors.WorkBudget(budget.Limit);
        }

        ObserveCancellation(units);
    }

    /// <summary>Counts units that were charged to the budget elsewhere and checks the token every 1,024 units.</summary>
    /// <param name="units">The number of units.</param>
    /// <exception cref="OperationCanceledException">The token is cancelled.</exception>
    internal void ObserveCancellation(long units)
    {
        if (CancellationToken.CanBeCanceled)
        {
            _unitsSinceCheck = (int)Math.Min(_unitsSinceCheck + units, int.MaxValue);
            if (_unitsSinceCheck >= TokenCheckInterval)
            {
                _unitsSinceCheck = 0;
                CancellationToken.ThrowIfCancellationRequested();
            }
        }
    }

    /// <summary>Gets or sets the annotation source that supplies the typed values of nodes at every atomization; it starts untyped and stays through <see cref="Reset"/>.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    internal IXdmTypeAnnotationSource Annotations
    {
        get =>
            CopiedAnnotationMap.IsActive
                ? _copiedSource ??= new CopiedAnnotationSource(() => BaseAnnotations)
                : BaseAnnotations;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _annotations = value;
        }
    }

    // The source without the annotations that copied nodes kept under the construction mode preserve.
    private IXdmTypeAnnotationSource BaseAnnotations =>
        _host.DocumentValidator is null && _host.ExpressionValidator is null
            ? UnvalidatedAnnotations
            : _validatedSource ??= new ValidatedTreeAnnotationSource(this);

    /// <summary>Gets the source of the nodes that no validated tree annotates.</summary>
    internal IXdmTypeAnnotationSource UnvalidatedAnnotations => _typedSource ?? _annotations;

    /// <summary>Gets or sets the typed document that supplies type annotations and typed values; <see langword="null"/> for untyped processing, which is the default. Stays through <see cref="Reset"/>.</summary>
    /// <remarks>While set, the typed document takes precedence over the internal annotation source.</remarks>
    public IXPathTypedDocument? TypedDocument
    {
        get => _typedDocument;
        set
        {
            _typedDocument = value;
            _typedSource = value is null ? null : new TypedDocumentAnnotationSource(value);
        }
    }

    // Set by XPathExpression for the run of an expression of a static context that opted into the unbounded temporal types (#2434),
    // because the conversions and the aggregates at run time see the dynamic context only.
    internal bool UnboundedTemporal { get; set; }

    // Set by XPathExpression for the run of an XPath 4.0 expression, which follows XSD 1.1: the implicit conversions accept +INF (#3439), and the function conversion rules
    // take an integral decimal for an xs:integer parameter (#3707).
    internal bool Xsd11Floating { get; set; }

    internal XPathFocus Focus { get; private set; }

    /// <summary>Gets or sets the number of function items that are being called; a call of a function item recurses, so the depth is bounded by <see cref="XPathLimits.MaxRecursionDepth"/>.</summary>
    internal int CallDepth { get; set; }

    /// <summary>Gets or sets the number of evaluation levels that the calls of function items in progress have taken: one per call plus the depth of its body. The call depth and the depth of the bodies multiply, so this sum is bounded as well.</summary>
    internal long FrameDepth { get; set; }

    /// <summary>Gets or sets the call in tail position that the running function body left behind, with its converted arguments; the caller of the body runs it.</summary>
    internal (XPathFunction Function, XdmSequence[] Arguments)? TailCall { get; set; }

    /// <summary>Gets the context item; <see langword="null"/> when the focus is absent.</summary>
    /// <exception cref="XPathException">The context value is a sequence that is not a single item (XPTY0004).</exception>
    internal XdmItem? ContextItem =>
        Focus.Value is null ? Focus.Item : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

    /// <summary>Gets a value indicating whether a context value, an item or a sequence, is present.</summary>
    internal bool HasContextValue => Focus.Item is not null || Focus.Value is not null;

    /// <summary>Gets a value indicating whether the context value is the empty sequence (a fixed focus over no item).</summary>
    internal bool ContextValueIsEmpty => Focus.Value is { IsEmpty: true };

    /// <summary>Gets the context value as a sequence; <see langword="null"/> when the focus is absent.</summary>
    internal XdmSequence? ContextValue => Focus.Value ?? (Focus.Item is { } item ? XdmSequence.Create(item) : null);

    internal int Position => Focus.Position;

    internal int Size => Focus.Size;

    /// <summary>Gets or sets the implicit timezone in minutes from UTC, -840 to 840; UTC by default for identical results on every host.</summary>
    internal int ImplicitTimezoneMinutes
    {
        get => _implicitTimezoneMinutes;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, -MaxTimezoneMinutes);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxTimezoneMinutes);

            _implicitTimezoneMinutes = value;
            _currentDateTime = null;
        }
    }

    /// <summary>
    /// Gets or sets the default language of the dynamic context (XPath 3.1, 2.1.2), the value of <c>fn:default-language()</c>; a language tag
    /// such as <c>en</c> or <c>de-DE</c>. <see langword="null"/>, the start value, means <c>en</c>: a fixed default that never reads the
    /// process culture, so the result is identical on every host. The value stays through <see cref="Reset"/>.
    /// </summary>
    public string? DefaultLanguage { get; set; }

    /// <summary>Gets or sets the clock read once per evaluation for <see cref="CurrentDateTime"/>.</summary>
    internal Func<DateTimeOffset> Clock { get; set; } = static () => DateTimeOffset.UtcNow;

    /// <summary>Gets the current dateTime in the implicit timezone; the same value until the next <see cref="Reset"/>.</summary>
    internal DateTimeOffset CurrentDateTime =>
        _currentDateTime ??= Clock().ToOffset(TimeSpan.FromMinutes(_implicitTimezoneMinutes));

    /// <summary>Makes a child focus current, for a step or predicate; copies nothing but the three focus fields.</summary>
    /// <param name="item">The context item.</param>
    /// <param name="position">The one-based position.</param>
    /// <param name="size">The size.</param>
    /// <returns>The previous focus, to hand to <see cref="RestoreFocus"/>.</returns>
    internal XPathFocus EnterFocus(in XdmItem item, int position, int size)
    {
        var previous = Focus;
        Focus = new XPathFocus(item, position, size);
        return previous;
    }

    /// <summary>Makes a fixed focus current, with a whole sequence as the context value (XPath 4.0).</summary>
    /// <param name="value">The context value.</param>
    /// <returns>The previous focus, to hand to <see cref="RestoreFocus"/>.</returns>
    internal XPathFocus EnterFixedFocus(XdmSequence value)
    {
        var previous = Focus;
        Focus = XPathFocus.Fixed(value);
        return previous;
    }

    /// <summary>Restores the focus returned by <see cref="EnterFocus"/>.</summary>
    /// <param name="previous">The previous focus.</param>
    internal void RestoreFocus(in XPathFocus previous) => Focus = previous;

    private LazyFocusSize? _lazySize;

    /// <summary>Sets the focus: the context item, its position, and the size of the sequence it came from.</summary>
    /// <param name="item">The context item.</param>
    /// <param name="position">The one-based position.</param>
    /// <param name="size">The size, at least <paramref name="position"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is below one or <paramref name="size"/> is below it.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public void SetContextItem(in XdmItem item, int position = 1, int size = 1)
    {
        ThrowIfDisposed();
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, position);

        Focus = new XPathFocus(item, position, size);
    }

    /// <summary>Sets the focus with a lazy size: <c>fn:last()</c> asks <paramref name="sizeProvider"/> once and the answer is kept.</summary>
    /// <param name="item">The context item.</param>
    /// <param name="position">The one-based position.</param>
    /// <param name="sizeProvider">Supplies the size of the sequence the item came from; called at most once, only when <c>fn:last()</c> is evaluated. An answer below <paramref name="position"/> is raised to it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sizeProvider"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is below one.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public void SetContextItem(in XdmItem item, int position, Func<int> sizeProvider)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(sizeProvider);
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);

        // One instance serves every lazy focus of the context: a focus is replaced as a whole and never outlives the next one.
        if (_lazySize is null)
        {
            _lazySize = new LazyFocusSize(sizeProvider);
        }
        else
        {
            _lazySize.Rearm(sizeProvider);
        }

        Focus = new XPathFocus(item, position, position, _lazySize);
    }

    /// <summary>
    /// Sets a focus with a position and a size but without a context item (XSLT 4.0, the condition of <c>merge-when</c>): the context
    /// item stays absent, <c>fn:position</c> and <c>fn:last</c> answer.
    /// </summary>
    /// <param name="position">The one-based position.</param>
    /// <param name="size">The size, at least <paramref name="position"/>.</param>
    internal void SetPositionWithoutItem(int position, int size)
    {
        ThrowIfDisposed();
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, position);

        Focus = new XPathFocus(null, position, size);
    }

    /// <summary>Clears the focus, the variables, the host slots, and the file access grant with its totals; the resource resolver and the limits stay.</summary>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public void Reset()
    {
        ThrowIfDisposed();

        Focus = default;
        CallDepth = 0;
        FrameDepth = 0;
        TailCall = null;
        _currentDateTime = null;
        FileAccess = null;
        _fileBytesWritten = 0;
        _fileEntriesCreated = 0;
        Variables.Clear();
        Host.Clear();
    }

    /// <summary>Releases the context; the results of its evaluations become invalid.</summary>
    public void Dispose() => _disposed = true;

    internal IXPathResourceResolver RequireResourceResolver() =>
        ResourceResolver ?? throw XPathErrors.Exception(XPathErrorCodes.FODC0002);

    // Decision (#449): ThrowIfDisposed has no NetEvolve.Arguments.Argument equivalent and ObjectDisposedException.ThrowIf does not exist on netstandard; it stays the single explicit throw.
#pragma warning disable CA1513
    internal void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(XPathEvaluationContext));
        }
    }
#pragma warning restore CA1513
}
