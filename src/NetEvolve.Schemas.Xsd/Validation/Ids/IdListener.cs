namespace NetEvolve.Schemas.Xsd.Validation.Ids;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Dtd.Validation.Identity;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Core;

/// <summary>
/// The listener of the ID, IDREF, and NOTATION checks (XSD-14, #303; design #146 DP-11): ID uniqueness (<c>cvc-id</c>, clause 2),
/// IDREF and IDREFS resolution (<c>cvc-id</c>, clause 1), and NOTATION values (<c>cvc-datatype-valid</c>).
/// </summary>
/// <remarks>
/// <para>
/// A value takes part when its simple type is the built-in <c>ID</c>, <c>IDREF</c>, <c>IDREFS</c>, or <c>NOTATION</c>, or derives
/// from one of them by restriction, or when it is an item of a list of them, or when it is accepted by a union member of them (the
/// first member in declaration order that accepts the value decides). Only valid values count, because the datatype check has
/// reported the others. A duplicate ID is reported at the second and at every further occurrence. A reference to an ID that is
/// already known is resolved at once; a reference to an unknown name waits for the end of the run, because a later ID may match
/// it, and is then reported at its own location, one issue per occurrence in document order. The listener holds the IDs in a
/// pooled table and the waiting references in a pooled buffer, so a document without ID-typed values allocates nothing.
/// </para>
/// <para>
/// Under XSD 1.1 an ID value binds to one element, so it may repeat on that element. The element that carries an ID attribute
/// owns the value, and the parent element owns the value of an element of type ID. The value of the root element denotes no
/// element, so it is not registered and no IDREF resolves to it. The listener keeps the owner of each ID in a pooled array.
/// Under XSD 1.0 every repeat is a duplicate.
/// </para>
/// <para>
/// Limitations: memory grows with the number of IDs and unresolved references, bounded only by the size of the input. The value of
/// an ID, IDREF, or NOTATION is collapsed (leading and trailing white space is dropped) before it is used. An ID that comes from
/// a default or fixed value is registered like any other (XSD 1.1 allows a value constraint on an ID type). A NOTATION value is
/// resolved without a namespace context (#604): an unprefixed name is looked up in the default namespace in scope of the instance
/// (none when the driver tracks no scope), and a value with a
/// bound prefix is not assessed (an unbound one is reported as cvc-resolve-instance). The notation declarations of the schema are
/// components (#751), so a name that no declaration has in no namespace is reported. An element or attribute that the validator
/// does not hand to the listeners (a skipped or rejected subtree) takes no part. Under XSD 1.0, every ID attribute after the
/// first on one element is reported (#904). ENTITY values (XSD-83) and ID typing of <c>xml:id</c> (#79) are not handled.
/// </para>
/// <para>Not thread-safe; one instance serves one run at a time and may be reused for the next.</para>
/// </remarks>
internal sealed class IdListener : ValidationListener
{
    private const int MaxReportedValue = 64;

    private static readonly XsdRule IdRule = XsdRuleLookup.Find(XsdRuleCodes.CvcId);
    private static readonly XsdRule DatatypeRule = XsdRuleLookup.Find(XsdRuleCodes.CvcDatatypeValid);
    private static readonly XsdRule ComplexTypeRule = XsdRuleLookup.Find(XsdRuleCodes.CvcComplexType);

    private readonly ISimpleValueAssessor _assessor;
    private XsdSchemaSet _schema;
    private readonly bool _oneIdAttribute;
    private readonly DtdIdTable _ids = new();
    private readonly DtdNameStore _pendingNames = new();
    private Pending[] _pending = new Pending[16];
    private int _pendingCount;
    private int _idAttributes;
    private int[] _depthOrdinals = new int[16];
    private int[] _owners = new int[16];
    private int _startDepth;
    private int _owner;
    private bool _inAttribute;
    private XsdIssueReporter? _reporter;
    private INamespaceContext? _namespaces;
    private int _startOrdinal;
    private DocumentLocation _startLocation;

    /// <summary>Initializes a new instance of the <see cref="IdListener"/> class.</summary>
    /// <param name="assessor">The datatype contract, which tells the accepting member of a union.</param>
    /// <param name="schema">The schema set that holds the notation declarations.</param>
    internal IdListener(ISimpleValueAssessor assessor, XsdSchemaSet schema)
    {
        ArgumentNullException.ThrowIfNull(assessor);
        ArgumentNullException.ThrowIfNull(schema);

        _assessor = assessor;
        _schema = schema;
        _oneIdAttribute = schema.Version == XsdVersion.V10;
    }

