namespace NetEvolve.Schemas.XPath.Casting.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Casting to a sequence type (XPath 4.0): the cast of the members of an array, of the entries of a map, and of the fields of a record.
/// </summary>
/// <remarks>
/// An item that matches the item type is kept, any other item is cast when the item type is a cast target, and the number of items must conform to the
/// occurrence indicator. Every failure is raised, so the caller of <c>castable as</c> catches it.
/// </remarks>
internal sealed class SequenceCast
{
    private readonly SequenceTypeMatcher _matcher;
    private readonly LabeledRecordType? _record;
    private readonly TypedCastPlan? _plan;

    private SequenceCast(SequenceTypeMatcher matcher, LabeledRecordType? record, TypedCastPlan? plan)
    {
        _matcher = matcher;
        _record = record;
        _plan = plan;
    }

    /// <summary>Binds a sequence type.</summary>
    /// <param name="type">The sequence type.</param>
    /// <param name="context">The static context.</param>
    /// <param name="table">The casting table.</param>
    /// <returns>The cast.</returns>
    /// <exception cref="XPathException">A prefix is not bound or a type name is unknown.</exception>
    public static SequenceCast Create(SequenceType type, XPathStaticContext context, CastingTable table)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(table);

        var matcher = SequenceTypeMatcher.Create(type, context);
        var item = NamedItemTypes.Expand(type.ItemType, context, out var declared);
        if (item is null)
        {
            return new(matcher, null, null);
        }

        if (LabeledRecordTypes.TryResolve(item, declared, out var record))
        {
            return new(matcher, record, null);
        }

        var plan = TypedCastPlan.IsCastTarget(item, declared, table)
            ? TypedCastPlan.Create(item, new ContextItemExpression(item.Location), declared, table)
            : null;
        return new(matcher, null, plan);
    }

    /// <summary>Casts a value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The converted value.</returns>
    /// <exception cref="XPathException">An item cannot be cast (XPTY0004, FORG0001, or another casting error), or the number of items does not conform (XPTY0004).</exception>
    public XdmSequence Cast(in XdmSequence value, XPathEvaluationContext context)
    {
        if (_matcher.Matches(value, context.Annotations))
        {
            return value;
        }

        var items = new List<XdmItem>(value.Count);
        for (var i = 0; i < value.Count; i++)
        {
            var single = XdmSequence.Create(value[i]);
            if (_matcher.Matches(single, context.Annotations))
            {
                items.Add(value[i]);
            }
            else if (_plan is not null)
            {
                var status = _plan.TryCast(single, context, out var cast);
                items.Add(status == CastStatus.Ok ? cast[0] : throw XPathErrors.Exception(status.ToErrorCode()));
            }
            else if (_record is not null && value[i].TryGetFunction(out var function) && function is XdmMap map)
            {
                items.Add(XdmItem.FromFunction(_record.Cast(map, context.Annotations, context.Limits, context)));
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        var result = XdmSequence.FromOwnedArray([.. items]);
        return _matcher.Matches(result, context.Annotations)
            ? result
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
