namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.Xsd.Assertions.Facet;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.ContentModels.AllGroups;
using NetEvolve.Schemas.Xsd.ContentModels.AllGroups11;
using NetEvolve.Schemas.Xsd.ContentModels.Automaton;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.TypeAlternatives;
using NetEvolve.Schemas.Xsd.Validation.SchemaLocation;
using NetEvolve.Schemas.Xsd.Validation.Xsi;

/// <summary>
/// The streaming instance validator (design #146 DP-11): an <see cref="IXmlSink"/> that assesses an instance in one pass over
/// the reader events and reports located issues. One instance serves one run; it holds a stack of element frames, each with
/// the state of its content model, and no tree, so memory use does not grow with the size of the document.
/// </summary>
/// <remarks>
/// <para>
/// Behavior decided for this package (see the decisions of #273): the assessment is strict and declaration driven, so an
/// undeclared root is <c>cvc-assess-elt</c> and its subtree is assessed lax; after a child that its content model does not
/// accept, the rest of that content is not matched, so an element reports its content once; a skipped or rejected subtree
/// gets no listener hook. Given an <see cref="IXmlPositionSource"/> (<see cref="UsePositions"/>), an attribute issue is located
/// at the name of the attribute, incomplete content at the <c>&lt;/</c> of the end tag, and character data and a fixed value
/// mismatch at the first character of the text; an element written as an empty-element tag, a missing required attribute, and
/// the other issues stay at the start tag of the element. Without a source (a tree run, whose model holds the start positions of
/// elements only) all of them are located at the start tag.
/// </para>
/// <para>
/// Limitations: ID, IDREF, and NOTATION (XSD-14, #303), identity
/// constraints (XSD-15, #304), the value space comparison of fixed QName and NOTATION values, which needs the namespace context,
/// and forwarding of events to an inner sink (#361). A violation that a listener finds does not mark the element invalid,
/// because the shared reporter has no verdict channel yet. The nesting depth is bounded by the reader
/// (<see cref="XmlReaderLimits.MaxElementDepth"/>, which the assembly of #335 sets from <c>ValidationLimits.MaxDepth</c>), not here.
/// </para>
/// <para>
/// <c>xsi:type</c> and <c>xsi:nil</c> (XSD-55, #308) are decided when the attributes are complete, before the content of the
/// element is set up, so the type that is assessed is the one of <c>xsi:type</c> when it is usable and the declared one
/// otherwise (the actual type definition of Structures 3.3.4). <c>xsi:nil</c> is a property of an element declaration, so an
/// element without one is never nilled and its <c>xsi:nil</c> is not checked; white space is character data, so a nilled
/// element has none; the content of a nilled element is reported once. The other attributes of the schema instance namespace are
/// not assessed here.
/// </para>
/// </remarks>
internal sealed partial class StreamingValidator : IXmlSink
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const int MaxExpectedNames = 8;
    private const int MaxReportedValue = 64;

    private readonly IDerivationCheck? _derivation;
    private readonly SchemaLocationHints? _hints;
    private readonly ISimpleValueAssessor _assessor;
    private ValueSpace? _valueSpace;
    private readonly FacetAssertions? _facetAssertions;
    private XPathEvaluationContext? _facetContext;
    private readonly XsdIssueReporter _reporter;
    private readonly ValidationLimits _limits;
    private readonly string? _documentUri;
    private readonly XsiNamespaceScope _scope;
    private readonly XsiNil _nil;
    private ValidationListener[] _listeners = [];
    private ValidationListener[] _onStart = [];
    private ValidationListener[] _onAttribute = [];
    private ValidationListener[] _onXsiAttribute = [];
    private ValidationListener[] _onValue = [];
    private ValidationListener[] _onEnd = [];
    private ValidationListener[] _onDoctype = [];
    private ValidationListener[] _onContent = [];

    private IDtdDeclarations? _declarations;
    private ValidationModel _model;
    private NameBinding _binding;
    private XsiTypeResolver _xsi;
    private Dictionary<ComplexTypeDefinition, Dictionary<XPathQName, IXsdComponent>?>? _localTypes;
    private Stack<CountingRun>?[] _countingPool;
    private Stack<AllGroupRun>?[]? _allPool; // allocated on the first XSD 1.0 all group, so an XSD 1.1 session pays nothing
    private Stack<AllGroup11Run>?[]? _all11Pool; // allocated on the first XSD 1.1 all group, so a session without one pays nothing
    private ElementFrame[] _frames = new ElementFrame[8];
    private int _depth;
    private int _skip;
    private int _ordinal;
    private IXmlPositionSource? _positions;
    private bool _inText;
    private DocumentLocation _textStart;
    private char[] _text = [];
    private int _textLength;
    private AttributeEntry[] _attributes = new AttributeEntry[8];
    private char[] _attributeChars = [];
    private int _attributeCount;
    private int _attributeLength;
    private bool[] _seen = [];
    private readonly InheritedAttributes? _inherited; // exists only for a schema with type alternatives
    private TypeAlternativeEvaluator? _alternativeEvaluator;
    private readonly CancellationToken _cancellationToken;
    private XPathWorkBudget? _workBudget;
    private TypeAlternativeAttribute[] _taAttributes = [];

    /// <summary>Initializes a new instance of the <see cref="StreamingValidator"/> class.</summary>
    /// <param name="model">The immutable model of the schema.</param>
    /// <param name="assessor">The datatype contract.</param>
    /// <param name="reporter">The reporter that collects the issues.</param>
    /// <param name="limits">The limits of the run, handed to the listeners.</param>
    /// <param name="documentUri">The source reported in the locations, <see langword="null"/> for none.</param>
    /// <param name="listeners">The listeners in their fixed order.</param>
    /// <param name="derivation">The derivation check that <c>xsi:type</c> is judged by, <see langword="null"/> for the type derivation check of the schema version.</param>
    /// <param name="readerLimits">The limits of the reader that feeds the validator, <see langword="null"/> for the defaults.</param>
    /// <param name="hints">The schema location hints of the run, <see langword="null"/> to ignore them.</param>
    /// <param name="facetAssertions">The assertion facets of the simple types, <see langword="null"/> for none.</param>
    /// <param name="typeAlternatives">Whether an element declaration of the schema has type alternatives, so the inheritable attributes are kept.</param>
    /// <param name="cancellationToken">The token of the run, which the XPath evaluations of the validator observe.</param>
    internal StreamingValidator(
        ValidationModel model,
        ISimpleValueAssessor assessor,
        XsdIssueReporter reporter,
        ValidationLimits limits,
        string? documentUri,
        IReadOnlyList<ValidationListener> listeners,
        IDerivationCheck? derivation = null,
        XmlReaderLimits? readerLimits = null,
        SchemaLocationHints? hints = null,
        FacetAssertions? facetAssertions = null,
        bool typeAlternatives = false,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(assessor);
        ArgumentNullException.ThrowIfNull(reporter);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(listeners);

        _model = model;
        _hints = hints;
        _facetAssertions = facetAssertions;
        _inherited = typeAlternatives ? new InheritedAttributes() : null;
        _derivation = derivation;
        _assessor = assessor;
        _reporter = reporter;
        _limits = limits;
        _cancellationToken = cancellationToken;
        _documentUri = documentUri;
        Names = new SpanInterningNameTable((readerLimits ?? XmlReaderLimits.Default).MaxDistinctNames);
        _binding = new NameBinding(model, Names);
        _scope = new XsiNamespaceScope(Names);
        _xsi = new XsiTypeResolver(model.Schema, _scope, derivation);
        _nil = new XsiNil(model.Schema.Version);
        _countingPool = new Stack<CountingRun>?[model.ProgramCount];

        var all = new List<ValidationListener>(listeners.Count);
        for (var i = 0; i < listeners.Count; i++)
        {
            ArgumentNullException.ThrowIfNull(listeners[i]);

            all.Add(listeners[i]);
        }

        Distribute(all);
    }

    /// <summary>Gets or sets a value indicating whether the validator keeps the rule ids that each node violated for the annotation listener (PSVI schema error code, #90); off by default, which costs nothing.</summary>
    internal bool RecordSchemaErrors { get; set; }

    /// <summary>Gets or sets a value indicating whether a QName value with the prefix <c>xmlns</c> is accepted (switch <c>AcceptQNameWithXmlnsPrefix</c>); off by default.</summary>
    internal bool AcceptXmlnsQNamePrefix { get; set; }

    /// <summary>Gets or sets a value indicating whether a root element without a declaration is accepted (switch <c>AcceptRootWithoutDeclaration</c>); off by default.</summary>
    internal bool AcceptRootWithoutDeclaration { get; set; }

    /// <summary>Gets or sets a value indicating whether a root element without a declaration is assessed lax, whatever its namespace (<c>xsd-validation</c> mode <c>lax</c>); off by default.</summary>
    internal bool LaxRoot { get; set; }

    /// <summary>Gets or sets the type that the root element is assessed against instead of a declaration (<c>xsd-validation</c> mode <c>type</c>), or <see langword="null"/> for none.</summary>
    internal IXsdComponent? RootType { get; set; }

    /// <summary>Gets or sets a value indicating whether the xsi attributes are left out of the attributes an identity field <c>@*</c> selects (switch <c>IgnoreXsiAttributesInIdentityFields</c>); off by default.</summary>
    internal bool IgnoreXsiInIdentityFields { get; set; }

    /// <summary>Gets or sets a value indicating whether a list value with several items is not found in an enumeration (switch <c>RejectListValueInEnumeration</c>); off by default.</summary>
    internal bool RejectListValueInEnumeration { get; set; }

    /// <inheritdoc />
    public XmlNameTable Names { get; }

    /// <summary>
    /// Locates the issues about end tags, character data, and attributes exactly, by asking the reader that pumps this sink; without a
    /// source (a tree run) they stay at the start tag of the element.
    /// </summary>
    /// <param name="source">The reader that pumps this validator.</param>
    internal void UsePositions(IXmlPositionSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _positions = source;
    }

    private DocumentLocation Here(DocumentLocation fallback)
    {
        if (_positions is null)
        {
            return fallback;
        }

        var position = _positions.Current;
        return new DocumentLocation(_documentUri, position.Line, position.Column, position.CharOffset);
    }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration)
    {
        _workBudget = new XPathWorkBudget(ValidationRunContext.XPathWorkLimit);
        var context = new ValidationRunContext(_limits, Names, _reporter, _workBudget, _scope, _cancellationToken);
        for (var i = 0; i < _listeners.Length; i++)
        {
            _listeners[i].BeginRun(context);
        }
    }

    /// <inheritdoc />
    public void EndDocument()
    {
        for (var i = 0; i < _listeners.Length; i++)
        {
            _listeners[i].EndRun();
        }

        _facetContext?.Dispose();
        _facetContext = null;
        _alternativeEvaluator?.Dispose();
        _alternativeEvaluator = null;
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        // A skipped element has no frame that would cut its declarations back when it ends.
        if (_skip == 0)
        {
            _scope.Declare(prefix, uri);
            return;
        }

        for (var i = 0; i < _onContent.Length; i++)
        {
            _onContent[i].NamespaceDeclaration(prefix, uri);
        }
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _inText = false;

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) => _inText = false;

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) { }

    /// <summary>Hands the parsed declarations of the document type declaration to the interested listeners.</summary>
    /// <param name="declarations">The declarations.</param>
    internal void DoctypeDeclarations(IDtdDeclarations declarations)
    {
        for (var i = 0; i < _onDoctype.Length; i++)
        {
            _onDoctype[i].Doctype(declarations);
        }

        // A listener that a hint or an xsi:type adds later has not seen the declarations; keeping the reference allocates nothing.
        _declarations = declarations;
    }

    private static ValidationListener[] Interested(List<ValidationListener> listeners, ListenerInterest hook)
    {
        var count = 0;
        for (var i = 0; i < listeners.Count; i++)
        {
            if ((listeners[i].Interest & hook) != ListenerInterest.None)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return [];
        }

        var interested = new ValidationListener[count];
        count = 0;
        for (var i = 0; i < listeners.Count; i++)
        {
            if ((listeners[i].Interest & hook) != ListenerInterest.None)
            {
                interested[count++] = listeners[i];
            }
        }

        return interested;
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct AttributeEntry
    {
        internal AttributeEntry(XmlName name, int start, int length, DocumentLocation location)
        {
            Name = name;
            Location = location;
            Start = start;
            Length = length;
        }

        internal XmlName Name { get; }

        internal DocumentLocation Location { get; }

        internal int Start { get; }

        internal int Length { get; }
    }
}
