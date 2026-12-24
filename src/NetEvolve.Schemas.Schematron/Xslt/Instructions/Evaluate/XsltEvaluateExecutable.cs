namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:evaluate</c> with the switch on (issue #22): reads the expression text and its options in the focus of the instruction,
/// compiles the text through the binding with a restricted static context (cached, bounded), binds the parameters, and evaluates it
/// into the sink. Every failure is the dynamic error <c>XTDE3160</c> at the element.
/// </summary>
internal sealed class XsltEvaluateExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private const string Constraint = "XTDE3160";

    private readonly DynamicEvaluationSettings _settings;
    private readonly IQueryBinding _binding;
    private readonly QueryStaticScope _scope;
    private readonly QueryExpression _xpath;
    private readonly QueryExpression? _contextItem;
    private readonly QueryExpression? _namespaceContext;
    private readonly string? _declaredType;
    private readonly bool _trusted;
    private readonly int[] _parameterSlots;
    private readonly QueryExpression[] _parameterValues;
    private readonly string[] _variableNames;
    private readonly string _variableKey;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltEvaluateExecutable(
        DynamicEvaluationSettings settings,
        IQueryBinding binding,
        QueryStaticScope scope,
        QueryExpression xpath,
        QueryExpression? contextItem,
        QueryExpression? namespaceContext,
        string? declaredType,
        bool trusted,
        int[] parameterSlots,
        QueryExpression[] parameterValues,
        string[] variableNames,
        int id,
        DocumentLocation location
    )
    {
        _settings = settings;
        _binding = binding;
        _scope = scope;
        _xpath = xpath;
        _contextItem = contextItem;
        _namespaceContext = namespaceContext;
        _declaredType = declaredType;
        _trusted = trusted;
        _parameterSlots = parameterSlots;
        _parameterValues = parameterValues;
        _variableNames = variableNames;
        _location = location;
        SlotEnd = variableNames.Length;

        var key = new StringBuilder().Append(id).Append('\u0001').Append(declaredType).Append('\u0001');
        foreach (var slot in parameterSlots)
        {
            _ = key.Append(slot).Append('=').Append(variableNames[slot]).Append(';');
        }

        _variableKey = key.ToString();
        var read = new SlotSet().Add(xpath).Add(contextItem).Add(namespaceContext);
        foreach (var value in parameterValues)
        {
            _ = read.Add(value);
        }

        _slots = read.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (!TryReadText(frame, out var text) || text is null)
        {
            return QueryStatus.Problem;
        }

        if (text.Length > _settings.MaxExpressionLength)
        {
            return Fail(
                frame,
                $"The expression of xsl:evaluate has {text.Length} characters, more than the limit of {_settings.MaxExpressionLength}."
            );
        }

        var focus = default(QueryFocus);
        if (_contextItem is not null && !TryReadContextItem(frame, out focus))
        {
            return QueryStatus.Problem;
        }

        var namespaces = _scope.Namespaces;
        var namespaceKey = string.Empty;
        if (_namespaceContext is not null && !TryReadNamespaces(frame, out namespaces, out namespaceKey))
        {
            return QueryStatus.Problem;
        }

        var key = $"{_variableKey}\u0001{namespaceKey}\u0001{text}";
        var compiled = _settings.Cache.GetOrAdd(key, _ => Compile(text, namespaces));
        if (compiled.Expression is null)
        {
            return Fail(frame, compiled.Problem.Message);
        }

        for (var i = 0; i < _parameterSlots.Length; i++)
        {
            if (frame.Run.TryBindVariable(_parameterSlots[i], _parameterValues[i], frame.Focus) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        // An untrusted expression (the default under xslt4) is evaluated with every external resource denied, then the run is restored.
        var access = _trusted ? null : frame.Run as IExternalAccessRun;
        var before = access?.DeniesExternalResources ?? false;
        access?.DeniesExternalResources = true;

        try
        {
            return _declaredType is null
                ? frame.Run.TryEvaluate(compiled.Expression, focus, sink)
                : TryEvaluateTyped(frame, compiled.Expression, focus, sink);
        }
        finally
        {
            access?.DeniesExternalResources = before;
        }
    }

    // The attribute "as" holds one of the atomic types of the variable declarations: the result is exactly one item of that type.
    private QueryStatus TryEvaluateTyped(
        XsltFrame frame,
        QueryExpression expression,
        in QueryFocus focus,
        ISequenceSink sink
    )
    {
        using var items = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(expression, focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Count != 1 || items.Overflow || !Satisfies(items.Get(0).Kind, _declaredType!))
        {
            return Fail(
                frame,
                $"The result of the expression of xsl:evaluate does not match the type '{_declaredType}'."
            );
        }

        var item = items.Get(0);
        sink.Item(in item);
        return QueryStatus.Ok;
    }

    private static bool Satisfies(XdmItemKind kind, string type) =>
        type switch
        {
            "xs:boolean" => kind == XdmItemKind.Boolean,
            "xs:integer" => kind == XdmItemKind.XsInteger,
            "xs:double" => kind
                is XdmItemKind.XsDouble
                    or XdmItemKind.XsInteger
                    or XdmItemKind.XsDecimal
                    or XdmItemKind.XsFloat,
            _ => kind is XdmItemKind.XsString or XdmItemKind.AnyUri,
        };

    private DynamicCompilation Compile(string text, IReadOnlyList<SchematronNamespace> namespaces)
    {
        var scope = new QueryStaticScope(
            namespaces,
            _variableNames,
            _scope.BaseUri,
            _scope.Edition,
            defaultCollation: _scope.DefaultCollation,
            schemaRole: _scope.SchemaRole
        );
        return _binding.TryCompile(text, QueryExpressionKind.Value, scope, out var expression, out var found)
            ? new DynamicCompilation(expression, default)
            : new DynamicCompilation(null, found);
    }

    private bool TryReadText(XsltFrame frame, out string? text)
    {
        text = null;
        using var items = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_xpath, frame.Focus, items) == QueryStatus.Problem)
        {
            return false;
        }

        if (items.Count != 1 || items.Overflow)
        {
            _ = Fail(frame, "The xpath attribute of xsl:evaluate must evaluate to a single xs:string.");
            return false;
        }

        var item = items.Get(0);
        if (!item.TryGetString(out text))
        {
            _ = Fail(frame, "The xpath attribute of xsl:evaluate must evaluate to a single xs:string.");
            return false;
        }

        return true;
    }

    private bool TryReadContextItem(XsltFrame frame, out QueryFocus focus)
    {
        focus = default;
        using var items = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_contextItem!, frame.Focus, items) == QueryStatus.Problem)
        {
            return false;
        }

        if (items.Count != 1 || items.Overflow)
        {
            _ = Fail(frame, "The context-item attribute of xsl:evaluate must evaluate to exactly one item.");
            return false;
        }

        var item = items.Get(0);
        focus = QueryFocus.ForItem(in item, 1, 1);
        return true;
    }

    private bool TryReadNamespaces(XsltFrame frame, out IReadOnlyList<SchematronNamespace> namespaces, out string key)
    {
        namespaces = [];
        key = string.Empty;
        using var items = new ItemBuffer(2);
        if (frame.Run.TryEvaluate(_namespaceContext!, frame.Focus, items) == QueryStatus.Problem)
        {
            return false;
        }

        if (
            items.Count != 1
            || items.Overflow
            || !items.Get(0).TryGetNode(out var element)
            || element.Kind != XdmNodeKind.Element
        )
        {
            _ = Fail(frame, "The namespace-context attribute of xsl:evaluate must evaluate to a single element node.");
            return false;
        }

        var names = element.Tree!.Names;
        var list = new List<SchematronNamespace>();
        var text = new StringBuilder();
        for (var node = element.Node.FirstNamespace; !node.IsEmpty; node = node.NextNamespace)
        {
            var local = node.Name.Local;
            var prefix = local.IsEmpty ? string.Empty : names.GetString(local);
            if (prefix.Length == 0)
            {
                continue;
            }

            list.Add(new SchematronNamespace(_location, prefix, node.StringValue));
            _ = text.Append(prefix).Append('=').Append(node.StringValue).Append(';');
        }

        namespaces = list;
        key = text.ToString();
        return true;
    }

    private QueryStatus Fail(XsltFrame frame, string message) =>
        frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, message, _location, Constraint));
}