    /// <summary>Replaces the schema set that the notation declarations are read from, when a schema location hint extended the schema of the run.</summary>
    /// <param name="schema">The extended schema set.</param>
    internal void UseSchema(XsdSchemaSet schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        _schema = schema;
    }

    /// <inheritdoc />
    public override ListenerInterest Interest =>
        ListenerInterest.StartElement | ListenerInterest.Attribute | ListenerInterest.SimpleValue;

    /// <inheritdoc />
    public override void BeginRun(in ValidationRunContext context)
    {
        _reporter = context.Reporter;
        _namespaces = context.Namespaces;
        _ids.Clear();
        _pendingNames.Clear();
        _pendingCount = 0;
        _startOrdinal = 0;
        _startLocation = default;
        _idAttributes = 0;
        _startDepth = 0;
        _owner = 0;
    }

    /// <inheritdoc />
    public override void StartElement(in ElementStartInfo info)
    {
        // The simple value of an element carries no location; its element is the last one that started, because the
        // children of an element with simple content are rejected and never reach a listener.
        _startOrdinal = info.Ordinal;
        _idAttributes = 0;
        _startLocation = info.Location;
        _startDepth = info.Depth;
        if (info.Depth >= _depthOrdinals.Length)
        {
            Array.Resize(ref _depthOrdinals, Math.Max(info.Depth + 1, _depthOrdinals.Length * 2));
        }

        _depthOrdinals[info.Depth] = info.Ordinal;
    }

    /// <inheritdoc />
    public override void Attribute(in AttributeInfo info)
    {
        if (_reporter is not null && info.IsValid && info.Type is not null)
        {
            _inAttribute = true;
            _owner = _startOrdinal;
            Visit(info.Type, info.Value, info.Location, info.IsDefaulted);
            _inAttribute = false;
        }
    }

    /// <inheritdoc />
    public override void SimpleValue(in SimpleValueInfo info)
    {
        if (_reporter is not null && info.IsValid && info.Type is not null)
        {
            var location = info.Ordinal == _startOrdinal ? _startLocation : default;
            // The parent owns the ID of an element; the root has none, so its value denotes no element (-1).
            _owner = _startDepth > 1 ? _depthOrdinals[_startDepth - 1] : (_startDepth == 1 ? -1 : 0);
            Visit(info.Type, info.Value, location, info.IsDefaulted);
        }
    }

    /// <inheritdoc />
    public override void EndRun()
    {
        var count = _pendingCount;
        _pendingCount = 0;
        for (var i = 0; i < count; i++)
        {
            var pending = _pending[i];
            var token = _pendingNames.Get(pending.Start, pending.Length);
            if (!_ids.Contains(token))
            {
                _reporter!.Report(
                    IdRule,
                    pending.Location,
                    $"There is no ID with the value '{Shorten(token)}' for this reference.",
                    "cvc-id.1"
                );
            }
        }
    }

    // Follows the restriction chain, the items of a list, and the accepting member of a union down to a type of this check.
    private void Visit(IXsdComponent? type, ReadOnlySpan<char> value, DocumentLocation location, bool defaulted)
    {
        while (type is not null)
        {
            switch (type)
            {
                case XsdBuiltInType builtIn:
                    Apply(KindOf(builtIn.Name), value, location, defaulted);
                    return;
                case SimpleTypeDefinition definition:
                    var kind = KindOf(definition.Name);
                    if (kind != IdKind.None)
                    {
                        Apply(kind, value, location, defaulted);
                        return;
                    }

                    switch (definition.Variety)
                    {
                        case DatatypeVariety.List:
                            // A restriction copies the item type of its base; the built-in IDREFS and ENTITIES have none, so walk to the base.
                            if (definition.ItemType is null)
                            {
                                type = definition.BaseType;
                                break;
                            }

                            VisitItems(definition.ItemType, value, location, defaulted);
                            return;
                        case DatatypeVariety.Union:
                            VisitMember(definition, value, location, defaulted);
                            return;
                        default:
                            type = definition.BaseType;
                            break;
                    }

                    break;
                default:
                    return;
            }
        }
    }

    private void VisitItems(
        IXsdComponent? itemType,
        ReadOnlySpan<char> value,
        DocumentLocation location,
        bool defaulted
    )
    {
        var cursor = new XsdListCursor(new TextRange(0, value.Length));
        while (cursor.TryNext(value, out var item))
        {
            Visit(itemType, value.Slice(item.Offset, item.Length), location, defaulted);
        }
    }

