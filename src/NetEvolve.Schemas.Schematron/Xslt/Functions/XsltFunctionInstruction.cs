namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:function</c> (XSLT 2.0 section 10.3, design #150 EP-9 and EP-13): a top-level declaration with a prefixed name (under <c>xslt4</c>, an unprefixed name for a private function), an optional
/// <see langword="as"/> type, <c>xsl:param</c> children (under <c>xslt4</c> optional ones with a default value), and a sequence constructor. The compile scope of the element is the function scope: the
/// schema-level names, padded with empty entries up to the first slot a function may use (above every slot of the schema, phase,
/// pattern, and rule blocks), so a body reads schema-level variables and its own parameters and locals, and nothing of a phase,
/// pattern, or rule. Every problem is reported through the context and the compile continues after one; a failed compile returns
/// <see langword="false"/> with a default problem, which means that the problems are already reported.
/// </summary>
/// <remarks>
/// Limitations: <see langword="override"/> is read and kept, but the precedence rule of an imported function is applied by the table with the
/// import precedence of the module (SCH-65, #286); the schema-aware types of <see langword="as"/> await DEF-11 (#23).
/// </remarks>
internal sealed class XsltFunctionInstruction : IXsltInstruction
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlSchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const string XmlSchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string ParamLocalName = "param";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "function");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var xslt4 = IsXslt4(context);
        var ok = TryReadName(context, xslt4, out var name, out var written);
        ok &= TryReadResultType(context, written, out var result);
        ok &= TryReadOverride(context, written, out var overridesImported);
        ok &= !xslt4 || TryReadCache(context, written);

        var names = new List<string>(context.Scope.VariableNames);
        var slotBase = names.Count;
        var parameters = new List<XsltFunctionParameter>();
        var bodyStart = ReadHead(context, names, parameters, out var headOk);
        ok &= headOk;
        var slotEnd = names.Count;
        ok &= !xslt4 || TryCompileDefaults(context, names.Count, parameters, ref slotEnd);
        ok &= XsltSequenceConstructor.TryCompile(context, bodyStart, names, out var body);
        if (!ok)
        {
            return false;
        }

        var component = new XsltFunctionComponent(
            name,
            written,
            parameters,
            result,
            body,
            slotBase,
            Math.Max(names.Count, slotEnd) - slotBase,
            SchemaSlots(body, slotBase, parameters),
            overridesImported,
            XsltElementResolver.LocationOf(context.Element, null)
        );
        executable = new XsltFunctionDeclaration(component);
        return true;
    }

    /// <summary>
    /// Reads the expanded name and the arity of an <c>xsl:function</c> element without compiling it, so the signatures are known before
    /// any body is compiled and a function body, a variable, or a rule can call every function, itself included.
    /// </summary>
    /// <param name="element">The <c>xsl:function</c> element.</param>
    /// <param name="namespaces">The namespaces of the schema, which bind a prefix that the element does not.</param>
    /// <param name="name">The expanded name when the result is <see langword="true"/>.</param>
    /// <param name="arity">The number of <c>xsl:param</c> children at the start of the content, without those with a false <c>use-when</c>.</param>
    /// <param name="minArity">The lowest number of arguments of a call: the position of the last required parameter; under <c>xslt4</c> a parameter with <c>required="no"</c> is optional.</param>
    /// <param name="binding">The binding that evaluates the conditions of the parameters, or <see langword="null"/> to count them all.</param>
    /// <param name="scope">The scope of the element for the conditions.</param>
    /// <param name="statics">The static values the conditions read, or <see langword="null"/> for none.</param>
    /// <param name="parameters">Receives the name and the requirement of every parameter in order, for a keyword argument of a call; <see langword="null"/> to skip them.</param>
    /// <returns><see langword="false"/> when the name is missing or invalid; the compile of the element reports it.</returns>
    internal static bool TryReadSignature(
        XPathNode element,
        IReadOnlyList<SchematronNamespace> namespaces,
        out XPathQName name,
        out int arity,
        out int minArity,
        IQueryBinding? binding = null,
        QueryStaticScope? scope = null,
        XsltStaticValues? statics = null,
        List<KeywordParameter>? parameters = null
    )
    {
        name = default;
        arity = 0;
        minArity = 0;
        var xslt4 = binding is not null && QueryBindingNames.IsXslt4(binding.Name);
        if (
            !XsltElementReader.TryGetAttribute(element, "name", out var written)
            || !TryExpand(element, written, namespaces, xslt4 && IsPrivate(element), out name, out _, out _)
        )
        {
            return false;
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, ParamLocalName))
            {
                // A parameter with a false use-when is no parameter (#1524); a condition that fails is reported by the compile of the function.
                if (
                    binding is null
                    || scope is null
                    || !XsltUseWhen.TryIsExcluded(
                        new XPathNode(child),
                        binding,
                        scope,
                        new DiscardingSink(),
                        out var excluded,
                        statics
                    )
                    || !excluded
                )
                {
                    arity++;
                    var required = !xslt4 || IsRequired(new XPathNode(child));
                    if (required)
                    {
                        minArity = arity;
                    }

                    // A name that does not expand takes the empty one, which no keyword matches; the compile reports it.
                    var parameterName = default(XPathQName);
                    if (
                        parameters is not null
                        && XsltElementReader.TryParseQName(
                            XsltElementReader.NameOrEmpty(new XPathNode(child)).Trim(),
                            out var prefix,
                            out var local
                        )
                    )
                    {
                        var uri = string.Empty;
                        if (prefix is null || TryResolve(new XPathNode(child), prefix, namespaces, out uri))
                        {
                            parameterName = new XPathQName(uri, local);
                        }
                    }

                    parameters?.Add(new KeywordParameter(parameterName, required));
                }
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                break;
            }
        }

        return true;
    }

    /// <summary>
    /// Tells whether a parameter is required: it is unless <see langword="required"/> is no, <see langword="false"/>, or 0. A value that is not a
    /// boolean counts as required here; the compile of the parameter reports it.
    /// </summary>
    internal static bool IsRequired(XPathNode parameter) =>
        !XsltElementReader.TryGetAttribute(parameter, "required", out var text) || !IsFalse(text.Trim());

    private static bool IsFalse(string text) =>
        string.Equals(text, "no", StringComparison.Ordinal)
        || string.Equals(text, "false", StringComparison.Ordinal)
        || string.Equals(text, "0", StringComparison.Ordinal);

    private static bool IsXslt4(XsltCompileContext context) => QueryBindingNames.IsXslt4(context.Binding?.Name);

    // The default visibility of a function is private (XSLT 3.0 section 3.5.3); only a private function can be in no namespace.
    private static bool IsPrivate(XPathNode element) =>
        !XsltElementReader.TryGetAttribute(element, "visibility", out var visibility)
        || string.Equals(visibility.Trim(), "private", StringComparison.Ordinal);

    // The cache attribute is a hint that the processor may ignore (XSLT 4.0 draft, "Memoization"): only its value is checked.
    private static bool TryReadCache(XsltCompileContext context, string written)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, "cache", out var text) || IsBoolean(text.Trim()))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value '{text}' of the cache attribute of the function '{written}' is not a boolean (yes or no).",
            context.Element,
            "XTSE0020"
        );
        return false;
    }

    private static bool IsBoolean(string text) =>
        IsFalse(text)
        || string.Equals(text, "yes", StringComparison.Ordinal)
        || string.Equals(text, "true", StringComparison.Ordinal)
        || string.Equals(text, "1", StringComparison.Ordinal);

    // The slots of the schema level that the body reads; the slots of the function itself are bound by the call.
    private static int[] SchemaSlots(XsltBodyExecutable body, int slotBase, List<XsltFunctionParameter> parameters)
    {
        var slots = new List<int>();
        foreach (var slot in body.ReferencedSlots)
        {
            if (slot < slotBase)
            {
                slots.Add(slot);
            }
        }

        // The default values run at the call, so the slots they read are bound at entry as well.
        foreach (var parameter in parameters)
        {
            if (parameter.Default is IXsltSlotReader reader)
            {
                foreach (var slot in reader.ReferencedSlots)
                {
                    if (slot < slotBase && !slots.Contains(slot))
                    {
                        slots.Add(slot);
                    }
                }
            }
        }

        return slots.ToArray();
    }

    // The default value of an optional parameter is compiled like a global variable: it sees the schema-level names and no parameter
    // (one empty entry per parameter keeps the slots, and hides the names), and the locals of its content take the slots above every
    // parameter. The call evaluates it with the focus of the caller (XSLT 4.0 draft, "Parameters").
    private static bool TryCompileDefaults(
        XsltCompileContext context,
        int parameterEnd,
        List<XsltFunctionParameter> parameters,
        ref int slotEnd
    )
    {
        var ok = true;
        var scope = context.Scope;
        foreach (var parameter in parameters)
        {
            if (parameter.Required)
            {
                continue;
            }

            var element = parameter.Element;
            var names = new List<string>(scope.VariableNames);
            while (names.Count < parameterEnd)
            {
                names.Add(string.Empty);
            }

            var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var select);
            if (hasSelect && XsltVariableInstruction.HasContent(element))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    $"The parameter '{parameter.Name}' has either a select attribute or content, not both.",
                    element,
                    "XTSE0620"
                );
                ok = false;
            }
            else if (hasSelect)
            {
                var binding = context.Binding
                    ?? throw new InvalidOperationException(
                        "The compiler of the context gave no query binding for an expression."
                    );
                var valueScope = new QueryStaticScope(
                    scope.Namespaces,
                    names,
                    scope.BaseUri,
                    scope.Edition,
                    null,
                    scope.DefaultElementNamespace,
                    scope.DefaultCollation,
                    context.InRoleOf(element).Scope.SchemaRole
                );
                if (binding.TryCompile(select, QueryExpressionKind.Value, valueScope, out var value, out var found))
                {
                    parameter.Default = new XsltVariableExecutable(parameter.Name, parameter.Slot, value);
                }
                else
                {
                    context.Problems.Add(in found);
                    ok = false;
                }
            }
            else if (XsltVariableInstruction.HasContent(element))
            {
                if (XsltSequenceConstructor.TryCompile(context, element.Node.FirstChild, names, out var body))
                {
                    parameter.Default = new XsltVariableContentExecutable(
                        parameter.Name,
                        parameter.Slot,
                        parameter.Type,
                        body,
                        parameter.Location,
                        names.Count
                    );
                    slotEnd = Math.Max(slotEnd, names.Count);
                }
                else
                {
                    ok = false;
                }
            }
        }

        return ok;
    }

    private static bool TryReadResultType(XsltCompileContext context, string written, out XsltSequenceType? result)
    {
        result = null;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            return true;
        }

        if (
            XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out result,
                out var diagnostic
            )
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the function '{written}' is not valid: {diagnostic.Message}",
            element,
            diagnostic.Code
        );
        return false;
    }

    private static bool TryReadOverride(XsltCompileContext context, string written, out bool overridesImported)
    {
        overridesImported = true;
        if (!XsltElementReader.TryGetAttribute(context.Element, "override", out var text))
        {
            return true;
        }

        if (string.Equals(text, "no", StringComparison.Ordinal))
        {
            overridesImported = false;
            return true;
        }

        if (string.Equals(text, "yes", StringComparison.Ordinal))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value '{text}' of the override attribute of the function '{written}' is neither yes nor no.",
            context.Element,
            "XTSE0020"
        );
        return false;
    }

    // Reads the xsl:param children at the start of the content and returns the first node of the body.
    private static XmlNode ReadHead(
        XsltCompileContext context,
        List<string> names,
        List<XsltFunctionParameter> parameters,
        out bool ok
    )
    {
        ok = true;
        var child = context.Element.Node.FirstChild;
        for (; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, ParamLocalName))
            {
                // A false use-when removes the parameter, as TryReadSignature does for the arity (#1524).
                if (!XsltUseWhen.TryIsExcluded(context, new XPathNode(child), out var excluded))
                {
                    ok = false;
                }
                else if (!excluded)
                {
                    ok &= ReadParameter(context, new XPathNode(child), names, parameters);
                }
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                break;
            }
        }

        return child;
    }

    private static bool ReadParameter(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        List<XsltFunctionParameter> parameters
    )
    {
        // A failed parameter still takes its slot, so the slots of the later ones stay where the compile expects them.
        // The slot is named by the expanded name, so a reference with any prefix of the namespace finds it (#3132).
        var key = XsltSequenceConstructor.VariableKeyOf(element, context.Scope.Namespaces);
        if (!XsltParamInstruction.TryRead(context, element, names.Count, out var parameter))
        {
            names.Add(key);
            return false;
        }

        var duplicate = names.IndexOf(key, context.Scope.VariableNames.Count) >= 0;
        names.Add(key);
        if (duplicate)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.LetDuplicate,
                $"The function has two parameters named '{parameter.Name}'.",
                element,
                "XTSE0580"
            );
            return false;
        }

        parameters.Add(parameter);
        return true;
    }

    private static bool TryReadName(XsltCompileContext context, bool xslt4, out XPathQName name, out string written)
    {
        name = default;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "name", out written))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:function element has no name attribute.",
                element
            );
            return false;
        }

        if (
            !TryExpand(
                element,
                written,
                context.Scope.Namespaces,
                xslt4 && IsPrivate(element),
                out var expanded,
                out var constraint,
                out var reason
            )
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{written}' of the function {reason}.",
                element,
                constraint
            );
            return false;
        }

        name = expanded;
        return true;
    }

    // A stylesheet function needs a prefixed name in a namespace of its own (XTSE0740, XTSE0280, XTSE0080).
    private static bool TryExpand(
        XPathNode element,
        string written,
        IReadOnlyList<SchematronNamespace> namespaces,
        bool allowNoNamespace,
        out XPathQName name,
        out string? constraint,
        out string? reason
    )
    {
        name = default;
        constraint = null;
        reason = null;
        if (!XsltElementReader.TryParseQName(written, out var prefix, out var local))
        {
            constraint = "XTSE0020";
            reason = "is not a QName";
        }
        else if (prefix is null && allowNoNamespace)
        {
            name = new XPathQName(string.Empty, local);
        }
        else if (prefix is null)
        {
            constraint = "XTSE0740";
            reason =
                "has no prefix, which a stylesheet function needs to stay apart from the functions of the default namespace; under xslt4 only a private function can be in no namespace";
        }
        else if (!TryResolve(element, prefix!, namespaces, out var uri))
        {
            constraint = "XTSE0280";
            reason = $"uses the prefix '{prefix}', which is not bound to a namespace";
        }
        else if (IsReserved(uri))
        {
            constraint = "XTSE0080";
            reason = $"is in the reserved namespace '{uri}'";
        }
        else
        {
            name = new XPathQName(uri, local);
        }

        return reason is null;
    }

    // The in-scope namespaces of the element first, then the prefixes that the schema declares with ns: a rule calls the function by
    // that prefix, and the name of the declaration must mean the same namespace.
    private static bool TryResolve(
        XPathNode element,
        string prefix,
        IReadOnlyList<SchematronNamespace> namespaces,
        out string namespaceName
    )
    {
        if (XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            return true;
        }

        for (var i = namespaces.Count - 1; i >= 0; i--)
        {
            if (string.Equals(namespaces[i].Prefix, prefix, StringComparison.Ordinal))
            {
                namespaceName = namespaces[i].NamespaceName;
                return true;
            }
        }

        return false;
    }

    private static bool IsReserved(string namespaceName) =>
        string.Equals(namespaceName, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
        || string.Equals(namespaceName, FunctionNamespace, StringComparison.Ordinal)
        || string.Equals(namespaceName, XmlNamespace, StringComparison.Ordinal)
        || string.Equals(namespaceName, XmlSchemaNamespace, StringComparison.Ordinal)
        || string.Equals(namespaceName, XmlSchemaInstanceNamespace, StringComparison.Ordinal);

    // The condition that fails is reported again by the compile of the function, so the signature scan drops it.
    private sealed class DiscardingSink : IProblemSink
    {
        public void Add(in SchematronProblem problem) { }
    }
}
