namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A sequence type bound against a static context (XPath 2.0, 2.5.3) with the matching rules of 2.5.4. One matcher serves
/// <c>instance of</c>, <c>treat as</c>, and later casting, function conversion, and typed variables. Immutable and thread-safe;
/// matching does not allocate per item.
/// </summary>
/// <remarks>See <see cref="ItemTypeMatcher"/> for the limitations of the item types.</remarks>
internal sealed class SequenceTypeMatcher
{
    private readonly ItemTypeMatcher _item;
    private readonly Occurrence _occurrence;
    private readonly bool _emptySequence;

    private SequenceTypeMatcher(ItemTypeMatcher item, Occurrence occurrence, bool emptySequence)
    {
        _item = item;
        _occurrence = occurrence;
        _emptySequence = emptySequence;
    }

    /// <summary>Binds a sequence type.</summary>
    /// <param name="syntax">The syntax of the sequence type; no item type stands for <c>empty-sequence()</c>.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns>The matcher.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a type name is not a built-in type (XPST0051), or a schema declaration is named (XPST0008).</exception>
    public static SequenceTypeMatcher Create(SequenceType syntax, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(context);

        return syntax.ItemType is null
            ? new(default, Occurrence.ExactlyOne, emptySequence: true)
            : new(ItemTypeMatcher.Bind(syntax.ItemType, context), syntax.Occurrence, emptySequence: false);
    }

    /// <summary>Gets the number of parameters of the typed function test that this matcher binds; <see langword="null"/> when it is no typed function test.</summary>
    internal int? FunctionTestArity => _emptySequence ? null : _item.FunctionSignature?.Arity;

    /// <summary>Gets a value indicating whether this matcher binds a labeled record type.</summary>
    internal bool IsLabeledRecord => !_emptySequence && _item.LabeledRecord is not null;

    /// <summary>Determines whether a value matches; nodes are untyped.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the value matches the sequence type.</returns>
    public bool Matches(in XdmSequence value) => Matches(value, UntypedAnnotationSource.Instance);

    /// <summary>Applies the coercion rules for a labeled record type (XPath 4.0, Coercion Rules): each map of the value is converted to a record.</summary>
    /// <param name="value">The value.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="limits">The limits that bound the nesting of arrays to atomize.</param>
    /// <param name="coerced">The converted value; <see langword="default"/> when this is no labeled record type or the value is not a sequence of maps of an allowed length.</param>
    /// <param name="context">The evaluation context of the initial values and constraints, <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the matcher is a labeled record type and the value could be converted.</returns>
    /// <exception cref="XPathException">A map cannot be coerced to the record type (XPTY0004), or its integrity constraint fails (XPDY0157).</exception>
    public bool TryCoerceRecord(
        in XdmSequence value,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        out XdmSequence coerced,
        XPathEvaluationContext? context = null
    )
    {
        coerced = default;
        var type = _item.LabeledRecord;
        var count = value.Count;
        if (type is null || _emptySequence || !CountMatches(count))
        {
            return false;
        }

        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            if (!value[i].TryGetFunction(out var function) || function is not XdmMap map)
            {
                return false;
            }

            items[i] = XdmItem.FromFunction(type.Coerce(map, annotations, limits, context));
        }

        coerced = XdmSequence.FromOwnedArray(items);
        return true;
    }

    /// <summary>Applies function coercion (XPath 3.0, 3.1.5.2): a value that is a sequence of function items of the arity of a typed function test is converted to the test.</summary>
    /// <param name="value">The value.</param>
    /// <param name="coerced">The value with each function item wrapped to the signature of the test; <see langword="default"/> when the value cannot be coerced.</param>
    /// <returns><see langword="true"/> when the matcher is a typed function test, the number of items is allowed, and every item is a function item of the arity of the test.</returns>
    public bool TryCoerce(in XdmSequence value, out XdmSequence coerced)
    {
        coerced = default;
        var signature = _item.FunctionSignature;
        var count = value.Count;
        if (signature is null || _emptySequence || !CountMatches(count))
        {
            return false;
        }

        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            // XPath 4.0, Coercion Rules: a function item with fewer parameters than the test is accepted; the extra arguments are ignored.
            // The test keeps its parameter types invariant under 4.0 only, so the lower levels still need the arity of the test.
            if (
                !value[i].TryGetFunction(out var function)
                || !(
                    function!.Arity == signature.Arity
                    || (function.Arity < signature.Arity && signature.InvariantParameters)
                )
                || !_item.AnnotationsHold(function)
            )
            {
                return false;
            }

            items[i] =
                function.Arity == signature.Arity && function.Signature.IsSubtypeOf(signature)
                    ? value[i]
                    : XdmItem.FromFunction(new CoercedFunction(function, signature));
        }

        coerced = XdmSequence.FromOwnedArray(items);
        return true;
    }

    /// <summary>Determines whether a value matches.</summary>
    /// <param name="value">The value.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when the value matches the sequence type.</returns>
    public bool Matches(in XdmSequence value, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(annotations);

        var count = value.Count;
        if (_emptySequence)
        {
            return count == 0;
        }

        if (!CountMatches(count))
        {
            return false;
        }

        if (count == 0 || _item.IsAnyItem)
        {
            return true;
        }

        // The name test is bound once per tree, not per item.
        XmlTree? tree = null;
        XPathNodeMatcher bound = default;
        foreach (var item in value)
        {
            if (!_item.Matches(item, annotations, ref tree, ref bound))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Applies the coercion rule for JNodes (XPath 4.0, Coercion Rules): a JNode that does not match the item type is replaced by the items of its value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="replaced">The value with each such JNode replaced; <see langword="default"/> when no JNode was replaced.</param>
    /// <returns><see langword="true"/> when at least one JNode was replaced.</returns>
    public bool TryReplaceJNodes(in XdmSequence value, IXdmTypeAnnotationSource annotations, out XdmSequence replaced)
    {
        replaced = default;
        if (_emptySequence)
        {
            return false;
        }

        var count = value.Count;
        var found = false;
        for (var i = 0; i < count; i++)
        {
            found |= value[i].IsJNode;
        }

        if (!found)
        {
            return false;
        }

        XmlTree? tree = null;
        XPathNodeMatcher bound = default;
        var items = default(XdmItemList);
        try
        {
            var changed = false;
            for (var i = 0; i < count; i++)
            {
                var item = value[i];
                if (item.IsJNode && !_item.Matches(item, annotations, ref tree, ref bound))
                {
                    _ = item.TryGetJNode(out var jnode);
                    items.AddRange(jnode.Value);
                    changed = true;
                }
                else
                {
                    items.Add(item);
                }
            }

            if (changed)
            {
                // One copy from the pooled list into the exact result array, which the sequence then owns.
                replaced = items.Count == 0 ? XdmSequence.Empty : XdmSequence.FromOwnedArray(items.Items.ToArray());
            }

            return changed;
        }
        finally
        {
            items.Dispose();
        }
    }

    private bool CountMatches(int count) =>
        _occurrence switch
        {
            Occurrence.ExactlyOne => count == 1,
            Occurrence.ZeroOrOne => count <= 1,
            Occurrence.OneOrMore => count >= 1,
            _ => true,
        };
}
