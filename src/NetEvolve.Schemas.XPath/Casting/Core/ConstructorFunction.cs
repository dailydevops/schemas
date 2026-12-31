namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Derived;
using NetEvolve.Schemas.XPath.Casting.Temporal;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The constructor function of an atomic type, <c>xs:T($arg as xs:anyAtomicType?) as xs:T?</c> (XPath 2.0, 3.10.4): the argument is
/// atomized by the function conversion rules, the empty sequence gives the empty sequence, and a value is cast to the type.
/// </summary>
/// <remarks>
/// Stateless apart from the immutable table, so it is safe to share. The lowering of a call binds a copy to the namespaces of the static
/// context for a target that resolves the prefix of a lexical form (<c>xs:QName</c>), see <see cref="BindTo(Expression, XPathStaticContext)"/>.
/// </remarks>
internal sealed class ConstructorFunction : XPathFunction
{
    private static readonly XPathParameterType[] Parameters = [new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne)];

    private static readonly XdmTypeId DateTimeStampType = XdmTypes.Get("dateTimeStamp");

    private readonly XdmTypeId _target;
    private readonly UserAtomicCast? _user;
    private readonly CastingTable _table;
    private readonly bool _bound;
    private readonly bool _numeric;
    private readonly INamespaceContext? _namespaces;

    /// <summary>Initializes a new instance of the <see cref="ConstructorFunction"/> class.</summary>
    /// <param name="name">The expanded name of the function, the name of the type.</param>
    /// <param name="target">The type.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="user">The cast to a user-defined type of a schema provider, <see langword="null"/> for a built-in type.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="target"/> is <see langword="default"/>.</exception>
    public ConstructorFunction(XPathQName name, XdmTypeId target, CastingTable table, UserAtomicCast? user = null)
        : base(name, 1, 1, Parameters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target.Value, 1);
        ArgumentNullException.ThrowIfNull(table);

        _target = target;
        _table = table;
        _user = user;
    }

    private ConstructorFunction(XPathQName name, CastingTable table)
        : this(name, XdmTypeId.XsDouble, table) => _numeric = true;

    /// <summary>Creates the constructor function of the union type <c>xs:numeric</c> (XPath 3.1, 3.18.3), see <see cref="NumericCast"/>.</summary>
    /// <param name="table">The casting table.</param>
    /// <returns>The function.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    public static ConstructorFunction Numeric(CastingTable table) =>
        new(new XPathQName(XdmTypes.SchemaNamespace, "numeric"), table);

    private ConstructorFunction(ConstructorFunction source, INamespaceContext? namespaces)
        : this(source.Name, source._target, source._table, source._user)
    {
        _bound = true;
        _namespaces = namespaces;
    }

    /// <summary>Binds the function to the static context of one call.</summary>
    /// <param name="argument">The syntax of the argument of the call.</param>
    /// <param name="statics">The static context of the call.</param>
    /// <returns>
    /// This function when its target does not depend on the namespaces; otherwise a copy that casts as <c>cast as xs:T?</c> does, with the namespaces
    /// of the static context and the rule of the language version (see <see cref="CastingLowerings.NamespacesFor"/>).
    /// </returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ConstructorFunction BindTo(Expression argument, XPathStaticContext statics)
    {
        ArgumentNullException.ThrowIfNull(argument);
        ArgumentNullException.ThrowIfNull(statics);

        return _table.IsNamespaceSensitive(_user?.BuiltIn ?? _target)
            ? new ConstructorFunction(
                this,
                CastingLowerings.NamespacesFor(argument, statics, _table, _user?.BuiltIn ?? _target)
            )
            : Rebound(statics);
    }

    /// <summary>Binds the function to the static context of a function item, a named reference or <c>fn:function-lookup</c>.</summary>
    /// <param name="statics">The static context.</param>
    /// <returns>
    /// This function when its target does not depend on the namespaces; otherwise a copy that casts any string or untyped value against the
    /// namespaces of the static context (function items exist in XPath 3.0 and 3.1 only, which allow that).
    /// </returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="statics"/> is <see langword="null"/>.</exception>
    public ConstructorFunction BindTo(XPathStaticContext statics)
    {
        ArgumentNullException.ThrowIfNull(statics);

        return _table.IsNamespaceSensitive(_user?.BuiltIn ?? _target)
            ? new ConstructorFunction(this, new StaticNamespaceContext(statics))
            : Rebound(statics);
    }

    // A user-defined type keeps the table of its registration. Another table casts differently only for a temporal target under the
    // opt-in and for a float or double target (xs:numeric included), a year-carrying temporal type, a string type, and xs:anyURI under
    // XPath 4.0.
    private ConstructorFunction Rebound(XPathStaticContext statics)
    {
        // The version is checked first: the types of XSD 1.1 are only looked up for XPath 4.0.
        var xsd11 =
            statics.Version == XPathVersion.V40
            && (
                _target == XdmTypeId.XsDouble
                || _target == XdmTypeId.XsFloat
                || _target == XdmTypeId.AnyUri
                || TemporalConversions.HasYear(_target)
                || DerivedRegistration.IsXsd11StringType(_target)
            );
        if (_user is not null || !(statics.UnboundedTemporal || xsd11))
        {
            return this;
        }

        var table = _table.For(statics);
        var bound = _numeric ? new ConstructorFunction(Name, table) : new ConstructorFunction(Name, _target, table);
        bound.CopyDeclarationsFrom(this);
        return bound;
    }

    /// <inheritdoc />
    /// <remarks><c>xs:dateTimeStamp</c> and <c>xs:numeric</c> are types of XPath 3.1 alone, so their constructor functions are too.</remarks>
    public override XPathVersionMask Versions =>
        _target == DateTimeStampType || _numeric ? XPathVersionMask.V31 : XPathVersionMask.All;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(invocation.Arguments.Length, 1);

        var argument = invocation.Arguments[0];
        if (argument.Count == 0)
        {
            invocation.Result = XdmSequence.Empty;
            return XPathEvaluationStatus.Ok;
        }

        var status = Cast(argument[0], invocation.Context, out var result);
        if (status == CastStatus.Ok)
        {
            invocation.Result = XdmSequence.Create(result);
            return XPathEvaluationStatus.Ok;
        }

        invocation.Diagnostic = XPathDiagnostic.Create(status.ToErrorCode());
        return XPathEvaluationStatus.Error;
    }

    // The function of a schema type (fn:schema-type) is bound to no static context, so the running evaluation adds its flags (#3439).
    private CastStatus Cast(in XdmItem source, XPathEvaluationContext context, out XdmItem result)
    {
        var table = _table.For(context);
        return _numeric ? NumericCast.TryCast(table, in source, out result)
            : _user is not null
                ? _user.TryCast(in source, _namespaces, out result, context.UnboundedTemporal, context.Xsd11Floating)
            : _bound ? table.TryCast(in source, _target, _namespaces, out result)
            : table.TryCast(in source, _target, out result);
    }
}