    private void VisitMember(
        SimpleTypeDefinition union,
        ReadOnlySpan<char> value,
        DocumentLocation location,
        bool defaulted
    )
    {
        for (var i = 0; i < union.MemberTypes.Count; i++)
        {
            if (_assessor.Assess(union.MemberTypes[i], value, out _).IsValid)
            {
                Visit(union.MemberTypes[i], value, location, defaulted);
                return;
            }
        }
    }

    private void Apply(IdKind kind, ReadOnlySpan<char> value, DocumentLocation location, bool defaulted)
    {
        if (kind == IdKind.None)
        {
            return;
        }

        var cursor = new XsdListCursor(new TextRange(0, value.Length));
        while (cursor.TryNext(value, out var item))
        {
            var token = value.Slice(item.Offset, item.Length);
            switch (kind)
            {
                case IdKind.Id:
                    Register(token, location, defaulted);
                    return;
                case IdKind.Notation:
                    CheckNotation(token, location);
                    return;
                default:
                    // IDREF is one token and IDREFS is a list of them; a valid IDREF value has no second token.
                    Resolve(token, location);
                    break;
            }
        }
    }

    private void Register(ReadOnlySpan<char> token, DocumentLocation location, bool defaulted)
    {
        // XSD 1.0 allows one ID attribute per element, declared or matched by a wildcard (cvc-complex-type, clause 5.2); XSD 1.1 allows several.
        if (_oneIdAttribute && _inAttribute && !defaulted && ++_idAttributes > 1)
        {
            _reporter!.Report(
                ComplexTypeRule,
                location,
                $"The element has a further attribute of type ID: '{Shorten(token)}'.",
                "cvc-complex-type.5.2"
            );
        }

        if (_owner < 0 && !_oneIdAttribute)
        {
            return;
        }

        // A default or fixed value takes part: XSD 1.1 allows a value constraint on an ID type.
        if (_ids.TryAdd(token, int.MaxValue) == DtdIdAddResult.Added)
        {
            if (_ids.Count > _owners.Length)
            {
                Array.Resize(ref _owners, _owners.Length * 2);
            }

            _owners[_ids.Count - 1] = _owner;
        }
        else if (_oneIdAttribute || _owners[_ids.IndexOf(token)] != _owner)
        {
            _reporter!.Report(
                IdRule,
                location,
                $"The value '{Shorten(token)}' is already the ID of another element or attribute.",
                "cvc-id.2"
            );
        }
    }

    // A reference to a known ID is done; any other name may still match a later ID and waits for the end of the run.
    private void Resolve(ReadOnlySpan<char> token, DocumentLocation location)
    {
        if (_ids.Contains(token))
        {
            return;
        }

        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pending.Length * 2);
        }

        _pending[_pendingCount++] = new Pending(_pendingNames.Append(token), token.Length, location);
    }

    private void CheckNotation(ReadOnlySpan<char> token, DocumentLocation location)
    {
        if (token.IndexOf(':') >= 0)
        {
            return;
        }

        // An unprefixed name belongs to the default namespace in scope (Datatypes 1.1, 4.1.3, QName and NOTATION value mapping).
        var space = string.Empty;
        if (_namespaces is not null && _namespaces.TryResolvePrefix([], out var declared) && declared is not null)
        {
            space = declared;
        }

        if (!_schema.TryGet(XsdComponentKind.Notation, new XPathQName(space, token.ToString()), out _))
        {
            _reporter!.Report(
                DatatypeRule,
                location,
                $"The value '{Shorten(token)}' is not valid: no notation declaration has this name.",
                null
            );
        }
    }

    private static IdKind KindOf(XPathQName name)
    {
        var kind = name.LocalName switch
        {
            "ID" => IdKind.Id,
            "IDREF" or "IDREFS" => IdKind.IdRef,
            "NOTATION" => IdKind.Notation,
            _ => IdKind.None,
        };
        return
            kind != IdKind.None && string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
            ? kind
            : IdKind.None;
    }

    private static string Shorten(ReadOnlySpan<char> value) =>
        value.Length <= MaxReportedValue ? value.ToString() : $"{value.Slice(0, MaxReportedValue).ToString()}...";

    private enum IdKind
    {
        None = 0,
        Id = 1,
        IdRef = 2,
        Notation = 3,
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct Pending
    {
        internal Pending(int start, int length, DocumentLocation location)
        {
            Start = start;
            Length = length;
            Location = location;
        }

        internal int Start { get; }

        internal int Length { get; }

        internal DocumentLocation Location { get; }
    }
}
