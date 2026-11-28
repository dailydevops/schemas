namespace NetEvolve.Schemas.Schematron.Xslt.Whitespace;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> (XSLT 2.0 section 4.3): a top-level declaration with the required attribute
/// <c>elements</c>, a whitespace-separated list of name tests. The element is read here; the declarations are merged with the import
/// precedence by <see cref="XsltWhitespaceTable.Builder"/>, and the validated instance is stripped by <see cref="XsltWhitespaceStripper"/>.
/// Every problem is reported through the context and the compile continues after one; a failed compile returns <see langword="false"/>
/// with a default problem, which means that the problems are already reported.
/// </summary>
/// <remarks>
/// Limitation: an unprefixed name is in no namespace, the attribute <c>xpath-default-namespace</c> is not read. An empty list is a
/// declaration without a test.
/// </remarks>
internal sealed class XsltWhitespaceInstruction(bool strip) : IXsltInstruction
{
    private const string InvalidValueConstraint = "XTSE0020";
    private const string UnboundPrefixConstraint = "XTSE0280";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, strip ? "strip-space" : "preserve-space");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var display = "xsl:" + Name.LocalName;
        if (!XsltElementReader.TryGetAttribute(element, "elements", out var elements))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                $"The {display} element has no elements attribute.",
                element
            );
            return false;
        }

        var tests = new List<XsltWhitespaceTest>();
        var ok = true;
        foreach (var token in elements.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (TryReadTest(context, display, token, out var test))
            {
                tests.Add(test);
            }
            else
            {
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltWhitespaceDeclaration(strip, tests);
        return true;
    }

    private static bool TryReadTest(
        XsltCompileContext context,
        string display,
        string token,
        out XsltWhitespaceTest test
    )
    {
        test = default;
        if (token == "*")
        {
            test = XsltWhitespaceTest.Any();
            return true;
        }

        if (token.StartsWith("Q{", StringComparison.Ordinal))
        {
            return TryReadEqName(context, display, token, out test);
        }

        var colon = token.AsSpan().IndexOf(':');
        if (colon < 0)
        {
            return TryReadLocal(context, display, token, token, string.Empty, out test);
        }

        var prefix = token.Substring(0, colon);
        var local = token.Substring(colon + 1);
        if (prefix == "*")
        {
            if (!IsNcName(local))
            {
                return Invalid(context, display, token);
            }

            test = XsltWhitespaceTest.WithLocal(local);
            return true;
        }

        if (!IsNcName(prefix) || (local != "*" && !IsNcName(local)))
        {
            return Invalid(context, display, token);
        }

        if (!XsltElementReader.TryResolvePrefix(context.Element, prefix, out var namespaceName))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name test '{token}' of {display} uses the prefix '{prefix}', which is not bound to a namespace.",
                context.Element,
                UnboundPrefixConstraint
            );
            return false;
        }

        test =
            local == "*"
                ? XsltWhitespaceTest.InNamespace(namespaceName)
                : XsltWhitespaceTest.Named(namespaceName, local);
        return true;
    }

    private static bool TryReadEqName(
        XsltCompileContext context,
        string display,
        string token,
        out XsltWhitespaceTest test
    )
    {
        test = default;
        var close = token.AsSpan().IndexOf('}');
        if (close < 0)
        {
            return Invalid(context, display, token);
        }

        var namespaceName = token.Substring(2, close - 2);
        var local = token.Substring(close + 1);
        if (namespaceName.AsSpan().IndexOf('{') >= 0 || (local != "*" && !IsNcName(local)))
        {
            return Invalid(context, display, token);
        }

        test =
            local == "*"
                ? XsltWhitespaceTest.InNamespace(namespaceName)
                : XsltWhitespaceTest.Named(namespaceName, local);
        return true;
    }

    private static bool TryReadLocal(
        XsltCompileContext context,
        string display,
        string token,
        string local,
        string namespaceName,
        out XsltWhitespaceTest test
    )
    {
        test = default;
        if (!IsNcName(local))
        {
            return Invalid(context, display, token);
        }

        test = XsltWhitespaceTest.Named(namespaceName, local);
        return true;
    }

    private static bool IsNcName(string text) =>
        XsltElementReader.TryParseQName(text, out var prefix, out _) && prefix is null;

    private static bool Invalid(XsltCompileContext context, string display, string token)
    {
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The token '{token}' in the elements attribute of {display} is not a name test.",
            context.Element,
            InvalidValueConstraint
        );
        return false;
    }
}
