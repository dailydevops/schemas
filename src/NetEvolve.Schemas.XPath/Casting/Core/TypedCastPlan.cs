namespace NetEvolve.Schemas.XPath.Casting.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The target of <c>cast as</c> and <c>castable as</c> when it is a choice, enumeration, record, map, or array type (XPath 4.0), bound against a static context.
/// </summary>
/// <remarks>
/// A value that is already an instance of the target is returned unchanged. Otherwise the alternatives of a choice are tried in the order written and the first
/// that succeeds wins. An atomic alternative casts the atomized value through the casting table; an enumeration alternative casts it to <c>xs:string</c> and
/// accepts a listed string; a record, map, or array alternative converts the item itself by the coercion rules, without atomization. The remaining item
/// types (kind tests, function tests, <c>item()</c>) are not cast targets and are rejected with XPST0051.
/// </remarks>
internal sealed class TypedCastPlan
{
    private readonly SequenceTypeMatcher _self;
    private readonly Arm[] _arms;

    private TypedCastPlan(SequenceTypeMatcher self, Arm[] arms)
    {
        _self = self;
        _arms = arms;
    }

    /// <summary>Binds a target type.</summary>
    /// <param name="target">The target type.</param>
    /// <param name="operand">The operand expression, which decides whether a lexical <c>xs:QName</c> may be resolved.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a name is not an atomic type or is not castable to (XPST0051, XPST0080), or an item type is no cast target (XPST0051).</exception>
    public static TypedCastPlan Create(
        ItemType target,
        Expression operand,
        XPathStaticContext context,
        CastingTable table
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
        Collect(target, operand, context, table, arms);
        return new(self, [.. arms]);
    }

    /// <summary>Casts an operand.</summary>
    /// <param name="operand">The value of the operand; one item.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="result">The converted value.</param>
    /// <returns>The status of the cast; XPTY0004 when no alternative takes the value, FORG0001 and the other casting errors for an atomic or enumeration alternative.</returns>
    public CastStatus TryCast(in XdmSequence operand, XPathEvaluationContext context, out XdmSequence result)
    {
        if (_self.Matches(operand, context.Annotations))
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

    private static void Collect(
        ItemType type,
        Expression operand,
        XPathStaticContext context,
        CastingTable table,
        List<Arm> arms
    )
    {
        switch (type)
        {
            case ParenthesizedItemType parenthesized:
                Collect(parenthesized.Inner, operand, context, table, arms);
                break;
            case ChoiceItemType choice:
                foreach (var alternative in choice.Alternatives)
                {
                    Collect(alternative, operand, context, table, arms);
                }

                break;
            case EnumerationType enumeration:
                arms.Add(new EnumerationArm([.. enumeration.Values], table));
                break;
            case AtomicType atomic when LabeledRecordTypes.TryResolve(atomic.Name, context, out _):
                // The name of a labeled record type is no atomic type: the alternative converts the item itself, as a record type written in full does.
                arms.Add(
                    new StructuredArm(
                        CoercionPlan.Create(new SequenceType(type.Location, type, Occurrence.ExactlyOne), context)
                    )
                );
                break;
            case AtomicType atomic:
                var single = new SingleType(atomic.Location, atomic.Name, false);
                var id = CastTargetResolver.Resolve(single, context, table, out var user);
                arms.Add(
                    new AtomicArm(id, user, table, CastingLowerings.NamespacesFor(operand, context, table, id, user))
                );
                break;
            case AnyMapTest or TypedMapTest or AnyArrayTest or TypedArrayTest or AnyRecordTest or TypedRecordTest:
                arms.Add(
                    new StructuredArm(
                        CoercionPlan.Create(
                            new SequenceType(type.Location, type, Occurrence.ExactlyOne),
                            context,
                            coerceChoices: false
                        )
                    )
                );
                break;
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPST0051, type.Location.Offset, type.Location.Length);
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

    private sealed class StructuredArm(CoercionPlan plan) : Arm
    {
        public override CastStatus TryCast(
            in XdmSequence operand,
            XPathEvaluationContext context,
            out XdmSequence result
        )
        {
            try
            {
                result = plan.Coerce(operand, context.Annotations, context.Limits, context);
                return CastStatus.Ok;
            }
            catch (XPathException exception) when (exception.Diagnostic.QName.LocalName == "XPTY0004")
            {
                result = default;
                return CastStatus.NotAllowed;
            }
        }
    }
}
