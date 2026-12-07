namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dynamic;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Dynamic module (<c>http://exslt.org/dynamic</c>): <c>evaluate</c>, <c>map</c>, <c>sum</c>, <c>min</c>,
/// <c>max</c>, and <c>closure</c>.
/// </summary>
/// <remarks>
/// The functions reuse the machinery of <c>xsl:evaluate</c> (issue #22): the same opt-in switch
/// (<see cref="SchematronCompileOptions.AllowDynamicEvaluation"/>), the same length limit, and the same bounded compile cache. With the
/// switch off every call is the evaluation error "dynamic evaluation is disabled". The text compiles with the namespace declarations
/// of the schema and no variables, so a variable reference inside the text is a compile error. <c>dyn:evaluate</c> runs in the focus of
/// the call, the other functions run the text once per node of their first argument with that node as the focus. <c>dyn:sum</c>,
/// <c>dyn:min</c>, and <c>dyn:max</c> convert the first item of each result to a number (an empty result and a text that is not a
/// number give NaN); <c>dyn:min</c> and <c>dyn:max</c> are NaN for an empty node set and when any value is NaN. <c>dyn:closure</c>
/// applies the text to the nodes and then to the nodes it found, until no new node appears; the initial nodes are part of the
/// result only when the text leads back to them. Results of <c>dyn:map</c> and <c>dyn:closure</c> are bounded
/// (<see cref="MaxItems"/>).
/// </remarks>
internal sealed class ExsltDynamicFunction : XPathFunction
{
    /// <summary>The most items that one call collects.</summary>
    internal const int MaxItems = 65_536;

    private const string Constraint = "XTDE3160";

    private static readonly XPathParameterType Text = new(XPathItemType.String, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Nodes = new(XPathItemType.Node, Occurrence.ZeroOrMore);

    private readonly string _kind;

    private ExsltDynamicFunction(string name, XPathParameterType[] parameters)
        : base(ExsltDynamic.Name(name), parameters.Length, parameters.Length, parameters) => _kind = name;

    internal static ExsltDynamicFunction[] Create() =>
        [
            new("evaluate", [Text]),
            new("map", [Nodes, Text]),
            new("sum", [Nodes, Text]),
            new("min", [Nodes, Text]),
            new("max", [Nodes, Text]),
            new("closure", [Nodes, Text]),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var context = invocation.Context;
        DynamicFunctionHost? dynamic = null;
        IXsltFunctionRun? host = null;
        switch (context.Host.HostState)
        {
            case XsltFunctionHost { Dynamic: { } found } functions:
                dynamic = found;
                host = functions.Run;
                break;
            case DynamicRunHost runHost:
                dynamic = runHost.Dynamic;
                host = runHost.Run;
                break;
        }

        if (dynamic is null || host is null)
        {
            return Fail(ref invocation, null, "The dynamic functions are not available in this run.");
        }

        if (dynamic.Settings is not { } settings)
        {
            return Fail(
                ref invocation,
                host,
                $"The function 'dyn:{_kind}' needs dynamic evaluation, and dynamic evaluation is disabled."
            );
        }

        var arguments = invocation.Arguments;
        _ = arguments[arguments.Length - 1][0].TryGetString(out var text);
        if (text!.Length > settings.MaxExpressionLength)
        {
            return Fail(
                ref invocation,
                host,
                $"The expression of 'dyn:{_kind}' has {text.Length} characters, more than the limit of {settings.MaxExpressionLength}."
            );
        }

        var compiled = dynamic.Compile(text);
        if (compiled.Expression is null)
        {
            return Fail(ref invocation, host, compiled.Problem.Message);
        }

        var expression = compiled.Expression;
        using var buffer = new ItemBuffer(MaxItems);
        if (_kind == "evaluate")
        {
            var focus = context.ContextItem is { } item
                ? QueryFocus.ForItem(in item, context.Position, context.Size)
                : default;
            if (host.TryEvaluate(expression, in focus, buffer) == QueryStatus.Problem)
            {
                return Propagate(ref invocation, host);
            }

            return Finish(ref invocation, host, buffer, buffer.ToSequence());
        }

        var nodes = new List<XdmItem>(arguments[0].Count);
        for (var i = 0; i < arguments[0].Count; i++)
        {
            nodes.Add(arguments[0][i]);
        }

        return _kind == "closure"
            ? Closure(ref invocation, host, expression, nodes)
            : PerNode(ref invocation, host, expression, nodes, buffer);
    }

    private XPathEvaluationStatus PerNode(
        ref XPathFunctionCall invocation,
        IXsltFunctionRun host,
        QueryExpression expression,
        List<XdmItem> nodes,
        ItemBuffer buffer
    )
    {
        var numbers = new List<double>(nodes.Count);
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var focus = QueryFocus.ForItem(in node, i + 1, nodes.Count);
            if (_kind == "map")
            {
                if (host.TryEvaluate(expression, in focus, buffer) == QueryStatus.Problem)
                {
                    return Propagate(ref invocation, host);
                }

                continue;
            }

            using var single = new ItemBuffer(MaxItems);
            if (host.TryEvaluate(expression, in focus, single) == QueryStatus.Problem)
            {
                return Propagate(ref invocation, host);
            }

            numbers.Add(single.Count == 0 ? double.NaN : ToNumber(single.Get(0)));
        }

        if (_kind == "map")
        {
            return Finish(ref invocation, host, buffer, buffer.ToSequence());
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromDouble(Aggregate(numbers)));
        return XPathEvaluationStatus.Ok;
    }

    private double Aggregate(List<double> numbers)
    {
        if (_kind == "sum")
        {
            var sum = 0d;
            foreach (var number in numbers)
            {
                sum += number;
            }

            return sum;
        }

        if (numbers.Count == 0)
        {
            return double.NaN;
        }

        var result = numbers[0];
        foreach (var number in numbers)
        {
            if (double.IsNaN(number))
            {
                return double.NaN;
            }

            result = _kind == "min" ? Math.Min(result, number) : Math.Max(result, number);
        }

        return result;
    }

    private static XPathEvaluationStatus Closure(
        ref XPathFunctionCall invocation,
        IXsltFunctionRun host,
        QueryExpression expression,
        List<XdmItem> start
    )
    {
        var found = new List<XPathNode>();
        var seen = new HashSet<XPathNode>();
        var frontier = start;
        while (frontier.Count > 0)
        {
            var next = new List<XdmItem>();
            for (var i = 0; i < frontier.Count; i++)
            {
                var node = frontier[i];
                var focus = QueryFocus.ForItem(in node, i + 1, frontier.Count);
                using var buffer = new ItemBuffer(MaxItems);
                if (host.TryEvaluate(expression, in focus, buffer) == QueryStatus.Problem)
                {
                    return Propagate(ref invocation, host);
                }

                if (buffer.Overflow)
                {
                    return Fail(ref invocation, host, $"The closure of 'dyn:closure' has more than {MaxItems} nodes.");
                }

                for (var j = 0; j < buffer.Count; j++)
                {
                    var item = buffer.Get(j);
                    if (!item.TryGetNode(out var result))
                    {
                        return Fail(ref invocation, host, "The expression of 'dyn:closure' must select nodes only.");
                    }

                    if (seen.Add(result))
                    {
                        found.Add(result);
                        next.Add(item);
                        if (found.Count > MaxItems)
                        {
                            return Fail(
                                ref invocation,
                                host,
                                $"The closure of 'dyn:closure' has more than {MaxItems} nodes."
                            );
                        }
                    }
                }
            }

            frontier = next;
        }

        found.Sort((x, y) => x.CompareDocumentOrder(in y));
        var items = new XdmItem[found.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromNode(found[i]);
        }

        invocation.Result = XdmSequence.Create(items);
        return XPathEvaluationStatus.Ok;
    }

    private XPathEvaluationStatus Finish(
        ref XPathFunctionCall invocation,
        IXsltFunctionRun host,
        ItemBuffer buffer,
        XdmSequence result
    )
    {
        if (buffer.Overflow)
        {
            return Fail(ref invocation, host, $"The result of 'dyn:{_kind}' has more than {MaxItems} items.");
        }

        invocation.Result = result;
        return XPathEvaluationStatus.Ok;
    }

    private static double ToNumber(XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            return Parse(node.StringValue());
        }

        if (item.TryGetBoolean(out var flag))
        {
            return flag ? 1 : 0;
        }

        if (item.TryGetInteger(out var integer))
        {
            return integer;
        }

        if (item.TryGetDouble(out var number))
        {
            return number;
        }

        if (item.TryGetDecimal(out var dec))
        {
            return Parse(dec.ToString());
        }

        return item.TryGetString(out var text) ? Parse(text!) : double.NaN;
    }

    private static double Parse(string text) =>
        double.TryParse(
            text.Trim(),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var value
        )
            ? value
            : double.NaN;

    // The nested evaluation recorded its problem in the run; the call fails with it and the outer evaluation keeps it.
    private static XPathEvaluationStatus Propagate(ref XPathFunctionCall invocation, IXsltFunctionRun host)
    {
        var problem = host.GetProblem();
        host.FailWith(in problem);
        invocation.Diagnostic = new XPathDiagnostic(
            new XPathErrorCode("FOER0000"),
            XPathErrorKind.Dynamic,
            problem.Message,
            -1,
            0
        );
        return XPathEvaluationStatus.Error;
    }

    private static XPathEvaluationStatus Fail(ref XPathFunctionCall invocation, IXsltFunctionRun? host, string message)
    {
        host?.FailWith(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, message, default, Constraint));
        invocation.Diagnostic = new XPathDiagnostic(
            new XPathErrorCode("FOER0000"),
            XPathErrorKind.Dynamic,
            message,
            -1,
            0
        );
        return XPathEvaluationStatus.Error;
    }
}
