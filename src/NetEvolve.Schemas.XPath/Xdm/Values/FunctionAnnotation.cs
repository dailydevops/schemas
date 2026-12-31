namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>An annotation of a function item (XQuery 4.0, Function Declaration and Inline Function Expression): an expanded name and the atomic values of its literals.</summary>
internal sealed class FunctionAnnotation
{
    /// <summary>Gets the namespace of the annotations of the language, <c>xq</c>.</summary>
    public const string LanguageNamespace = "http://www.w3.org/2012/xquery";

    /// <summary>Gets the annotations of a function item that has none.</summary>
    public static IReadOnlyList<FunctionAnnotation> None { get; } = [];

    /// <summary>Initializes a new instance of the <see cref="FunctionAnnotation"/> class.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="values">The values of the literals in order, empty for an annotation without any.</param>
    public FunctionAnnotation(XPathQName name, XdmItem[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        Name = name;
        Values = values;
    }

    /// <summary>Gets the expanded name.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets the values of the literals in order.</summary>
    public XdmItem[] Values { get; }

    /// <summary>Gets a value indicating whether the annotation is <c>%xq:private</c>.</summary>
    public bool IsPrivate =>
        Name.LocalName == "private" && string.Equals(Name.NamespaceName, LanguageNamespace, StringComparison.Ordinal);
}
