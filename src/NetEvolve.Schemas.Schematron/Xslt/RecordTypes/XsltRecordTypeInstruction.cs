namespace NetEvolve.Schemas.Schematron.Xslt.RecordTypes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.ItemTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using Failure = NetEvolve.Schemas.Schematron.Xslt.ItemTypes.XsltItemTypeInstruction.Failure;

/// <summary>
/// <c>xsl:record-type</c> with <c>xsl:field</c> children (XSLT 4.0 draft, "Labeled Record Types", qtspecs issues 2567, 2933, 1979): a
/// top-level declaration of a named record type with the optional <c>extends</c>, <c>constructor</c> (<c>yes</c> by default),
/// <c>visibility</c>, and <see langword="where"/>. A field has a <c>name</c>, an optional <see langword="as"/> (<c>item()*</c> by default), <see langword="fixed"/>, and an
/// initial value in <see langword="select"/>. The record type joins the named types of the stylesheet (see <see cref="XsltItemTypeTable"/>), and the
/// constructor function of the same name is built from the merged fields by <see cref="XsltRecordConstructors"/>. Under any other binding
/// than <c>xslt4</c> the element stays unsupported.
/// </summary>
/// <remarks>
/// Limitations: the initial value of a field is its <see langword="select"/> attribute, and a sequence constructor in <c>xsl:field</c> is the unsupported
/// construct error; an initial value and a <see langword="where"/> constraint see the XPath 4.0 core functions and the types of the stylesheet, but no
/// stylesheet variable, parameter, or function (see <see cref="XsltRecordExpression"/>); <c>visibility</c> is read and checked but does not limit the use
/// of the name, as for <c>xsl:item-type</c>; a record in a used package counts as one of the principal stylesheet. A field with a false
/// <c>use-when</c> is not part of the record type.
/// </remarks>
internal sealed class XsltRecordTypeInstruction : IXsltInstruction
{
    private const string Instruction = "xsl:record-type";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "record-type");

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
                "The XSLT element 'xsl:record-type' is not supported.",
                XsltElementResolver.LocationOf(context.Element, null)
            );
            return false;
        }

        var excluded = XsltItemTypeTable.Of(context.Element)?.ExcludedFields;
        if (!TryRead(context.Element, excluded, out var declaration, out var failure))
        {
            XsltProblems.Report(context.Problems, failure.Code, failure.Message, context.Element, failure.Constraint);
            return false;
        }

        // The table reports a conflict of names, a bad base, and a cycle before any body compiles; a declaration that is not in it has no
        // merged fields, and nothing is left to compile here.
        if (XsltItemTypeTable.Of(context.Element) is { } table && table.TryGetRecord(context.Element, out var record))
        {
            if (!XsltRecordConstructors.TryBuild(context, declaration, record, out var constructors))
            {
                return false;
            }

            declaration.SetConstructors(constructors);
        }

        executable = declaration;
        return true;
    }

    /// <summary>Reads the declaration; the table of the stylesheet reads it the same way and leaves the report to the compile.</summary>
    /// <param name="element">The <c>xsl:record-type</c> element.</param>
    /// <param name="excluded">The <c>xsl:field</c> elements with a false <c>use-when</c>, or <see langword="null"/> for none.</param>
    /// <param name="declaration">The declaration when the result is <see langword="true"/>.</param>
    /// <param name="failure">The first problem when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the element is valid.</returns>
    internal static bool TryRead(
        XPathNode element,
        HashSet<XPathNode>? excluded,
        out XsltRecordTypeDeclaration declaration,
        out Failure failure
    )
    {
        declaration = null!;
        failure = default;
        if (!XsltElementReader.TryGetAttribute(element, "name", out var nameText))
        {
            failure = Missing(Instruction, "name");
            return false;
        }

        if (!TryReadFlag(element, "visibility", "private", ["private", "public"], out var visibility, out failure))
        {
            return false;
        }

        if (!TryReadFlag(element, "constructor", "yes", ["yes", "no"], out var constructor, out failure))
        {
            return false;
        }

        if (!XsltItemTypeInstruction.TryExpandName(element, nameText, out var name, out failure, Instruction))
        {
            return false;
        }

        if (Array.IndexOf(XsltItemTypeInstruction.ReservedNamespaces, name.NamespaceName) >= 0)
        {
            failure = XsltItemTypeInstruction.Invalid(
                $"The name '{nameText}' of xsl:record-type is in a reserved namespace (XTSE4030).",
                "XTSE4030"
            );
            return false;
        }

        XPathQName? extends = null;
        if (XsltElementReader.TryGetAttribute(element, "extends", out var extendsText))
        {
            if (
                !XsltItemTypeInstruction.TryExpandName(element, extendsText, out var baseName, out failure, Instruction)
            )
            {
                return false;
            }

            extends = baseName;
        }

        string? where = null;
        if (XsltElementReader.TryGetAttribute(element, "where", out var whereText))
        {
            if (!XPathParser.TryParse(whereText.AsSpan(), XPathVersion.V40, out _, out var diagnostic))
            {
                failure = XsltItemTypeInstruction.Invalid(
                    $"The where attribute '{whereText}' of xsl:record-type is not an expression: {diagnostic.Message}",
                    null
                );
                return false;
            }

            where = whereText;
        }

        if (!TryReadFields(element, excluded, out var fields, out failure))
        {
            return false;
        }

        declaration = new XsltRecordTypeDeclaration(
            name,
            nameText.Trim(),
            extends,
            string.Equals(constructor, "yes", StringComparison.Ordinal),
            visibility,
            where,
            fields,
            element
        );
        return true;
    }

    private static bool TryReadFields(
        XPathNode element,
        HashSet<XPathNode>? excluded,
        out List<XsltRecordField> fields,
        out Failure failure
    )
    {
        fields = [];
        failure = default;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && XsltElementReader.IsWhitespace(child.StringValue))
            {
                continue;
            }

            if (child.Kind != XmlNodeKind.Element)
            {
                if (child.Kind == XmlNodeKind.Text)
                {
                    failure = XsltItemTypeInstruction.Invalid(
                        "The xsl:record-type element has text content, and only xsl:field children are allowed.",
                        "XTSE0010"
                    );
                    return false;
                }

                continue;
            }

            var field = new XPathNode(child);
            if (!XsltElementReader.IsXslt(child, "field"))
            {
                failure = XsltItemTypeInstruction.Invalid(
                    $"The xsl:record-type element has the child '{Describe(field)}', and only xsl:field children are allowed.",
                    "XTSE0010"
                );
                return false;
            }

            if (excluded is not null && excluded.Contains(field))
            {
                continue;
            }

            if (!TryReadField(field, out var read, out failure))
            {
                return false;
            }

            if (!names.Add(read.Name))
            {
                failure = XsltItemTypeInstruction.Invalid(
                    $"The record type has two fields named '{read.Name}' (XTSE4050).",
                    "XTSE4050"
                );
                return false;
            }

            fields.Add(read);
        }

        return true;
    }

    private static bool TryReadField(XPathNode field, out XsltRecordField read, out Failure failure)
    {
        read = null!;
        failure = default;
        if (!XsltElementReader.TryGetAttribute(field, "name", out var nameText))
        {
            failure = Missing("xsl:field", "name");
            return false;
        }

        var name = nameText.Trim();
        if (!XsltElementReader.TryParseQName(name, out var prefix, out _) || prefix is not null)
        {
            failure = XsltItemTypeInstruction.Invalid($"The field name '{nameText}' is not an NCName.", null);
            return false;
        }

        string? typeText = null;
        if (XsltElementReader.TryGetAttribute(field, "as", out var text))
        {
            if (!IsSequenceType(text, out var message))
            {
                failure = XsltItemTypeInstruction.Invalid(
                    $"The as attribute '{text}' of the field '{name}' is not a sequence type: {message}",
                    null
                );
                return false;
            }

            typeText = text;
        }

        if (!TryReadFlag(field, "fixed", "no", ["yes", "no"], out var fixedText, out failure))
        {
            return false;
        }

        var isFixed = string.Equals(fixedText, "yes", StringComparison.Ordinal);
        var hasSelect = XsltElementReader.TryGetAttribute(field, "select", out var select);
        var hasContent = HasContent(field);
        if (hasSelect && hasContent)
        {
            failure = XsltItemTypeInstruction.Invalid(
                $"The field '{name}' has both a select attribute and content; they are mutually exclusive.",
                "XTSE0620"
            );
            return false;
        }

        if (hasContent)
        {
            failure = new Failure(
                SchematronDiagnosticCodes.XsltUnsupported,
                $"A sequence constructor as the initial value of xsl:field is not supported; the field '{name}' needs a select attribute.",
                null
            );
            return false;
        }

        if (isFixed && !hasSelect)
        {
            failure = XsltItemTypeInstruction.Invalid(
                $"The fixed field '{name}' has no initial value; a fixed field needs a select attribute.",
                null
            );
            return false;
        }

        if (hasSelect && !XPathParser.TryParse(select!.AsSpan(), XPathVersion.V40, out _, out var diagnostic))
        {
            failure = XsltItemTypeInstruction.Invalid(
                $"The select attribute '{select}' of the field '{name}' is not an expression: {diagnostic.Message}",
                null
            );
            return false;
        }

        read = new XsltRecordField(name, typeText, isFixed, hasSelect ? select : null, field);
        return true;
    }

    private static bool HasContent(XPathNode field)
    {
        for (var child = field.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Parses the <see langword="as"/> type of a field as XPath 4.0.</summary>
    /// <param name="text">The text, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="syntax">The syntax tree; <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="message">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the text is absent or a sequence type.</returns>
    internal static bool TryParseType(string? text, out SequenceType? syntax, out string message)
    {
        syntax = null;
        message = string.Empty;
        if (text is null)
        {
            return true;
        }

        if (!XPathParser.TryParse(($"() instance of {text}").AsSpan(), XPathVersion.V40, out var tree, out var found))
        {
            message = found.Message;
            return false;
        }

        if (tree is not InstanceOfExpression instance)
        {
            message = "the text is not exactly one sequence type.";
            return false;
        }

        syntax = instance.Type;
        return true;
    }

    private static bool IsSequenceType(string text, out string message)
    {
        message = string.Empty;
        if (!XPathParser.TryParse(($"() instance of {text}").AsSpan(), XPathVersion.V40, out var tree, out var found))
        {
            message = found.Message;
            return false;
        }

        if (tree is not InstanceOfExpression)
        {
            message = "the text is not exactly one sequence type.";
            return false;
        }

        return true;
    }

    private static bool TryReadFlag(
        XPathNode element,
        string attribute,
        string fallback,
        string[] allowed,
        out string value,
        out Failure failure
    )
    {
        failure = default;
        value = fallback;
        if (!XsltElementReader.TryGetAttribute(element, attribute, out var text))
        {
            return true;
        }

        var trimmed = text.Trim();
        // A boolean attribute is yes or no, and true, false, 1, and 0 are the same values (XSLT 4.0, "Values of Attributes").
        if (allowed.Length == 2 && allowed[0] == "yes")
        {
            trimmed = trimmed switch
            {
                "true" or "1" => "yes",
                "false" or "0" => "no",
                _ => trimmed,
            };
        }

        if (Array.IndexOf(allowed, trimmed) < 0)
        {
            failure = XsltItemTypeInstruction.Invalid(
                $"The {attribute} '{text}' of {Describe(element)} is not {string.Join(" or ", allowed)}.",
                null
            );
            return false;
        }

        value = trimmed;
        return true;
    }

    private static string Describe(XPathNode element)
    {
        var tree = element.Tree!;
        var name = element.Node.Name;
        var local = tree.Names.GetString(name.Local);
        return
            !name.NamespaceUri.IsEmpty
            && string.Equals(
                tree.Names.GetString(name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            )
            ? $"xsl:{local}"
            : local;
    }

    private static Failure Missing(string instruction, string attribute) =>
        new(
            SchematronDiagnosticCodes.AttributeMissing,
            $"The {instruction} element has no {attribute} attribute.",
            null
        );
}
