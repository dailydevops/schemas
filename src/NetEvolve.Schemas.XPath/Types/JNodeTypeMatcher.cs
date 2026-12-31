namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.Xml.Datatypes.Floating;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A <c>jnode(...)</c> item type bound against a static context (XPath 4.0, "JNode Types"): the first argument constrains
/// <c>jkey</c>, the second one is a sequence type that <c>jvalue</c> has to match. Immutable and thread-safe.
/// </summary>
internal sealed class JNodeTypeMatcher
{
    private JNodeTypeMatcher(JNodeKeySelector selector, XdmItem key, SequenceTypeMatcher? value)
    {
        Selector = selector;
        Key = key;
        Value = value;
    }

    /// <summary>Gets the kind of the key constraint.</summary>
    public JNodeKeySelector Selector { get; }

    /// <summary>Gets the constant of <see cref="JNodeKeySelector.Constant"/>.</summary>
    public XdmItem Key { get; }

    /// <summary>Gets the matcher of the value; <see langword="null"/> when the type does not constrain it.</summary>
    public SequenceTypeMatcher? Value { get; }

    /// <summary>Binds the syntax of a JNode type.</summary>
    /// <param name="syntax">The syntax.</param>
    /// <param name="context">The static context that resolves the prefixes of the value type.</param>
    /// <returns>The matcher.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a type name is not a built-in type (XPST0051), or a numeric constant is out of range (FOAR0002).</exception>
    public static JNodeTypeMatcher Create(JNodeType syntax, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(context);

        var key = syntax.Key is null ? default : ToItem(syntax.Key, context);
        var value = syntax.ValueType is null ? null : SequenceTypeMatcher.Create(syntax.ValueType, context);
        return new(syntax.KeySelector, key, value);
    }

    /// <summary>Determines whether a JNode matches.</summary>
    /// <param name="node">The node.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node in the value.</param>
    /// <returns><see langword="true"/> when the key and the value match.</returns>
    public bool Matches(in XPathJNode node, IXdmTypeAnnotationSource annotations)
    {
        switch (Selector)
        {
            case JNodeKeySelector.Root:
                if (!node.IsRoot)
                {
                    return false;
                }

                break;
            case JNodeKeySelector.Constant:
                if (node.Key is not { } key || !MapKeys.SameKey(in key, Key))
                {
                    return false;
                }

                break;
            default:
                break;
        }

        return Value is null || Value.Matches(node.Value, annotations);
    }

    // The literals of a constant: a string, or an integer, decimal, or double with an optional minus sign in the lexeme.
    private static XdmItem ToItem(Expression literal, XPathStaticContext context)
    {
        switch (literal)
        {
            case StringLiteral text:
                return XdmItem.FromString(text.Value);
            case FunctionCall { Arguments.Count: 0 } call when call.Name.LocalName is "true" or "false":
                return XdmItem.FromBoolean(call.Name.LocalName == "true");
            case QNameLiteral qname:
                return ToQName(qname, context);
            case IntegerLiteral integer:
                var parsed = XsdDecimal.Parse(integer.Lexeme.AsSpan());
                if (parsed.Success)
                {
                    var big = DecimalArithmetic.ToBigInteger(parsed.Value);
                    if (big.Success)
                    {
                        return XdmItem.FromBigInteger(big.Value);
                    }
                }

                throw Overflow(literal);
            case DecimalLiteral number:
                var decimalResult = XsdDecimal.Parse(number.Lexeme.AsSpan());
                return decimalResult.Success ? XdmItem.FromDecimal(decimalResult.Value) : throw Overflow(literal);
            case DoubleLiteral floating:
                var doubleResult = XsdFloatingPoint.ParseDouble(floating.Lexeme.AsSpan(), XsdVersion.V10);
                return doubleResult.Success ? XdmItem.FromDouble(doubleResult.Value) : throw Overflow(literal);
            default:
                throw XPathErrors.Exception(XPathErrorCodes.XPST0003, literal.Location.Offset, literal.Location.Length);
        }
    }

    // A prefixed name is expanded with the statically known namespaces; an unprefixed name is in no namespace.
    private static XdmItem ToQName(QNameLiteral literal, XPathStaticContext context)
    {
        var name = literal.Name;
        var namespaceName = name.NamespaceUri;
        if (
            namespaceName is null
            && name.Prefix is not null
            && !context.TryResolveNamespace(name.Prefix, out namespaceName)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        var expanded = new XsdQName(string.IsNullOrEmpty(namespaceName) ? null : namespaceName, name.LocalName);
        return XdmItem.FromQName(new XdmQName(expanded, name.Prefix));
    }

    private static XPathException Overflow(Expression node) =>
        XPathErrors.Exception(XPathErrorCodes.FOAR0002, node.Location.Offset, node.Location.Length);
}
