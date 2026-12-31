namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Builds the <c>fn:schema-type-record</c> of a built-in type, of a simple type of a schema provider, or of a complex type that the
/// provider or the typed document describes (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407). A field that the specification
/// calls absent has no entry.
/// </summary>
/// <remarks>
/// <para>
/// An anonymous type has no <c>name</c> entry. Two records are deep-equal when they describe the same type, so the function items of
/// the fields compare the name of a named type and the identity of an anonymous one.
/// </para>
/// <para>
/// Limitations: a list or union type of a provider has no <c>constructor</c>; an anonymous list or union type has no representation, so
/// a node of such a type reports its built-in data model type; a complex type is described only when the provider implements
/// <see cref="IXdmSchemaTypeSource"/> and the typed document <see cref="IXdmNodeTypeSource"/>, which the XSD provider and its annotated
/// result do.
/// </para>
/// </remarks>
internal static class SchemaTypeRecord
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    /// <summary>The static context that resolves the type names of the signatures.</summary>
    internal static readonly XPathStaticContext Statics = new XPathStaticContext.Builder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("fn", FunctionNamespace)
        .WithNamespace("xs", XdmTypes.SchemaNamespace)
        .Build();

    private static readonly XdmTypeId AnyType = XdmTypes.Get("anyType");
    private static readonly XdmTypeId AnySimpleType = XdmTypes.Get("anySimpleType");
    private static readonly XdmTypeId AnyAtomicType = XdmTypes.Get("anyAtomicType");

    private static readonly XPathParameterType AnyAtomicArgument = new(
        XPathItemType.AnyAtomic,
        Syntax.Tree.Occurrence.ExactlyOne
    );

    private static readonly LabeledRecordType Label = BuiltInRecordTypes.TryGet(
        new XPathQName(FunctionNamespace, "schema-type-record"),
        out var label
    )
        ? label
        : throw new InvalidOperationException("fn:schema-type-record is not a built-in record type.");

    /// <summary>Describes the type of a type annotation.</summary>
    /// <param name="id">The handle of a built-in type or of a user-defined atomic type.</param>
    /// <param name="provider">The schema provider of the static context.</param>
    /// <returns>The record.</returns>
    public static XdmSequence Of(XdmTypeId id, IXPathSchemaProvider? provider) =>
        Record(FromId(id, provider), provider);

    /// <summary>Describes a complex type.</summary>
    /// <param name="type">The complex type.</param>
    /// <param name="provider">The schema provider of the static context.</param>
    /// <returns>The record.</returns>
    public static XdmSequence Of(IXdmComplexTypeView type, IXPathSchemaProvider? provider) =>
        Record(new SchemaType(type.Name, default, null, type), provider);

    /// <summary>Describes a named type of the in-scope schema types.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="provider">The schema provider of the static context.</param>
    /// <returns>The record, or the empty sequence when no type of that name is in scope.</returns>
    public static XdmSequence Of(XPathQName name, IXPathSchemaProvider? provider) =>
        Find(name, provider) is { } type ? Record(type, provider) : XdmSequence.Empty;

    private static XdmSequence Of(in XdmTypeRef reference, IXPathSchemaProvider? provider) =>
        reference.Complex is { } complex ? Of(complex, provider)
        : reference.Name != default ? Of(reference.Name, provider)
        : reference.Id != default ? Of(reference.Id, provider)
        : XdmSequence.Empty;

    private static SchemaType FromId(XdmTypeId id, IXPathSchemaProvider? provider)
    {
        if (!XdmUserTypes.TryGetName(id, out var name))
        {
            return new(new XPathQName(XdmTypes.SchemaNamespace, XdmTypes.NameOf(id)!), id, null);
        }

        IXPathSchemaType? view = null;
        if (XdmUserTypes.IsAnonymous(id))
        {
            // Only the provider that registered the type can describe it; without it the type reports its nearest named ancestor.
            return provider is not null && XdmUserTypes.TryGetAnonymousView(provider, id, out view) && view is not null
                ? new(default, id, view)
                : FromId(XdmUserTypes.NearestNamed(id), provider);
        }

        _ = provider?.TryGetSimpleType(name, out view);
        return new(name, id, view);
    }

    // A handle of default stands for a type that has none: xs:numeric, and the list and union types of a provider.
    private static SchemaType? Find(XPathQName name, IXPathSchemaProvider? provider)
    {
        if (name.NamespaceName == XdmTypes.SchemaNamespace)
        {
            return name.LocalName == "numeric" ? new SchemaType(name, default, null)
                : XdmTypes.TryGet(name.NamespaceName, name.LocalName, out var builtIn) ? FromId(builtIn, provider)
                : null;
        }

        if (
            provider is IXdmSchemaTypeSource source
            && source.TryGetComplexType(in name, out var complex)
            && complex is not null
        )
        {
            return new SchemaType(name, default, null, complex);
        }

        if (provider is null || !provider.TryGetSimpleType(name, out var view) || view is null)
        {
            return null;
        }

        if (view.Variety != XPathSchemaTypeVariety.Atomic)
        {
            return new SchemaType(name, default, view);
        }

        return XdmUserTypes.TryResolve(provider, name, out var id, out _) ? new SchemaType(name, id, view) : null;
    }

    private static XdmSequence Record(SchemaType type, IXPathSchemaProvider? provider)
    {
        var numeric = type.View is null && type.Id == default && type.Complex is null;
        var complex = type.Complex is not null || type.Id == AnyType || type.Id == XdmTypeId.Untyped;
        var atomic = XdmTypes.IsAtomic(type.Id);
        var list =
            type.View?.Variety == XPathSchemaTypeVariety.List
            || (
                type.Name.NamespaceName == XdmTypes.SchemaNamespace
                && type.Name.LocalName is "ENTITIES" or "IDREFS" or "NMTOKENS"
            );
        var variety =
            type.Complex is { } described ? described.Variety
            : complex ? "mixed"
            : type.Id == AnySimpleType ? null
            : atomic ? "atomic"
            : list ? "list"
            : "union";

        var record = XdmMap.Empty;
        var prefix = type.Name.NamespaceName == XdmTypes.SchemaNamespace ? "xs" : null;
        if (type.Name != default)
        {
            Put(
                "name",
                XdmItem.FromQName(new XdmQName(new XsdQName(type.Name.NamespaceName, type.Name.LocalName), prefix))
            );
        }

        Put("is-simple", XdmItem.FromBoolean(!complex));
        PutField("base-type", FieldKind.BaseType);
        if (atomic && type.Id != AnyAtomicType)
        {
            PutField("primitive-type", FieldKind.PrimitiveType);
        }

        if (variety is not null)
        {
            Put("variety", XdmItem.FromString(variety));
        }

        if (type.Complex is { Variety: "simple" })
        {
            PutField("simple-content-type", FieldKind.SimpleContentType);
        }

        if (!complex && variety is "union" or "list")
        {
            PutField("members", FieldKind.Members);
        }

        // A generalized atomic type: an atomic type, or a pure union, which has no facet of its own.
        if (
            atomic
            || numeric
            || (
                type.View?.Variety == XPathSchemaTypeVariety.Union
                && type.View.BaseTypeName == new XPathQName(XdmTypes.SchemaNamespace, "anySimpleType")
            )
        )
        {
            PutField("matches", FieldKind.Matches);
        }

        if (Constructor(type) is { } constructor)
        {
            var field = new Field(type, FieldKind.Constructor, provider, constructor);
            Put("constructor", XdmItem.FromFunction(field));
        }

        return record.WithLabel(Label).ToSequence();

        void Put(string key, XdmItem value) => record = record.Put(XdmItem.FromString(key), XdmSequence.Create(value));

        void PutField(string key, FieldKind kind) =>
            Put(key, XdmItem.FromFunction(new Field(type, kind, provider, null)));
    }

    private static XPathFunction? Constructor(SchemaType type)
    {
        if (type.Complex is not null)
        {
            return null;
        }

        var table = CastingCatalog.Default.Table;
        if (type.View is null)
        {
            if (type.Id == default)
            {
                return ConstructorFunction.Numeric(table);
            }

            if (type.Name.LocalName is "ENTITIES" or "IDREFS" or "NMTOKENS")
            {
                var item = XdmTypes.Get(
                    type.Name.LocalName == "ENTITIES"
                        ? "ENTITY"
                        : type.Name.LocalName.Substring(0, type.Name.LocalName.Length - 1)
                );
                return new ListConstructorFunction(type.Name, item, table);
            }
        }

        if (type.Id == default)
        {
            return null;
        }

        var builtIn = XdmUserTypes.BuiltInAncestor(type.Id);
        if (!table.IsTarget(builtIn) || table.IsNamespaceSensitive(builtIn))
        {
            return null;
        }

        if (type.Id == builtIn)
        {
            return new ConstructorFunction(type.Name, type.Id, table);
        }

        return type.View is null
            ? null
            : new ConstructorFunction(type.Name, type.Id, table, new UserAtomicCast(type.Id, type.View, table));
    }

    private static XdmSequence BaseType(SchemaType type, IXPathSchemaProvider? provider)
    {
        if (type.Complex is { } complex)
        {
            return Of(complex.BaseType, provider);
        }

        if (type.Id != default)
        {
            var parent = XdmTypes.ParentOf(type.Id);
            return parent == default ? XdmSequence.Empty : Of(parent, provider);
        }

        return Of(type.View?.BaseTypeName ?? new XPathQName(XdmTypes.SchemaNamespace, "anySimpleType"), provider);
    }

    private static XdmSequence PrimitiveType(SchemaType type, IXPathSchemaProvider? provider)
    {
        var current = type.Id;
        while (XdmTypes.ParentOf(current) != AnyAtomicType)
        {
            current = XdmTypes.ParentOf(current);
        }

        return Of(current, provider);
    }

    private static IReadOnlyList<XPathQName> MemberNames(SchemaType type)
    {
        if (type.View is { } view)
        {
            return view.Variety == XPathSchemaTypeVariety.List ? [view.ItemTypeName!.Value] : view.MemberTypeNames;
        }

        string[] locals = type.Name.LocalName switch
        {
            "numeric" => ["double", "float", "decimal"],
            "ENTITIES" => ["ENTITY"],
            "IDREFS" => ["IDREF"],
            "NMTOKENS" => ["NMTOKEN"],
            _ => [],
        };
        var names = new XPathQName[locals.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = new XPathQName(XdmTypes.SchemaNamespace, locals[i]);
        }

        return names;
    }

    private static XdmSequence Members(SchemaType type, IXPathSchemaProvider? provider)
    {
        var names = MemberNames(type);
        var items = new List<XdmItem>(names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            var member = Of(names[i], provider);
            for (var j = 0; j < member.Count; j++)
            {
                items.Add(member[j]);
            }
        }

        return XdmSequence.Create([.. items]);
    }

    // The depth bounds a union that names itself.
    private static bool Matches(SchemaType type, in XdmItem value, IXPathSchemaProvider? provider, int depth)
    {
        if (type.Id != default)
        {
            return XdmTypes.IsDerivedFrom(value.TypeId, type.Id);
        }

        if (depth > 32)
        {
            return false;
        }

        var names = MemberNames(type);
        for (var i = 0; i < names.Count; i++)
        {
            if (Find(names[i], provider) is { } member && Matches(member, in value, provider, depth + 1))
            {
                return true;
            }
        }

        return false;
    }

    private readonly struct SchemaType(
        XPathQName name,
        XdmTypeId id,
        IXPathSchemaType? view,
        IXdmComplexTypeView? complex = null
    )
    {
        public IXdmComplexTypeView? Complex { get; } = complex;

        public XPathQName Name { get; } = name;

        public XdmTypeId Id { get; } = id;

        public IXPathSchemaType? View { get; } = view;
    }

    private enum FieldKind
    {
        BaseType,
        PrimitiveType,
        Members,
        Matches,
        Constructor,
        SimpleContentType,
    }

    private sealed class Field : XdmFunction
    {
        private readonly SchemaType _type;
        private readonly FieldKind _kind;
        private readonly IXPathSchemaProvider? _provider;
        private readonly XPathFunction? _constructor;

        public Field(SchemaType type, FieldKind kind, IXPathSchemaProvider? provider, XPathFunction? constructor)
            : base(kind == FieldKind.Constructor && type.Name != default ? type.Name : null, SignatureOf(kind))
        {
            _type = type;
            _kind = kind;
            _provider = provider;
            _constructor = constructor;
        }

        private static FunctionSignature SignatureOf(FieldKind kind)
        {
            var (parameter, result) = kind switch
            {
                FieldKind.Members => (null, "fn:schema-type-record*"),
                FieldKind.Matches => ("xs:anyAtomicType", "xs:boolean"),
                FieldKind.Constructor => ("xs:anyAtomicType?", "xs:anyAtomicType*"),
                _ => (null, "fn:schema-type-record?"),
            };
            return new FunctionSignature(
                parameter is null ? [] : [SchemaTypeAwareFunction.Bind(parameter)],
                SchemaTypeAwareFunction.Bind(result)
            );
        }

        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            switch (_kind)
            {
                case FieldKind.BaseType:
                    return BaseType(_type, _provider);
                case FieldKind.PrimitiveType:
                    return PrimitiveType(_type, _provider);
                case FieldKind.Members:
                    return Members(_type, _provider);
                case FieldKind.SimpleContentType:
                    return Of(_type.Complex!.SimpleContentType, _provider);
                case FieldKind.Matches:
                    var value = FunctionConversion.Convert(
                        arguments[0],
                        AnyAtomicArgument,
                        context.Annotations,
                        context.Limits,
                        context
                    );
                    return XdmSequence.Create(XdmItem.FromBoolean(Matches(_type, value[0], _provider, 0)));
                default:
                    return _constructor!.Call(context, arguments);
            }
        }

        // Two records of the same type are deep-equal (the rules of the three functions), so their fields are equivalent.
        internal override bool IsRecognizablyEquivalent(XdmFunction other, XPathEvaluationContext context, int depth) =>
            other is Field field && field._kind == _kind && Describes(field._type, _type);

        // A named type is the same by its name; an anonymous one has none, so the handle or the identity of the definition decides.
        private static bool Describes(in SchemaType left, in SchemaType right) =>
            left.Name != default
                ? left.Name == right.Name
                : right.Name == default
                    && left.Id == right.Id
                    && ReferenceEquals(left.Complex?.Identity, right.Complex?.Identity);
    }
}
