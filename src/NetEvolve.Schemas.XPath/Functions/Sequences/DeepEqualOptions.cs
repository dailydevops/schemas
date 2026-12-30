namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Functions.Uris;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The third argument of <c>fn:deep-equal</c> under XPath 4.0: an option map, or a collation URI, which is the map
/// <c>{ "collation": $uri }</c>. The option parameter conventions apply.
/// </summary>
/// <remarks>Limitation: <c>debug</c> is accepted and produces no messages.</remarks>
internal sealed class DeepEqualOptions
{
    internal XPathCollation Collation { get; private set; } = CodepointCollation.Instance;

    internal bool BaseUri { get; private set; }

    internal bool Comments { get; private set; }

    internal bool IdProperty { get; private set; }

    internal bool IdRefsProperty { get; private set; }

    internal bool IgnoreEmptyEntries { get; private set; }

    internal bool InScopeNamespaces { get; private set; }

    internal XdmFunction? ItemsEqual { get; private set; }

    internal bool MapOrder { get; private set; }

    internal bool NamespacePrefixes { get; private set; }

    internal bool NilledProperty { get; private set; }

    internal UnicodeNormalizationForm? NormalizationForm { get; private set; }

    internal bool Ordered { get; private set; } = true;

    internal bool ProcessingInstructions { get; private set; }

    internal bool Timezones { get; private set; }

    internal bool TypeAnnotations { get; private set; }

    internal bool TypeVariety { get; private set; } = true;

    internal bool TypedValues { get; private set; } = true;

    internal HashSet<XsdQName>? UnorderedElements { get; private set; }

    internal bool StripWhitespace { get; private set; }

    internal bool NormalizeWhitespace { get; private set; }

    /// <summary>Gets the default options with a collation.</summary>
    /// <param name="collation">The collation.</param>
    /// <returns>The options.</returns>
    internal static DeepEqualOptions Default(XPathCollation collation) => new() { Collation = collation };

    /// <summary>Reads the third argument of a call.</summary>
    /// <param name="argument">The argument: empty, one map, or one collation URI.</param>
    /// <param name="context">The evaluation context.</param>
    /// <param name="collations">The collations of the call.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option is unknown or has the wrong type (XPTY0004) or value (FOJS0005), or the collation is unknown (FOCH0002).</exception>
    internal static DeepEqualOptions Read(
        in XdmSequence argument,
        XPathEvaluationContext context,
        CollationScope collations
    )
    {
        var options = Default(collations.DefaultCollation);
        if (argument.IsEmpty)
        {
            return options;
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            options.Collation = Resolve(argument, context, collations);
            return options;
        }

        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            // A key that is an xs:QName in a namespace is an option of the implementation, which this one ignores.
            if (entries[i].Key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(entries[i].Key, out var key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            options.Set(key!, entries[i].Value, context, collations);
        }

        return options;
    }

    private void Set(string key, in XdmSequence value, XPathEvaluationContext context, CollationScope collations)
    {
        switch (key)
        {
            case "base-uri":
                BaseUri = Flag(value, context);
                break;
            case "collation":
                if (!value.IsEmpty)
                {
                    Collation = Resolve(value, context, collations);
                }

                break;
            case "comments":
                Comments = Flag(value, context);
                break;
            case "debug":
                _ = Flag(value, context);
                break;
            case "id-property":
                IdProperty = Flag(value, context);
                break;
            case "idrefs-property":
                IdRefsProperty = Flag(value, context);
                break;
            case "ignore-empty-entries":
                IgnoreEmptyEntries = Flag(value, context);
                break;
            case "in-scope-namespaces":
                InScopeNamespaces = Flag(value, context);
                break;
            case "items-equal":
                ItemsEqual = Callbacks.Require(value, 2);
                break;
            case "map-order":
                MapOrder = Flag(value, context);
                break;
            case "namespace-prefixes":
                NamespacePrefixes = Flag(value, context);
                break;
            case "nilled-property":
                NilledProperty = Flag(value, context);
                break;
            case "normalization-form":
                NormalizationForm = Form(Text(value, context));
                break;
            case "ordered":
                Ordered = Flag(value, context);
                break;
            case "processing-instructions":
                ProcessingInstructions = Flag(value, context);
                break;
            case "timezones":
                Timezones = Flag(value, context);
                break;
            case "type-annotations":
                TypeAnnotations = Flag(value, context);
                break;
            case "type-variety":
                TypeVariety = Flag(value, context);
                break;
            case "typed-values":
                TypedValues = Flag(value, context);
                break;
            case "unordered-elements":
                UnorderedElements = Names(value);
                break;
            case "whitespace":
                SetWhitespace(Text(value, context));
                break;
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }
    }

    // The type of the option is an enumeration, so any other string fails the coercion.
    private void SetWhitespace(string mode)
    {
        NormalizeWhitespace = string.Equals(mode, "normalize", StringComparison.Ordinal);
        StripWhitespace = NormalizeWhitespace || string.Equals(mode, "strip", StringComparison.Ordinal);
        if (!StripWhitespace && !string.Equals(mode, "preserve", StringComparison.Ordinal))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }
    }

    private static UnicodeNormalizationForm? Form(string name)
    {
        if (name.AsSpan().Trim().IsEmpty)
        {
            return null;
        }

        return UnicodeNormalization.TryParseForm(name.AsSpan(), out var form)
            ? form
            : throw XPathErrors.Exception(XPathErrorCodes.FOJS0005);
    }

    private static HashSet<XsdQName> Names(in XdmSequence value)
    {
        var names = new HashSet<XsdQName>();
        for (var i = 0; i < value.Count; i++)
        {
            _ = value[i].TryGetQName(out var name)
                ? names.Add(name!.Name)
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return names;
    }

    private static XPathCollation Resolve(
        in XdmSequence value,
        XPathEvaluationContext context,
        CollationScope collations
    ) => collations.Resolve([XdmSequence.Create(XdmItem.FromString(Text(value, context)))], 0);

    private static XdmSequence Coerce(in XdmSequence value, XPathItemType type, XPathEvaluationContext context) =>
        FunctionConversion.Convert(
            value,
            new XPathParameterType(type, Occurrence.ExactlyOne),
            context.Annotations,
            context.Limits,
            context
        );

    private static bool Flag(in XdmSequence value, XPathEvaluationContext context)
    {
        _ = Coerce(value, XPathItemType.Boolean, context)[0].TryGetBoolean(out var flag);
        return flag;
    }

    private static string Text(in XdmSequence value, XPathEvaluationContext context)
    {
        _ = Coerce(value, XPathItemType.String, context)[0].TryGetString(out var text);
        return text!;
    }
}
