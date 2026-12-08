namespace NetEvolve.Schemas.Xml.Model.Mutable;

using System;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>Validation shared by the edit methods; an invalid value is reported as an <see cref="ArgumentException"/>.</summary>
/// <remarks>The guards are the BCL <c>ThrowIf*</c> methods: each check is stated as a count that must have an expected value.</remarks>
internal static class XmlMutableNames
{
    internal static (string NamespaceUri, string Prefix) Validate(
        string localName,
        string? namespaceUri,
        string? prefix
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        RequireNCName(localName, nameof(localName));
        var ns = namespaceUri ?? string.Empty;
        var p = prefix ?? string.Empty;
        if (p.Length > 0)
        {
            RequireNCName(p, nameof(prefix));

            // A prefix is a binding hint for a namespace, so it needs a non-empty URI.
            ArgumentOutOfRangeException.ThrowIfLessThan(ns.Length, 1, nameof(namespaceUri));
        }

        return (ns, p);
    }

    internal static void ValidateChars(string text) =>
        ArgumentOutOfRangeException.ThrowIfNotEqual(XmlCharClass.IndexOfNonChar(text.AsSpan()), -1, nameof(text));

    private static void RequireNCName(string name, string paramName)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(XmlCharClass.NameLength(name.AsSpan()), name.Length, paramName);
        ArgumentOutOfRangeException.ThrowIfNotEqual(name.AsSpan().IndexOf(':'), -1, paramName);
    }
}
