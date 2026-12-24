namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.Optimization;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Renders a lowered tree as text from the properties of its nodes (not their fields), so the rendering names what a node means: its
/// kind, its operands, its steps and predicates, its limit and cutoff. A restructuring of the fields of a node does not change it.
/// </summary>
internal static class LoweredTreeDump
{
    private const int MaxDepth = 60;

    private const BindingFlags Properties = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static string Render(CompiledExpression compiled)
    {
        var text = new StringBuilder();
        _ = text.Append("depth=").Append(compiled.Depth.ToString(CultureInfo.InvariantCulture)).Append(' ');
        Write(text, compiled.Root, 0, []);
        return text.ToString();
    }

    private static void Write(StringBuilder text, object? value, int depth, HashSet<object> path)
    {
        switch (value)
        {
            case null:
                _ = text.Append("null");
                return;
            case string s:
                _ = text.Append('\'').Append(s).Append('\'');
                return;
            case XdmSequence sequence:
                WriteSequence(text, sequence);
                return;
            case IEnumerable items when value is not string:
                WriteItems(text, items, depth, path);
                return;
        }

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is decimal)
        {
            _ = text.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            return;
        }

        if (!IsLowered(type))
        {
            _ = text.Append(type.Name);
            if (type.GetProperty("Name", Properties) is { } name && name.GetIndexParameters().Length == 0)
            {
                _ = text.Append('[')
                    .Append(Convert.ToString(name.GetValue(value), CultureInfo.InvariantCulture))
                    .Append(']');
            }

            return;
        }

        if (depth > MaxDepth || !type.IsValueType && !path.Add(value))
        {
            _ = text.Append(type.Name).Append("...");
            return;
        }

        _ = text.Append(type.Name).Append('(');
        var first = true;
        foreach (var property in SortedProperties(type))
        {
            object? propertyValue;
            try
            {
                propertyValue = property.GetValue(value);
            }
            catch (TargetInvocationException)
            {
                propertyValue = "!";
            }

            _ = text.Append(first ? string.Empty : ", ").Append(property.Name).Append('=');
            first = false;
            Write(text, propertyValue, depth + 1, path);
        }

        _ = text.Append(')');
        if (!type.IsValueType)
        {
            _ = path.Remove(value);
        }
    }

    private static void WriteItems(StringBuilder text, IEnumerable items, int depth, HashSet<object> path)
    {
        _ = text.Append('[');
        var first = true;
        foreach (var item in items)
        {
            _ = text.Append(first ? string.Empty : ", ");
            first = false;
            Write(text, item, depth + 1, path);
        }

        _ = text.Append(']');
    }

    private static void WriteSequence(StringBuilder text, XdmSequence sequence)
    {
        _ = text.Append('<');
        for (var i = 0; i < sequence.Count; i++)
        {
            _ = text.Append(i == 0 ? string.Empty : " ");
            var item = sequence[i];
            if (item.TryGetBoolean(out var boolean))
            {
                _ = text.Append("boolean:").Append(boolean ? "true" : "false");
            }
            else if (item.TryGetInteger(out var integer))
            {
                _ = text.Append("integer:").Append(integer.ToString(CultureInfo.InvariantCulture));
            }
            else if (item.TryGetDecimal(out var number))
            {
                _ = text.Append("decimal:").Append(number.ToString());
            }
            else if (item.TryGetDouble(out var real))
            {
                _ = text.Append("double:").Append(real.ToString("R", CultureInfo.InvariantCulture));
            }
            else if (item.TryGetString(out var value))
            {
                _ = text.Append("string:").Append(value);
            }
            else
            {
                _ = text.Append(item.GetType().Name).Append(':').Append(item.ToString());
            }
        }

        _ = text.Append('>');
    }

    // The nodes and steps of the lowering, and the small values that describe them; everything else is named by its type.
    private static bool IsLowered(Type type) =>
        type.Namespace is { } ns
        && ns.StartsWith("NetEvolve.Schemas.XPath", StringComparison.Ordinal)
        && (
            typeof(ExecutableNode).IsAssignableFrom(type)
            || type.Name.Contains("Step", StringComparison.Ordinal)
            || type.Name.Contains("Predicate", StringComparison.Ordinal)
            || type.Name.Contains("Cutoff", StringComparison.Ordinal)
            || type.Name is "SourceSpan" or "XPathNodeTest"
        );

    // A property that ends in Array is an array view of a list that another property has (for the optimizer), not a property of its own.
    private static List<PropertyInfo> SortedProperties(Type type)
    {
        var found = new List<PropertyInfo>();
        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (var property in current.GetProperties(Properties | BindingFlags.DeclaredOnly))
            {
                if (
                    property.GetIndexParameters().Length == 0
                    && property.GetMethod is not null
                    && !property.Name.EndsWith("Array", StringComparison.Ordinal)
                    && !IsOverridden(found, property)
                )
                {
                    found.Add(property);
                }
            }
        }

        found.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
        return found;
    }

    private static bool IsOverridden(List<PropertyInfo> found, PropertyInfo property)
    {
        foreach (var other in found)
        {
            if (other.Name == property.Name)
            {
                return true;
            }
        }

        return false;
    }
}
