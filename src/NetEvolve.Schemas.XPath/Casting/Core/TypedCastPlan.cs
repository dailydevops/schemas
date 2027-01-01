namespace NetEvolve.Schemas.XPath.Casting.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The target of <c>cast as</c> and <c>castable as</c> when it is a choice, enumeration, record, map, or array type (XPath 4.0), bound against a static context.
/// </summary>
/// <remarks>
/// A value that is already an instance of the target is returned unchanged. Otherwise the alternatives of a choice are tried in the order written and the first
/// that succeeds wins. An atomic alternative casts the atomized value through the casting table; an enumeration alternative casts it to <c>xs:string</c> and
/// accepts a listed string. A record, map, or array target (not allowed in a choice, XPST0080) converts the item without atomization and casts its members.
/// The remaining item types (kind tests, function tests, <c>item()</c>) are not cast targets and are rejected with XPST0051, inside a choice with XPST0080.
/// </remarks>
internal sealed class TypedCastPlan
{
    private readonly SequenceTypeMatcher _self;
    private readonly Arm[] _arms;
    private readonly bool _rebuilds;

    private TypedCastPlan(SequenceTypeMatcher self, Arm[] arms)
    {
        _self = self;
        _arms = arms;
        _rebuilds = arms.Length == 1 && arms[0] is StructuredArm { RebuildsRecord: true };
    }

    /// <summary>Binds a target type.</summary>
    /// <param name="target">The target type.</param>
    /// <param name="operand">The operand expression, which decides whether a lexical <c>xs:QName</c> may be resolved.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <param name="useSite">
    /// The static context of the use when <paramref name="context"/> is the one of a declaration: a lexical <c>xs:QName</c> resolves its prefix against the namespaces of
    /// the place that casts, not of the declaration. <see langword="null"/> when they are the same.
    /// </param>
    /// <returns>The plan.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a name is not an atomic type or is not castable to (XPST0051, XPST0080), or an item type is no cast target (XPST0051).</exception>
    public static TypedCastPlan Create(
        ItemType target,
        Expression operand,
        XPathStaticContext context,
        CastingTable table,
        XPathStaticContext? useSite = null
    )
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(operand);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(table);

