namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The cast to an atomic type that a schema provider defines (Functions and Operators, 17.1): the value is cast to the nearest built-in
/// ancestor type through the casting table, and the lexical form of the result must be valid for the user-defined type, whose whitespace and
/// facets the provider checks. The result keeps the value of the built-in type and gets the annotation of the user-defined type.
/// </summary>
/// <remarks>
/// A string or untyped source is checked as written, so a pattern facet sees the lexical form the author wrote; every other source is cast
/// to the built-in ancestor first and checked as its canonical lexical form. Immutable and thread-safe when the type view is.
/// </remarks>
internal sealed class UserAtomicCast
{
    private readonly IXPathSchemaType _type;
    private readonly CastingTable _table;

    /// <summary>Initializes a new instance of the <see cref="UserAtomicCast"/> class.</summary>
    /// <param name="handle">The handle of the user-defined type.</param>
    /// <param name="type">The view of the type that validates a lexical form.</param>
    /// <param name="table">The casting table.</param>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="handle"/> is not a user-defined type.</exception>
    public UserAtomicCast(XdmTypeId handle, IXPathSchemaType type, CastingTable table)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(handle.Value, XdmUserTypes.FirstHandle);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(table);

        Handle = handle;
        BuiltIn = XdmUserTypes.BuiltInAncestor(handle);
        _type = type;
        _table = table;
    }

    /// <summary>Gets the handle of the user-defined type.</summary>
    public XdmTypeId Handle { get; }

    /// <summary>Gets the nearest built-in ancestor type, the target of the casting table.</summary>
    public XdmTypeId BuiltIn { get; }

    /// <summary>Casts an atomic value.</summary>
    /// <param name="source">The value.</param>
    /// <param name="namespaces">The namespaces that resolve the prefix of a lexical form, <see langword="null"/> when the operand may not be cast from its lexical form.</param>
    /// <param name="result">The converted value, <see langword="default"/> unless the status is <see cref="CastStatus.Ok"/>.</param>
    /// <param name="unboundedTemporal">Whether a date, time, or duration beyond the cap is kept.</param>
    /// <param name="xsd11Floating">Whether the built-in ancestor reads <c>+INF</c>; the type still checks the lexical form itself.</param>
    /// <returns>The status; a lexical form that the type does not accept is <see cref="CastStatus.InvalidLexical"/> (FORG0001).</returns>
    public CastStatus TryCast(
        in XdmItem source,
        INamespaceContext? namespaces,
        out XdmItem result,
        bool unboundedTemporal = false,
        bool xsd11Floating = false
    )
    {
        result = default;
        var table = _table.With(unboundedTemporal, xsd11Floating);
        var effective = XdmUserTypes.BuiltInAncestor(source.TypeId);
        var text = ReadText(in source, effective);
        XdmItem value;
        if (text is not null)
        {
            if (!_type.TryValidate(text, out var normalized))
            {
                return CastStatus.InvalidLexical;
            }

            // The normalized form takes the place of the text, as a string or untyped value of the kind of the source.
            var normalizedSource =
                effective == XdmTypeId.UntypedAtomic
                    ? XdmItem.FromUntypedAtomic(normalized)
                    : XdmItem.FromString(normalized);
            var status = table.TryCast(in normalizedSource, BuiltIn, namespaces, out value);
            if (status != CastStatus.Ok)
            {
                return status;
            }
        }
        else
        {
            var status = table.TryCast(in source, BuiltIn, namespaces, out value);
            if (status != CastStatus.Ok)
            {
                return status;
            }

            if (
                table.TryCast(in value, XdmTypeId.XsString, out var canonical) != CastStatus.Ok
                || !canonical.TryGetString(out var form)
                || !_type.TryValidate(form!, out _)
            )
            {
                return CastStatus.InvalidLexical;
            }
        }

        result = value.WithTypeId(Handle);
        return CastStatus.Ok;
    }

    private static string? ReadText(in XdmItem source, XdmTypeId effective)
    {
        if (effective == XdmTypeId.UntypedAtomic)
        {
            return source.TryGetUntypedAtomic(out var untyped) ? untyped : null;
        }

        return XdmTypes.IsDerivedFrom(effective, XdmTypeId.XsString) && source.TryGetString(out var text) ? text : null;
    }
}
