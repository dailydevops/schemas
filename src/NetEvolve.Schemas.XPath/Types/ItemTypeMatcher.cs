namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An item type bound against a static context: <c>item()</c>, an atomic type, or a kind test (XPath 2.0, 2.5.3 and 2.5.4).
/// An immutable struct; matching an item does not allocate.
/// </summary>
/// <remarks>
/// Limitations: complex types of a schema provider are not in scope yet (DEF-40, #52); atomic, list, and union types of the provider are (an item matches a list type when it matches the item type, a union type when it matches a member type);
/// <c>schema-element()</c> and <c>schema-attribute()</c> match through the declarations of the provider (see <see cref="SchemaDeclarationMatcher"/>), but not inside <c>document-node()</c>, where they still raise XPST0008;
/// a nilled element matches <c>element(N, T?)</c> and does not match <c>element(N, T)</c>, as far as the annotation source reports it. A map test matches a map item by the types of its keys and values, an array test matches an array item by the types of its members (XPath 3.1, 2.5.5.6), and an array or a map also matches the function tests by its signature. A function test matches a function item by the signature of the item (see <see cref="FunctionSignature"/>).
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal readonly struct ItemTypeMatcher
{
    private readonly ItemTypeKind _kind;
    private readonly XPathNodeTest _test;
    private readonly XdmTypeId _type;

    // The signature of a typed function test, or the matcher of the members of a typed array test: one slot, so that the struct does not grow for every compiled type.
    private readonly object? _detail;

    // An element test with a type name and without the nillable marker rejects a nilled element (XPath 2.0, 2.5.4.4).
    private readonly bool _rejectNilled;

    private ItemTypeMatcher(
        ItemTypeKind kind,
        XPathNodeTest test,
        XdmTypeId type,
        object? detail = null,
        bool rejectNilled = false
    )
    {
        _rejectNilled = rejectNilled;
        _kind = kind;
        _test = test;
        _type = type;
        _detail = detail;
    }

    /// <summary>Gets a value indicating whether every item matches.</summary>
    public bool IsAnyItem => _kind == ItemTypeKind.AnyItem;

    /// <summary>Gets a value indicating whether the item type is <c>xs:numeric</c>, the union of <c>xs:decimal</c>, <c>xs:float</c>, and <c>xs:double</c> (XPath 3.1, 2.5.1).</summary>
    public bool IsNumeric => _kind == ItemTypeKind.Numeric;

    /// <summary>Gets the type of an atomic type, or the type annotation that an element or attribute test names; <see langword="default"/> when there is none.</summary>
    public XdmTypeId Type => _type;

    /// <summary>Gets the signature of a typed function test; <see langword="null"/> for <c>function(*)</c> and for every other matcher.</summary>
    public FunctionSignature? FunctionSignature =>
        _detail as FunctionSignature ?? (_detail as AnnotatedFunctionTest)?.Signature;

    /// <summary>
    /// Determines whether a function item satisfies the annotation assertions of a function test (XQuery 4.0): each assertion names an annotation that the
    /// function has with the same values, and the assertion <c>%public</c> holds for every function that is not <c>%private</c>.
    /// </summary>
    /// <param name="function">The function item.</param>
    /// <returns><see langword="true"/> when the test has no assertion, or the function satisfies all of them.</returns>
    public bool AnnotationsHold(XdmFunction function) =>
        _detail is not AnnotatedFunctionTest annotated || annotated.Holds(function);

    /// <summary>Gets the labeled record type of a labeled record test; <see langword="null"/> for every other matcher.</summary>
    public LabeledRecordType? LabeledRecord => _kind == ItemTypeKind.LabeledRecord ? (LabeledRecordType)_detail! : null;

    /// <summary>Binds an item type.</summary>
    /// <param name="itemType">The syntax of the item type.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns>The matcher.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a type name is not a built-in type (XPST0051), or a schema declaration is named (XPST0008).</exception>
    public static ItemTypeMatcher Bind(ItemType itemType, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(context);

        // A named item type is its definition, bound against the context of its declaration.
        itemType = NamedItemTypes.Expand(itemType, context, out context)!;
        if (LabeledRecordTypes.TryResolve(itemType, context, out var labeled))
        {
            return new(ItemTypeKind.LabeledRecord, default, default, labeled);
        }

        switch (itemType)
        {
            case AnyItemType:
                return new(ItemTypeKind.AnyItem, default, default);
            case AtomicType atomic when IsNumericName(atomic.Name, context):
                return new(ItemTypeKind.Numeric, default, default);
            case AtomicType atomic when IsErrorName(atomic.Name, context):
                return new(ItemTypeKind.Never, default, default);
            case AtomicType atomic
                when TryResolveStructured(atomic.Name, context, CastingCatalog.Default.Table, out var structured):
                return new(ItemTypeKind.AtomicSet, default, default, structured!.LeafTypes);
            case AtomicType atomic:
                return new(ItemTypeKind.Atomic, default, ResolveAtomic(atomic.Name, context));
            case KindItemType kind:
                return BindKindTest(kind.Test, context);
            case ParenthesizedItemType parenthesized:
                return Bind(parenthesized.Inner, context);
            case JNodeType jnode:
                return new(ItemTypeKind.JNode, default, default, JNodeTypeMatcher.Create(jnode, context));
            case AnyArrayTest:
                return new(ItemTypeKind.Array, default, default);
            case TypedArrayTest typedArray:
                return new(
                    ItemTypeKind.Array,
                    default,
                    default,
                    SequenceTypeMatcher.Create(typedArray.MemberType, context)
                );
            case AnyFunctionTest anyFunction:
                return AnnotatedFunction(anyFunction.Annotations, null, context)
                    ?? new(ItemTypeKind.Function, default, default);
            case TypedFunctionTest typed:
                var typedSignature = BindSignature(typed, context);
                return AnnotatedFunction(typed.Annotations, typedSignature, context)
                    ?? new(ItemTypeKind.Function, default, default, typedSignature);
            case AnyMapTest:
                return new(ItemTypeKind.Map, default, default);
            case ChoiceItemType choice:
                var alternatives = new ItemTypeMatcher[choice.Alternatives.Count];
                for (var i = 0; i < alternatives.Length; i++)
                {
                    alternatives[i] = Bind(choice.Alternatives[i], context);
                }

                return new(ItemTypeKind.Choice, default, default, alternatives);
            case EnumerationType enumeration:
                return new(
                    ItemTypeKind.Enumeration,
                    default,
                    default,
                    new HashSet<string>(enumeration.Values, StringComparer.Ordinal)
                );
            case AnyRecordTest:
                return new(ItemTypeKind.AnyRecord, default, default);
            case TypedRecordTest record:
                var fields = new RecordFieldMatcher[record.Fields.Count];
                for (var i = 0; i < fields.Length; i++)
                {
                    var field = record.Fields[i];
                    fields[i] = new(
                        field.Name,
                        field.Type is null ? null : SequenceTypeMatcher.Create(field.Type, context)
                    );
                }

                return new(ItemTypeKind.Record, default, default, fields);
            case TypedMapTest map:
                NamedItemTypes.CheckMapKey(map, context);

                // Before XPath 4.0 the key type is the name of an atomic type, which xs:numeric is not.
                var key =
                    context.Version >= XPathVersion.V40
                        ? Bind(map.KeyType, context)
                        : new(ItemTypeKind.Atomic, default, ResolveAtomic(((AtomicType)map.KeyType).Name, context));
                // The key of a map is an atomic value, so a labeled record type, which is a map, cannot be the key type (XPath 4.0, Map Types).
                if (key._kind == ItemTypeKind.LabeledRecord)
                {
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XPST0152,
                        map.KeyType.Location.Offset,
                        map.KeyType.Location.Length
                    );
                }

                var values = SequenceTypeMatcher.Create(map.ValueType, context);
                return key._kind == ItemTypeKind.Atomic
                    ? new(ItemTypeKind.Map, default, key._type, values)
                    : new(ItemTypeKind.Map, default, default, new MapItemKeys(key, values));
            default:
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPST0003,
                    itemType.Location.Offset,
                    itemType.Location.Length
                );
        }
    }

    /// <summary>Determines whether an item matches.</summary>
    /// <param name="item">The item.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="tree">The tree the cached matcher was bound for, updated when the item belongs to another tree.</param>
    /// <param name="bound">The name test bound for <paramref name="tree"/>.</param>
    /// <returns><see langword="true"/> when the item matches.</returns>
    public bool Matches(
        in XdmItem item,
        IXdmTypeAnnotationSource annotations,
        ref XmlTree? tree,
        ref XPathNodeMatcher bound
    )
    {
        ArgumentNullException.ThrowIfNull(annotations);

        switch (_kind)
        {
            case ItemTypeKind.AnyItem:
                return true;
            case ItemTypeKind.Never:
                return false;
            case ItemTypeKind.Atomic:
                return !item.IsGNode && item.Kind != XdmItemKind.Function && XdmTypes.IsDerivedFrom(item.TypeId, _type);
            case ItemTypeKind.AtomicSet:
                return !item.IsGNode && item.Kind != XdmItemKind.Function && IsDerivedFromAny(item.TypeId, _detail);
            case ItemTypeKind.Numeric:
                return !item.IsGNode
                    && item.Kind != XdmItemKind.Function
                    && (
                        XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsDecimal)
                        || XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsFloat)
                        || XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsDouble)
                    );
            case ItemTypeKind.AnyGNode:
                return item.IsGNode;
            case ItemTypeKind.JNode:
                return item.TryGetJNode(out var jnode) && ((JNodeTypeMatcher)_detail!).Matches(jnode, annotations);
            case ItemTypeKind.Array:
                return XdmArray.TryGet(item, out var array) && MembersMatch(array!, annotations);
            case ItemTypeKind.Function:
                return item.TryGetFunction(out var function)
                    && AnnotationsHold(function!)
                    && (FunctionSignature is not { } signature || FunctionMatches(function!, signature, annotations));
            case ItemTypeKind.Map:
                return item.TryGetFunction(out var candidate)
                    && candidate is XdmMap map
                    && (
                        _detail is MapItemKeys keys
                            ? map.AllMatch(keys.Key, keys.Value, annotations)
                            : _detail is not SequenceTypeMatcher value || map.AllMatch(_type, value, annotations)
                    );
            case ItemTypeKind.Record:
                return item.TryGetFunction(out var record)
                    && record is XdmMap recordMap
                    && recordMap.MatchesRecord((RecordFieldMatcher[])_detail!, annotations);
            case ItemTypeKind.LabeledRecord:
                // Nominal: only the label counts, a map with the same entries is no instance (XPath 4.0, Matching labeled record types).
                return item.TryGetFunction(out var labeledItem)
                    && labeledItem is XdmMap { Label: { } label }
                    && label.IsSubtypeOf((LabeledRecordType)_detail!);
            case ItemTypeKind.Choice:
                // Each alternative caches its own name test, so the cache of this matcher is not shared with them.
                foreach (var alternative in (ItemTypeMatcher[])_detail!)
                {
                    XmlTree? alternativeTree = null;
                    XPathNodeMatcher alternativeBound = default;
                    if (alternative.Matches(item, annotations, ref alternativeTree, ref alternativeBound))
                    {
                        return true;
                    }
                }

                return false;
            case ItemTypeKind.Enumeration:
                // An xs:string, or a type derived from it, whose characters are one of the listed ones in codepoint order; xs:untypedAtomic and xs:anyURI never match here (XPath 4.0, Enumeration Types).
                return item.TryGetString(out var text)
                    && XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsString)
                    && ((HashSet<string>)_detail!).Contains(text!);
            case ItemTypeKind.AnyRecord:
                // record(*) matches the records, the maps that carry the label of a labeled record type.
                return item.TryGetFunction(out var anyRecord) && anyRecord is XdmMap { Label: not null };
            default:
                break;
        }

        if (!item.TryGetNode(out var node))
        {
            return false;
        }

        if (_kind == ItemTypeKind.AnyNode)
        {
            return true;
        }

        if (_kind == ItemTypeKind.SchemaDeclaration)
        {
            return ((SchemaDeclarationMatcher)_detail!).Matches(node, annotations);
        }

        BindTo(node, ref tree, ref bound);
        if (_kind == ItemTypeKind.DocumentElement)
        {
            return node.Kind == XdmNodeKind.Document && MatchesDocumentElement(node, annotations, bound);
        }

        return bound.Matches(node) && MatchesType(node, annotations);
    }

    // A map is a function from its keys to its values, an array one from the positions to its members (XPath 3.1, 2.5.6.2): the declared result is item()*, so the values decide.
    private static bool FunctionMatches(
        XdmFunction function,
        FunctionSignature test,
        IXdmTypeAnnotationSource annotations
    )
    {
        if (function.Signature.IsSubtypeOf(test))
        {
            return true;
        }

        if (
            test.ResultMatcher is not { } result
            || function is not (XdmMap or XdmArray)
            || test.Arity != 1
            || !test.Parameter(0).IsSubtypeOf(function.Signature.Parameter(0))
        )
        {
            return false;
        }

        // Parameter types are invariant under XPath 4.0: a map is an instance of function(xs:anyAtomicType) as item()* and of no
        // function type with another parameter type (qt4cg/qtspecs pull request 3100).
        if (
            function is XdmMap
            && test.InvariantParameters
            && !function.Signature.Parameter(0).IsSubtypeOf(test.Parameter(0))
        )
        {
            return false;
        }

        if (function is XdmMap map)
        {
            // A key that is not in the map gives the empty sequence, so the result type of the test has to admit it.
            return result.Matches(default, annotations)
                && map.AllMatch(XdmTypes.Get("anyAtomicType"), result, annotations);
        }

        var array = (XdmArray)function;
        for (var i = 0; i < array.Size; i++)
        {
            if (!result.Matches(array[i], annotations))
            {
                return false;
            }
        }

        return true;
    }

    private bool MembersMatch(XdmArray array, IXdmTypeAnnotationSource annotations)
    {
        if (_detail is not SequenceTypeMatcher member)
        {
            return true;
        }

        for (var i = 0; i < array.Size; i++)
        {
            if (!member.Matches(array[i], annotations))
            {
                return false;
            }
        }

        return true;
    }

    // Under XQuery 4.0 the annotation assertions of a function test are part of the test; before, they are ignored.
    private static ItemTypeMatcher? AnnotatedFunction(
        IReadOnlyList<Annotation> assertions,
        FunctionSignature? signature,
        XPathStaticContext context
    )
    {
        var resolved = FunctionAnnotationResolver.Resolve(assertions, context);
        return resolved.Count == 0
            ? null
            : new(ItemTypeKind.Function, default, default, new AnnotatedFunctionTest(signature, resolved));
    }

    private static FunctionSignature BindSignature(TypedFunctionTest test, XPathStaticContext context)
    {
        var parameters = new SequenceTypeInfo[test.ParameterTypes.Count];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = SequenceTypeInfo.Bind(test.ParameterTypes[i], context);
        }

        var result = SequenceTypeInfo.Bind(test.ReturnType, context);
        var matcher = SequenceTypeMatcher.Create(test.ReturnType, context);
        return context.Version >= XPathVersion.V40
            ? new QualifiedFunctionSignature(parameters, result, matcher, invariantParameters: true)
            : new FunctionSignature(parameters, result, matcher);
    }

    private static ItemTypeMatcher BindKindTest(KindTest test, XPathStaticContext context)
    {
        switch (test)
        {
            case SchemaElementTest or SchemaAttributeTest:
                return BindSchemaDeclaration(test, context);
            case DocumentTest { Element: ElementTest { NameUnion: { } documentNames } unionElement }:
                var (_, unionType, unionNilled, unionLeaves) = BindNamedTest(
                    new ElementTest(unionElement.Location, null, unionElement.TypeName, unionElement.IsNillable),
                    context
                );
                var documentAlternatives = new ItemTypeMatcher[documentNames.Count];
                for (var i = 0; i < documentAlternatives.Length; i++)
                {
                    documentAlternatives[i] = new(
                        ItemTypeKind.DocumentElement,
                        XPathNodeTest.FromUnionName(documentNames[i], isAttribute: false, context),
                        unionType,
                        unionLeaves,
                        unionNilled
                    );
                }

                return new(ItemTypeKind.Choice, default, default, documentAlternatives);
            case ElementTest { NameUnion: { } elementNames } unionTest:
                var (_, elementAnnotation, elementNilled, elementLeaves) = BindNamedTest(
                    new ElementTest(unionTest.Location, null, unionTest.TypeName, unionTest.IsNillable),
                    context
                );
                return BindNameUnion(elementNames, false, elementAnnotation, elementLeaves, elementNilled, context);
            case AttributeTest { NameUnion: { } attributeNames } unionAttribute:
                var (_, attributeAnnotation, _, attributeLeaves) = BindNamedTest(
                    new AttributeTest(unionAttribute.Location, null, unionAttribute.TypeName),
                    context
                );
                return BindNameUnion(attributeNames, true, attributeAnnotation, attributeLeaves, false, context);
            case DocumentTest { Element: { } element }:
                var (documentElement, type, documentNilled, documentLeaves) = BindNamedTest(element, context);
                return new(ItemTypeKind.DocumentElement, documentElement, type, documentLeaves, documentNilled);
            case ElementTest or AttributeTest:
                var (named, annotation, rejectNilled, leaves) = BindNamedTest(test, context);
                return new(ItemTypeKind.Node, named, annotation, leaves, rejectNilled);
            case AnyKindTest:
                // node() is the generic node: an XNode or a JNode (XPath 4.0, JNode Types).
                return new(ItemTypeKind.AnyGNode, default, default);
            case AnyXNodeTest:
                return new(ItemTypeKind.AnyNode, default, default);
            case JNodeKindTest jnodeTest:
                return Bind(jnodeTest.Type, context);
            default:
                // text(), comment(), processing-instruction(), and document-node() carry no name or type.
                return new(ItemTypeKind.Node, ToNodeTest(test, context), default);
        }
    }

    // XPath 4.0 name test union: a node matches when any member name matches and the type part holds, so one matcher per member.
    private static ItemTypeMatcher BindNameUnion(
        IReadOnlyList<NameTest> names,
        bool isAttribute,
        XdmTypeId annotation,
        object? leaves,
        bool rejectNilled,
        XPathStaticContext context
    )
    {
        var alternatives = new ItemTypeMatcher[names.Count];
        for (var i = 0; i < alternatives.Length; i++)
        {
            alternatives[i] = new(
                ItemTypeKind.Node,
                XPathNodeTest.FromUnionName(names[i], isAttribute, context),
                annotation,
                leaves,
                rejectNilled
            );
        }

        return new(ItemTypeKind.Choice, default, default, alternatives);
    }

    // An element or attribute test: the name part is the existing node test, the type name is bound here.
    private static (XPathNodeTest Test, XdmTypeId Type, bool RejectNilled, object? Leaves) BindNamedTest(
        KindTest test,
        XPathStaticContext context
    )
    {
        switch (test)
        {
            case SchemaElementTest or SchemaAttributeTest:
                throw UndeclaredSchemaTest(test, context);
            case ElementTest element:
                var numeric = element.TypeName is not null && IsNumericName(element.TypeName, context);
                ComplexElementType? complex = null;
                if (element.TypeName is not null && !numeric)
                {
                    complex = ComplexElementType.TryBind(element.TypeName, context);
                }

                var elementType =
                    element.TypeName is null || numeric || complex is not null
                        ? default
                        : ResolveNodeType(element.TypeName, context);
                var withoutType = new ElementTest(element.Location, element.Name, null, false);
                return (
                    ToNodeTest(withoutType, context),
                    elementType,
                    element.TypeName is not null && !element.IsNillable,
                    numeric ? NumericLeaves : complex
                );
            case AttributeTest attribute:
                var numericAttribute = attribute.TypeName is not null && IsNumericName(attribute.TypeName, context);
                var attributeType =
                    attribute.TypeName is null || numericAttribute
                        ? default
                        : ResolveNodeType(attribute.TypeName, context);
                var plain = new AttributeTest(attribute.Location, attribute.Name, null);
                return (ToNodeTest(plain, context), attributeType, false, numericAttribute ? NumericLeaves : null);
            default:
                return (ToNodeTest(test, context), default, false, null);
        }
    }

    // schema-element(N) and schema-attribute(N): the declaration comes from the provider of the static context.
    private static ItemTypeMatcher BindSchemaDeclaration(KindTest test, XPathStaticContext context)
    {
        var isElement = test is SchemaElementTest;
        var name = isElement ? ((SchemaElementTest)test).Name : ((SchemaAttributeTest)test).Name;
        if (name.Prefix is not null && !context.TryResolveNamespace(name.Prefix, out _))
        {
            throw UndeclaredSchemaTest(test, context);
        }

        // An unprefixed element name takes the default element namespace, an unprefixed attribute name has no namespace.
        var namespaceUri =
            name.NamespaceUri is { } uri ? uri
            : name.Prefix is null ? (isElement ? context.DefaultElementNamespace ?? string.Empty : string.Empty)
            : context.TryResolveNamespace(name.Prefix, out var resolved) ? resolved!
            : string.Empty;
        var expanded = new XPathQName(namespaceUri, name.LocalName);
        SchemaDeclarationMatcher? matcher = null;
        var found =
            context.SchemaProvider is { } provider
            // The declarations of a compiled schema are matched from XPath 4.0 on; lower versions keep XPST0008.
            && !(
                isElement
                && context.Version < XPathVersion.V40
                && provider.TryGetElementDeclaration(expanded, out var typed)
                && typed is IXdmElementDeclaration
            )
            && (
                isElement
                    ? SchemaDeclarationMatcher.TryBindElement(provider, expanded, out matcher)
                    : SchemaDeclarationMatcher.TryBindAttribute(provider, expanded, out matcher)
            );
        return found
            ? new(ItemTypeKind.SchemaDeclaration, default, default, matcher)
            : throw UndeclaredSchemaTest(test, context);
    }

    // The name is expanded before the declaration lookup, so an unbound prefix (XPST0081) wins over XPST0008.
    private static XPathException UndeclaredSchemaTest(KindTest test, XPathStaticContext context)
    {
        var name = test is SchemaElementTest element ? element.Name : ((SchemaAttributeTest)test).Name;
        if (name.Prefix is not null && !context.TryResolveNamespace(name.Prefix, out _))
        {
            return XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        return XPathErrors.Exception(XPathErrorCodes.XPST0008, test.Location.Offset, test.Location.Length);
    }

    private static XPathNodeTest ToNodeTest(NodeTest test, XPathStaticContext context) =>
        XPathNodeTest.TryFromSyntax(test, Axis.Child, context, out var result)
            ? result
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0003, test.Location.Offset, test.Location.Length);

    // The name of an atomic type must be an atomic built-in type.
    /// <summary>The matchers of a map test whose key type is not a single atomic type.</summary>
    private sealed class MapItemKeys
    {
        public MapItemKeys(ItemTypeMatcher key, SequenceTypeMatcher value)
        {
            Key = key;
            Value = value;
        }

        /// <summary>Gets the matcher of the keys.</summary>
        public ItemTypeMatcher Key { get; }

        /// <summary>Gets the matcher of the values.</summary>
        public SequenceTypeMatcher Value { get; }
    }

    private static XdmTypeId ResolveAtomic(QualifiedName name, XPathStaticContext context)
    {
        var id = ResolveAny(name, context);
        return XdmTypes.IsAtomic(id) ? id : throw UnknownType(name);
    }

    // XQuery 1.0, 2.5.4.3 and 2.5.4.5: the type name of an element or attribute test is in the in-scope schema types, otherwise XPST0008.
    private static XdmTypeId ResolveNodeType(QualifiedName name, XPathStaticContext context)
    {
        try
        {
            return ResolveAny(name, context);
        }
        catch (XPathException exception)
            when (context.UndeclaredNodeTypeNames && exception.Diagnostic.QName == XPathErrorCodes.XPST0051)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0008, name.Location.Offset, name.Location.Length);
        }
    }

    /// <summary>Determines whether a type name is a built-in type of the XML Schema namespace.</summary>
    /// <param name="name">The type name as written.</param>
    /// <param name="context">The static context.</param>
    /// <param name="localName">The local name of the built-in type.</param>
    /// <returns><see langword="true"/> when the name expands to the built-in type.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    internal static bool IsBuiltInType(QualifiedName name, XPathStaticContext context, string localName) =>
        string.Equals(name.LocalName, localName, StringComparison.Ordinal)
        && string.Equals(ExpandTypeNamespace(name, context), XdmTypes.SchemaNamespace, StringComparison.Ordinal);

    // Any built-in type: the type name of an element or attribute test may also be xs:anyType, xs:anySimpleType, or xs:untyped.
    private static XdmTypeId ResolveAny(QualifiedName name, XPathStaticContext context)
    {
        var namespaceUri = ExpandTypeNamespace(name, context);

        // xs:dateTimeStamp belongs to XSD 1.1, which XPath 3.1 adds; before that it is not an in-scope type.
        if (
            XdmTypes.TryGet(namespaceUri, name.LocalName, out var id)
            && (context.Version >= XPathVersion.V31 || !IsDateTimeStamp(name.LocalName))
        )
        {
            return id;
        }

        // A type of the schema provider: an atomic one is in scope, everything else is not (yet).
        return TryResolveUser(name, context, out var user, out _) ? user : throw UnknownType(name);
    }

    /// <summary>Resolves the name of a list or union type against the schema provider of the static context.</summary>
    /// <param name="name">The type name as written.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="cast">The cast of the type.</param>
    /// <returns><see langword="true"/> when the provider defines a list or union type of the expanded name and every type it names is in scope.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    internal static bool TryResolveStructured(
        QualifiedName name,
        XPathStaticContext context,
        CastingTable table,
        out SchemaTypeCast? cast
    )
    {
        cast = null;
        if (context.SchemaProvider is not { } provider)
        {
            return false;
        }

        var namespaceUri = ExpandTypeNamespace(name, context);
        var expanded = new XPathQName(namespaceUri, name.LocalName);
        return !XdmTypes.TryGet(namespaceUri, name.LocalName, out _)
            && provider.TryGetSimpleType(expanded, out var view)
            && view is { Variety: not XPathSchemaTypeVariety.Atomic }
            && SchemaTypeCast.TryBind(provider, expanded, table, out cast);
    }

    /// <summary>Resolves the name of a built-in list type, <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, or <c>xs:ENTITIES</c>, which XPath 3.0 and 3.1 allow as the target of a cast.</summary>
    /// <param name="name">The type name as written.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="cast">The cast of the type.</param>
    /// <returns><see langword="true"/> for one of the three list types in XPath 3.0 and later.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    internal static bool TryResolveBuiltInList(
        QualifiedName name,
        XPathStaticContext context,
        CastingTable table,
        out SchemaTypeCast? cast
    )
    {
        cast = null;
        var item = name.LocalName switch
        {
            "NMTOKENS" => "NMTOKEN",
            "IDREFS" => "IDREF",
            "ENTITIES" => "ENTITY",
            _ => null,
        };
        if (
            item is null
            || context.Version == XPathVersion.V20
            || !string.Equals(ExpandTypeNamespace(name, context), XdmTypes.SchemaNamespace, StringComparison.Ordinal)
        )
        {
            return false;
        }

        cast = SchemaTypeCast.FromBuiltInList(XdmTypes.Get(item), table);
        return true;
    }

    private static readonly XdmTypeId[] NumericLeaves = [XdmTypeId.XsDecimal, XdmTypeId.XsFloat, XdmTypeId.XsDouble];

    // The leaf types of a list or union type; the item matches when it derives from one of them.
    private static bool IsDerivedFromAny(XdmTypeId type, object? leaves)
    {
        foreach (var leaf in (IReadOnlyList<XdmTypeId>)leaves!)
        {
            if (XdmTypes.IsDerivedFrom(type, leaf))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves a type name against the schema provider of the static context.</summary>
    /// <param name="name">The type name as written.</param>
    /// <param name="context">The static context.</param>
    /// <param name="id">The handle of the user-defined type.</param>
    /// <param name="type">The view of the type that the provider gave.</param>
    /// <returns><see langword="true"/> when the provider defines an atomic type of the expanded name.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    internal static bool TryResolveUser(
        QualifiedName name,
        XPathStaticContext context,
        out XdmTypeId id,
        out IXPathSchemaType? type
    )
    {
        var namespaceUri = ExpandTypeNamespace(name, context);
        if (context.SchemaProvider is { } provider)
        {
            return XdmUserTypes.TryResolve(provider, new XPathQName(namespaceUri, name.LocalName), out id, out type);
        }

        id = default;
        type = null;
        return false;
    }

    internal static string ExpandNamespace(QualifiedName name, XPathStaticContext context) =>
        ExpandTypeNamespace(name, context);

    private static string ExpandTypeNamespace(QualifiedName name, XPathStaticContext context)
    {
        if (name.NamespaceUri is { } uri)
        {
            return uri;
        }

        if (name.Prefix is null)
        {
            return context.AnyElementNamespace
                ? "http://www.w3.org/2001/XMLSchema"
                : context.DefaultElementNamespace ?? string.Empty;
        }

        // The builder stores no null namespace name for a prefix.
        return context.TryResolveNamespace(name.Prefix, out var resolved)
            ? resolved!
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    /// <summary>Tells whether an item type is <c>xs:error</c> (XPath 4.0), which has no value: no item matches it.</summary>
    /// <param name="itemType">The syntax of the item type; parentheses around it are looked through.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns><see langword="true"/> for the name <c>xs:error</c> under XPath 4.0; before it the name is not a type.</returns>
    /// <exception cref="XPathException">The prefix of the name is not bound (XPST0081).</exception>
    internal static bool IsErrorType(ItemType? itemType, XPathStaticContext context)
    {
        while (itemType is ParenthesizedItemType parenthesized)
        {
            itemType = parenthesized.Inner;
        }

        return itemType is AtomicType atomic && IsErrorName(atomic.Name, context);
    }

    /// <summary>Tells whether a name is <c>xs:error</c> under XPath 4.0.</summary>
    /// <param name="name">The name.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns><see langword="true"/> when the version is XPath 4.0 and the name expands to <c>xs:error</c>.</returns>
    /// <exception cref="XPathException">The prefix of the name is not bound (XPST0081).</exception>
    internal static bool IsErrorName(QualifiedName name, XPathStaticContext context) =>
        context.Version >= XPathVersion.V40
        && string.Equals(name.LocalName, "error", StringComparison.Ordinal)
        && string.Equals(ExpandTypeNamespace(name, context), XdmTypes.SchemaNamespace, StringComparison.Ordinal);

    // xs:numeric is a predefined union type of XPath 3.1 (2.5.1); before that it is not an in-scope type.
    private static bool IsNumericName(QualifiedName name, XPathStaticContext context) =>
        context.Version >= XPathVersion.V31
        && string.Equals(name.LocalName, "numeric", StringComparison.Ordinal)
        && string.Equals(ExpandTypeNamespace(name, context), XdmTypes.SchemaNamespace, StringComparison.Ordinal);

    private static bool IsDateTimeStamp(string localName) =>
        string.Equals(localName, "dateTimeStamp", StringComparison.Ordinal);

    private static XPathException UnknownType(QualifiedName name) =>
        XPathErrors.Exception(XPathErrorCodes.XPST0051, name.Location.Offset, name.Location.Length);

    private void BindTo(in XPathNode node, ref XmlTree? tree, ref XPathNodeMatcher bound)
    {
        var current = node.Tree;
        if (!ReferenceEquals(current, tree))
        {
            tree = current;
            bound = _test.Bind(current!.Names);
        }
    }

    // The type check reads the annotation slot of the node: an untyped node carries xs:untyped (elements, documents) or xs:untypedAtomic.
    // For xs:numeric the leaves of the union stand in for the single type.
    private bool MatchesType(in XPathNode node, IXdmTypeAnnotationSource annotations)
    {
        if (_type.Value == 0 && _detail is null)
        {
            return true;
        }

        var typeMatches = _detail switch
        {
            ComplexElementType complex => complex.Matches(in node, annotations),
            IReadOnlyList<XdmTypeId> leaves => IsDerivedFromAny(annotations.GetTypeAnnotation(node), leaves),
            _ => XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(node), _type),
        };
        return typeMatches && !(_rejectNilled && annotations.IsNilled(node));
    }

    // document-node(element(N, T)): exactly one element child that matches, comments and processing instructions may accompany it.
    private bool MatchesDocumentElement(
        in XPathNode document,
        IXdmTypeAnnotationSource annotations,
        XPathNodeMatcher bound
    )
    {
        var elements = 0;
        var matches = false;
        for (var child = document.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            switch (child.Kind)
            {
                case XdmNodeKind.Element:
                    elements++;
                    matches = bound.Matches(child) && MatchesType(child, annotations);
                    break;
                case XdmNodeKind.Text:
                    return false;
                default:
                    break;
            }
        }

        return elements == 1 && matches;
    }

    private enum ItemTypeKind
    {
        AnyItem = 0,
        Atomic = 1,
        AnyNode = 2,
        Node = 3,
        DocumentElement = 4,
        Function = 5,
        Array = 6,
        Map = 7,
        Numeric = 8,
        SchemaDeclaration = 9,
        AtomicSet = 10,
        Record = 11,
        AnyRecord = 12,
        LabeledRecord = 15,
        Choice = 13,
        Enumeration = 14,
        AnyGNode = 16,
        JNode = 17,
        Never = 18,
    }

    /// <summary>The detail of a function test with annotation assertions: the signature of a typed test, <see langword="null"/> for <c>function(*)</c>, and the assertions.</summary>
    private sealed class AnnotatedFunctionTest
    {
        private readonly IReadOnlyList<FunctionAnnotation> _assertions;

        public AnnotatedFunctionTest(FunctionSignature? signature, IReadOnlyList<FunctionAnnotation> assertions)
        {
            Signature = signature;
            _assertions = assertions;
        }

        public FunctionSignature? Signature { get; }

        public bool Holds(XdmFunction function)
        {
            foreach (var assertion in _assertions)
            {
                if (!Holds(function, assertion))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Holds(XdmFunction function, FunctionAnnotation assertion)
        {
            // Visibility: a function that is not %private is %public, which includes the built-in functions, the inline functions, maps, and arrays.
            if (
                assertion.Values.Length == 0
                && string.Equals(
                    assertion.Name.NamespaceName,
                    FunctionAnnotation.LanguageNamespace,
                    StringComparison.Ordinal
                )
                && assertion.Name.LocalName is "public" or "private"
            )
            {
                var isPrivate = false;
                foreach (var annotation in function.Annotations)
                {
                    isPrivate |= annotation.IsPrivate;
                }

                return (assertion.Name.LocalName == "private") == isPrivate;
            }

            foreach (var annotation in function.Annotations)
            {
                if (annotation.Name == assertion.Name && SameValues(annotation.Values, assertion.Values))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameValues(XdmItem[] actual, XdmItem[] expected)
        {
            if (actual.Length != expected.Length)
            {
                return false;
            }

            for (var i = 0; i < actual.Length; i++)
            {
                if (!SameValue(actual[i], expected[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // The same type and the same value: an integer 1 is not a double 1.
        private static bool SameValue(XdmItem actual, XdmItem expected) => actual.Equals(expected);
    }
}
