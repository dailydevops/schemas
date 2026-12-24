namespace NetEvolve.Schemas.Schematron.Xslt.ItemTypes;

using System.Globalization;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:item-type</c> (XSLT 4.0 draft, "Named Item Types", qtspecs issue 1606): a top-level declaration with the required attributes
/// <c>name</c> and <see langword="as"/> and the optional <c>visibility</c> (<see langword="private"/> by default, or <see langword="public"/>). The <see langword="as"/> text is an item type
/// without an occurrence indicator, read as XPath 4.0. Under any other binding than <c>xslt4</c> the element stays unsupported.
/// </summary>
/// <remarks>
/// Limitation: an unprefixed name is in no namespace, as in every <see langword="as"/> attribute (<c>xpath-default-namespace</c> is not read); the declarations of a used package count as those of the principal stylesheet, and <c>visibility</c> is read and checked but
/// does not limit the use of the name, as <c>xsl:accept</c> and <c>xsl:expose</c> for types await #2901.
/// </remarks>
internal sealed class XsltItemTypeInstruction : IXsltInstruction
{
    private const string UnboundConstraint = "XTSE0280";
    private const string ReservedConstraint = "XTSE4030";

    internal static readonly string[] ReservedNamespaces =
    [
        XsltInstructionRegistry.Namespace,
        "http://www.w3.org/2001/XMLSchema",
        "http://www.w3.org/2001/XMLSchema-instance",
        "http://www.w3.org/XML/1998/namespace",
        "http://www.w3.org/2005/xpath-functions",
        "http://www.w3.org/2005/xpath-functions/math",
        "http://www.w3.org/2005/xpath-functions/map",
        "http://www.w3.org/2005/xpath-functions/array",
    ];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "item-type");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        if (!string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:item-type' is not supported.",
                XsltElementResolver.LocationOf(context.Element, null)
            );
            return false;
        }

        if (!TryRead(context.Element, out var declaration, out var failure))
        {
            XsltProblems.Report(context.Problems, failure.Code, failure.Message, context.Element, failure.Constraint);
            return false;
        }

        executable = declaration;
        return true;
    }

    /// <summary>Reads the declaration; the table of the stylesheet reads it the same way and leaves the report to the compile.</summary>
    /// <param name="element">The <c>xsl:item-type</c> element.</param>
    /// <param name="declaration">The declaration when the result is <see langword="true"/>.</param>
    /// <param name="failure">The first problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the attributes are valid.</returns>
    internal static bool TryRead(XPathNode element, out XsltItemTypeDeclaration declaration, out Failure failure)
    {
        declaration = null!;
        failure = default;
        if (!XsltElementReader.TryGetAttribute(element, "name", out var nameText))
        {
            failure = Missing("name");
            return false;
        }

        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            failure = Missing("as");
            return false;
        }

        var visibility = "private";
        if (XsltElementReader.TryGetAttribute(element, "visibility", out var visibilityText))
        {
            visibility = visibilityText.Trim();
            if (visibility is not ("private" or "public"))
            {
                failure = Invalid(
                    $"The visibility '{visibilityText}' of xsl:item-type is not private or public.",
                    null
                );
                return false;
            }
        }

        if (!TryExpandName(element, nameText, out var name, out failure))
        {
            return false;
        }

        if (Array.IndexOf(ReservedNamespaces, name.NamespaceName) >= 0)
        {
            failure = Invalid(
                $"The name '{nameText}' of xsl:item-type is in a reserved namespace (XTSE4030).",
                ReservedConstraint
            );
            return false;
        }

        if (!TryParseItemType(typeText, out var itemType, out var message))
        {
            failure = Invalid($"The as attribute '{typeText}' of xsl:item-type is not an item type: {message}", null);
            return false;
        }

        declaration = new XsltItemTypeDeclaration(name, itemType, visibility, element);
        return true;
    }

    /// <summary>Parses an item type, which is a sequence type without an occurrence indicator, as XPath 4.0.</summary>
    /// <param name="text">The text of the <see langword="as"/> attribute.</param>
    /// <param name="itemType">The item type when the result is <see langword="true"/>.</param>
    /// <param name="message">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the text is exactly one item type.</returns>
    internal static bool TryParseItemType(string text, out ItemType itemType, out string message)
    {
        itemType = null!;
        message = string.Empty;
        // An occurrence indicator, or empty-sequence(), would change the shape of the tree or the occurrence, and the first two checks catch both.
        if (
            !XPathParser.TryParse(
                ($"() instance of {text}").AsSpan(),
                XPathVersion.V40,
                out var tree,
                out var diagnostic
            )
        )
        {
            message = diagnostic.Message;
            return false;
        }

        if (
            tree is not InstanceOfExpression { Type: { ItemType: { } item } syntax }
            || syntax.Occurrence != Occurrence.ExactlyOne
        )
        {
            message = "the text is not exactly one item type without an occurrence indicator.";
            return false;
        }

        itemType = item;
        return true;
    }

    internal static bool TryExpandName(
        XPathNode element,
        string text,
        out XPathQName name,
        out Failure failure,
        string instruction = "xsl:item-type"
    )
    {
        name = default;
        failure = default;
        var trimmed = text.Trim();
        if (trimmed.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = Array.IndexOf(trimmed.ToCharArray(), '}');
            var local = close < 0 ? string.Empty : trimmed.Substring(close + 1);
            if (close < 0 || !XsltElementReader.TryParseQName(local, out var qualified, out _) || qualified is not null)
            {
                failure = Invalid($"The name '{text}' of {instruction} is not an EQName.", null);
                return false;
            }

            name = new XPathQName(trimmed.Substring(2, close - 2), local);
            return true;
        }

        if (!XsltElementReader.TryParseQName(trimmed, out var prefix, out var localName))
        {
            failure = Invalid($"The name '{text}' of {instruction} is not an EQName.", null);
            return false;
        }

        if (prefix is null)
        {
            // Like the types of every other as attribute, an unprefixed name is in no namespace: xpath-default-namespace is not read.
            name = new XPathQName(string.Empty, localName);
            return true;
        }

        if (!XsltElementReader.TryResolvePrefix(element, prefix, out var uri))
        {
            failure = Invalid($"The prefix of the name '{text}' of {instruction} is not bound.", UnboundConstraint);
            return false;
        }

        name = new XPathQName(uri, localName);
        return true;
    }

    private static Failure Missing(string attribute) =>
        new(
            SchematronDiagnosticCodes.AttributeMissing,
            $"The xsl:item-type element has no {attribute} attribute.",
            null
        );

    internal static Failure Invalid(string message, string? constraint) =>
        new(SchematronDiagnosticCodes.AttributeInvalid, message, constraint);

    /// <summary>A problem of the declaration, reported by the compile.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct Failure
    {
        internal Failure(DiagnosticCode code, string message, string? constraint)
        {
            Code = code;
            Message = message;
            Constraint = constraint;
        }

        /// <summary>Gets the diagnostic code.</summary>
        internal DiagnosticCode Code { get; }

        /// <summary>Gets the message.</summary>
        internal string Message { get; }

        /// <summary>Gets the XSLT error code, or <see langword="null"/>.</summary>
        internal string? Constraint { get; }
    }
}
