namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;

/// <summary>Short builders of the flow instructions; an attribute that is <see langword="null"/> is left out.</summary>
internal static class Fl
{
    private static XmlElem Build(string local, int line, (string Name, string? Value)[] attributes, object[] content)
    {
        var all = new List<object>();
        foreach (var (name, value) in attributes)
        {
            if (value is not null)
            {
                all.Add(A(name, value));
            }
        }

        all.AddRange(content);
        return X(local, line, [.. all]);
    }

    /// <summary>An <c>xsl:value-of</c>.</summary>
    internal static XmlElem ValueOf(string? select, string? separator, int line, params object[] content) =>
        Build("value-of", line, [("select", select), ("separator", separator)], content);

    /// <summary>An <c>xsl:text</c>; <paramref name="text"/> is its only child when given.</summary>
    internal static XmlElem Text(string? text, int line, string? disableOutputEscaping = null) =>
        Build("text", line, [("disable-output-escaping", disableOutputEscaping)], text is null ? [] : [text]);

    /// <summary>An <c>xsl:if</c>.</summary>
    internal static XmlElem If(string? test, int line, params object[] content) =>
        Build("if", line, [("test", test)], content);

    /// <summary>An <c>xsl:choose</c>.</summary>
    internal static XmlElem Choose(int line, params object[] content) => Build("choose", line, [], content);

    /// <summary>An <c>xsl:when</c>.</summary>
    internal static XmlElem When(string? test, int line, params object[] content) =>
        Build("when", line, [("test", test)], content);

    /// <summary>An <c>xsl:otherwise</c>.</summary>
    internal static XmlElem Otherwise(int line, params object[] content) => Build("otherwise", line, [], content);

    /// <summary>An <c>xsl:for-each</c>.</summary>
    internal static XmlElem ForEach(string? select, int line, params object[] content) =>
        Build("for-each", line, [("select", select)], content);

    /// <summary>An <c>xsl:perform-sort</c>.</summary>
    internal static XmlElem PerformSort(string? select, int line, params object[] content) =>
        Build("perform-sort", line, [("select", select)], content);

    /// <summary>An <c>xsl:fork</c>.</summary>
    internal static XmlElem Fork(int line, params object[] content) => Build("fork", line, [], content);

    /// <summary>An <c>xsl:try</c>; attributes are passed as content.</summary>
    internal static XmlElem Try(int line, params object[] content) => Build("try", line, [], content);

    /// <summary>An <c>xsl:catch</c>; attributes are passed as content.</summary>
    internal static XmlElem Catch(int line, params object[] content) => Build("catch", line, [], content);

    /// <summary>An <c>xsl:sort</c>.</summary>
    internal static XmlElem Sort(
        string? select,
        string? order,
        int line,
        string? stable = null,
        string? dataType = null,
        string? collation = null,
        string? lang = null,
        string? caseOrder = null,
        params object[] content
    ) =>
        Build(
            "sort",
            line,
            [
                ("select", select),
                ("order", order),
                ("stable", stable),
                ("data-type", dataType),
                ("collation", collation),
                ("lang", lang),
                ("case-order", caseOrder),
            ],
            content
        );

    /// <summary>An <c>xsl:message</c>.</summary>
    internal static XmlElem Message(string? select, string? terminate, int line, params object[] content) =>
        Build("message", line, [("select", select), ("terminate", terminate)], content);

    /// <summary>An <c>xsl:assert</c>.</summary>
    internal static XmlElem XslAssert(
        string? test,
        string? select,
        string? errorCode,
        int line,
        params object[] content
    ) => Build("assert", line, [("test", test), ("select", select), ("error-code", errorCode)], content);

    /// <summary>An <c>xsl:sequence</c> with a <see langword="select"/>.</summary>
    internal static XmlElem Seq(string select, int line) => Build("sequence", line, [("select", select)], []);

    /// <summary>An <c>xsl:variable</c> with a <see langword="select"/>.</summary>
    internal static XmlElem Var(string name, string select, int line) =>
        Build("variable", line, [("name", name), ("select", select)], []);

    /// <summary>An <c>xsl:map</c>.</summary>
    internal static XmlElem MapOf(int line, params object[] content) => Build("map", line, [], content);

    /// <summary>An <c>xsl:map-entry</c>.</summary>
    internal static XmlElem MapEntry(string? key, string? select, int line, params object[] content) =>
        Build("map-entry", line, [("key", key), ("select", select)], content);

    /// <summary>An <c>xsl:iterate</c>.</summary>
    internal static XmlElem Iterate(string? select, int line, params object[] content) =>
        Build("iterate", line, [("select", select)], content);

    /// <summary>An <c>xsl:param</c> of an <c>xsl:iterate</c>.</summary>
    internal static XmlElem IterParam(string name, string? select, int line) =>
        Build("param", line, [("name", name), ("select", select)], []);

    /// <summary>An <c>xsl:on-completion</c>.</summary>
    internal static XmlElem OnCompletion(string? select, int line, params object[] content) =>
        Build("on-completion", line, [("select", select)], content);

    /// <summary>An <c>xsl:break</c>.</summary>
    internal static XmlElem Break(string? select, int line, params object[] content) =>
        Build("break", line, [("select", select)], content);

    /// <summary>An <c>xsl:next-iteration</c>.</summary>
    internal static XmlElem NextIteration(int line, params object[] content) =>
        Build("next-iteration", line, [], content);

    /// <summary>An <c>xsl:param</c> of an <c>xsl:iterate</c> with an <see langword="as"/> attribute and content.</summary>
    internal static XmlElem IterParamTyped(
        string name,
        string? select,
        string? type,
        int line,
        params object[] content
    ) => Build("param", line, [("name", name), ("select", select), ("as", type)], content);

    /// <summary>An <c>xsl:with-param</c> with content.</summary>
    internal static XmlElem WithParamContent(string name, string? select, int line, params object[] content) =>
        Build("with-param", line, [("name", name), ("select", select)], content);

    /// <summary>An <c>xsl:with-param</c>.</summary>
    internal static XmlElem WithParam(string name, string? select, int line) =>
        Build("with-param", line, [("name", name), ("select", select)], []);
}