        var self = SequenceTypeMatcher.Create(
            new SequenceType(target.Location, target, Occurrence.ExactlyOne),
            context
        );
        List<Arm> arms = [];
        Collect(target, operand, context, table, arms, useSite: useSite);
        return new(self, [.. arms]);
    }

    /// <summary>Casts an operand.</summary>
    /// <param name="operand">The value of the operand; one item.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="result">The converted value.</param>
    /// <returns>The status of the cast; XPTY0004 when no alternative takes the value, FORG0001 and the other casting errors for an atomic or enumeration alternative.</returns>
    public CastStatus TryCast(in XdmSequence operand, XPathEvaluationContext context, out XdmSequence result)
    {
        // A cast to a record type builds a new map, so a labeled record loses its label. A value that is an instance of the target stays as it is, except a string or an untyped value: its lexical form is cast by the alternatives in the order
        // written, so "30" cast as (xs:integer | xs:string) is the integer, and "fred" the string.
        if (!_rebuilds && !IsLexical(operand) && _self.Matches(operand, context.Annotations))
        {
            result = operand;
            return CastStatus.Ok;
        }

        var status = CastStatus.NotAllowed;
        foreach (var arm in _arms)
        {
            var armStatus = arm.TryCast(operand, context, out result);
            if (armStatus == CastStatus.Ok)
            {
                return armStatus;
            }

            // The first failure that is a casting error (not "not allowed") is the one reported.
            if (status == CastStatus.NotAllowed)
            {
                status = armStatus;
            }
        }

        result = default;
        return status;
    }

    /// <summary>Determines whether an item type is a cast target: a generalized atomic type, or an array, map, or simple record type.</summary>
    /// <param name="item">The item type, with named item types expanded.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <returns><see langword="true"/> when a value can be cast to the type.</returns>
    internal static bool IsCastTarget(ItemType item, XPathStaticContext context, CastingTable table) =>
        item switch
        {
            ParenthesizedItemType parenthesized => IsCastTarget(parenthesized.Inner, context, table),
            AnyMapTest or TypedMapTest or AnyArrayTest or TypedArrayTest or TypedRecordTest => true,
            _ => IsGeneralizedAtomic(item, context, table),
        };

    private static bool IsGeneralizedAtomic(ItemType item, XPathStaticContext context, CastingTable table)
    {
        switch (NamedItemTypes.Expand(item, context, out var declared))
        {
            case EnumerationType:
                return true;
            case ChoiceItemType choice:
                foreach (var alternative in choice.Alternatives)
                {
                    if (!IsGeneralizedAtomic(alternative, declared, table))
                    {
                        return false;
                    }
                }

                return true;
            case AtomicType atomic when !LabeledRecordTypes.TryResolve(atomic, declared, out _):
                var single = new SingleType(atomic.Location, atomic.Name, false);
                if (CastTargetResolver.IsNumeric(single, declared))
                {
                    return true;
                }

                // xs:anyAtomicType and the like name a type that no value can be cast to; a value then has to match it.
                try
                {
                    _ = CastTargetResolver.Resolve(single, declared, table, out _);
                    return true;
                }
                catch (XPathException)
                {
                    return false;
                }
            default:
                return false;
        }
    }

    private static bool IsLexical(in XdmSequence operand) =>
        operand.Count == 1 && (operand[0].TryGetString(out _) || operand[0].TryGetUntypedAtomic(out _));

    // The alternatives of a choice, which is a generalized atomic type: anything else is XPST0080.
    private static void Collect(
        ItemType type,
        Expression operand,
        XPathStaticContext context,
        CastingTable table,
        List<Arm> arms,
        bool inChoice = false,
        XPathStaticContext? useSite = null
    )
    {
        var item = NamedItemTypes.Expand(type, context, out var declared);
        switch (item)
        {
            case ChoiceItemType choice:
                foreach (var alternative in choice.Alternatives)
                {
                    Collect(alternative, operand, declared, table, arms, inChoice: true, useSite);
                }

                break;
            case EnumerationType enumeration:
                arms.Add(new EnumerationArm([.. enumeration.Values], table));
                break;
            case AtomicType atomic when !LabeledRecordTypes.TryResolve(atomic, declared, out _):
                var single = new SingleType(atomic.Location, atomic.Name, false);
                if (CastTargetResolver.IsNumeric(single, declared))
                {
                    arms.Add(new NumericArm(table));
                    break;
                }

                var id = CastTargetResolver.Resolve(single, declared, table, out var user);
                arms.Add(
                    new AtomicArm(
                        id,
                        user,
                        table,
                        CastingLowerings.NamespacesFor(operand, useSite ?? declared, table, id, user)
                    )
                );
                break;
            case AnyMapTest
            or TypedMapTest
            or AnyArrayTest
            or TypedArrayTest
            or AnyRecordTest
            or TypedRecordTest when !inChoice:
                arms.Add(StructuredArm.Create(item, declared, table));
                break;
            case AtomicType when !inChoice:
                arms.Add(
                    new CoercionArm(
                        CoercionPlan.Create(new SequenceType(type.Location, type, Occurrence.ExactlyOne), context)
                    )
                );
                break;
            default:
                throw XPathErrors.Exception(
                    inChoice ? XPathErrorCodes.XPST0080 : XPathErrorCodes.XPST0051,
                    type.Location.Offset,
                    type.Location.Length
                );
        }
    }

    private abstract class Arm
    {
        public abstract CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        );

        // The atomized operand when it is a single value; a casting arm takes nothing else.
        protected static bool TryAtomize(in XdmSequence operand, XPathEvaluationContext context, out XdmItem value)
        {
            // An item without a typed value (a map, a function) leaves this alternative; another one may take the item.
            try
            {
                var atomized = XPathAtomization.Atomize(operand, context.Annotations);
                if (atomized.Count == 1)
                {
                    value = atomized[0];
                    return true;
                }
            }
            catch (XPathException exception) when (exception.Diagnostic.QName.LocalName == "FOTY0013")
            {
                // Falls through to the failure below.
            }

            value = default;
            return false;
        }
    }

    private sealed class AtomicArm(
        XdmTypeId target,
        SchemaTypeCast? user,
        CastingTable table,
        INamespaceContext? namespaces
    ) : Arm
    {
        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            result = default;
            if (!TryAtomize(operand, context, out var value))
            {
                return CastStatus.NotAllowed;
            }

            if (user is not null)
            {
                var userStatus = user.TryCast(value, namespaces, out result);
                return userStatus;
            }

            var status = table.TryCast(in value, target, namespaces, out var item);
            if (status == CastStatus.Ok)
            {
                result = XdmSequence.Create(item);
            }

            return status;
        }
    }

    private sealed class EnumerationArm(string[] values, CastingTable table) : Arm
    {
        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            result = default;
            if (!TryAtomize(operand, context, out var value))
            {
                return CastStatus.NotAllowed;
            }

            var status = table.TryCast(in value, XdmTypeId.XsString, null, out var text);
            if (status != CastStatus.Ok)
            {
                return status;
            }

            if (!text.TryGetString(out var lexical) || Array.IndexOf(values, lexical) < 0)
            {
                return CastStatus.InvalidLexical;
            }

            result = XdmSequence.Create(text);
            return CastStatus.Ok;
        }
    }

    private sealed class NumericArm(CastingTable table) : Arm
    {
        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            result = default;
            if (!TryAtomize(operand, context, out var value))
            {
                return CastStatus.NotAllowed;
            }

            var status = NumericCast.TryCast(table, in value, out var item);
            if (status == CastStatus.Ok)
            {
                result = XdmSequence.Create(item);
            }

            return status;
        }
    }

    // A labeled record type as the target converts the item by the coercion rules, as a record type written in full does.
    private sealed class CoercionArm(CoercionPlan plan) : Arm
    {
        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            result = plan.Coerce(operand, context.Annotations, context.Limits, context);
            return CastStatus.Ok;
        }
    }

    /// <summary>An array, map, or record target: the item is coerced to <c>array(*)</c> or <c>map(*)</c>, and its members are cast.</summary>
    private sealed class StructuredArm : Arm
    {
        private readonly CoercionPlan _shape;
        private readonly SequenceCast? _member;
        private readonly SequenceCast? _key;
        private readonly (XdmItem Key, SequenceCast Value)[]? _fields;

        private StructuredArm(
            CoercionPlan shape,
            SequenceCast? member = null,
            SequenceCast? key = null,
            (XdmItem Key, SequenceCast Value)[]? fields = null
        )
        {
            _shape = shape;
            _member = member;
            _key = key;
            _fields = fields;
        }

        public bool RebuildsRecord => _fields is not null;

        public static StructuredArm Create(ItemType target, XPathStaticContext context, CastingTable table)
        {
            var location = target.Location;
            CoercionPlan Shape(ItemType item) =>
                CoercionPlan.Create(
                    new SequenceType(location, item, Occurrence.ExactlyOne),
                    context,
                    coerceChoices: false
                );

            switch (target)
            {
                case TypedArrayTest array:
                    return new(
                        Shape(new AnyArrayTest(location)),
                        member: SequenceCast.Create(array.MemberType, context, table)
                    );
                case TypedMapTest map:
                    return new(
                        Shape(new AnyMapTest(location)),
                        member: SequenceCast.Create(map.ValueType, context, table),
                        key: SequenceCast.Create(
                            new SequenceType(location, map.KeyType, Occurrence.ExactlyOne),
                            context,
                            table
                        )
                    );
                case TypedRecordTest record:
                    var fields = new (XdmItem, SequenceCast)[record.Fields.Count];
                    for (var i = 0; i < fields.Length; i++)
                    {
                        var field = record.Fields[i];
                        var type = field.Type
                            ?? new SequenceType(location, new AnyItemType(location), Occurrence.ZeroOrMore);
                        fields[i] = (XdmItem.FromString(field.Name), SequenceCast.Create(type, context, table));
                    }

                    return new(Shape(new AnyMapTest(location)), fields: fields);
                default:
                    // map(*), array(*), and record(*): nothing is cast.
                    return new(Shape(target));
            }
        }

        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            XdmSequence shaped;
            try
            {
                shaped = _shape.Coerce(operand, context.Annotations, context.Limits, context);
            }
            catch (XPathException exception) when (exception.Diagnostic.QName.LocalName == "XPTY0004")
            {
                // The node reports it with the location of the cast.
                result = default;
                return CastStatus.NotAllowed;
            }

            if (_fields is not null)
            {
                result = CastRecord((XdmMap)Function(shaped), context).ToSequence();
            }
            else if (_key is not null)
            {
                result = CastMap((XdmMap)Function(shaped), context).ToSequence();
            }
            else if (_member is not null)
            {
                result = XdmSequence.Create(CastArray((XdmArray)Function(shaped), context).ToItem());
            }
            else
            {
                result = shaped;
            }

            return CastStatus.Ok;
        }

        private static XdmFunction Function(in XdmSequence value) =>
            value[0].TryGetFunction(out var function)
                ? function!
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);

        private XdmArray CastArray(XdmArray source, XPathEvaluationContext context)
        {
            var members = new XdmSequence[source.Size];
            for (var i = 0; i < members.Length; i++)
            {
                members[i] = _member!.Cast(source[i], context);
            }

            return XdmArray.Create(members);
        }

        private XdmMap CastMap(XdmMap source, XPathEvaluationContext context)
        {
            var result = XdmMap.Empty;
            foreach (var entry in source.Entries())
            {
                var key = _key!.Cast(XdmSequence.Create(entry.Key), context)[0];
                if (result.TryGet(in key, out _))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XQDY0137);
                }

                result = result.Put(in key, _member!.Cast(entry.Value, context));
            }

            return result;
        }

        // The entries of the fields that the source has keep their order; the other fields follow in the order of their declarations.
        private XdmMap CastRecord(XdmMap source, XPathEvaluationContext context)
        {
            var names = XdmMap.Empty;
            for (var i = 0; i < _fields!.Length; i++)
            {
                var name = _fields[i].Key;
                names = names.Put(in name, XdmSequence.Create(XdmItem.FromInteger(i)));
            }

            var result = XdmMap.Empty;
            foreach (var entry in source.Entries())
            {
                var key = entry.Key;
                if (names.TryGet(in key, out var index))
                {
                    _ = index[0].TryGetInteger(out var position);
                    var (name, cast) = _fields[(int)position];
                    result = result.Put(in name, cast.Cast(entry.Value, context));
                }
            }

            foreach (var (name, cast) in _fields)
            {
                var key = name;
                if (!result.TryGet(in key, out _))
                {
                    result = result.Put(in key, cast.Cast(XdmSequence.Empty, context));
                }
            }

            return result;
        }
    }
}
