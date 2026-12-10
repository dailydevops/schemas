namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A run over <see cref="MiniQuery"/> with one table of slot values. It records the focus of every evaluation and the calls of the
/// function entry hooks, and calls stylesheet functions through the caller and the table of the fixture.
/// </summary>
internal sealed class MiniRun : IXsltFunctionRun, IParameterRun
{
    private readonly Dictionary<int, XdmSequence> _values = [];
    private SchematronProblem _problem;

    internal XsltFunctionTable? Table { get; set; }

    internal XsltFunctionCaller? Caller { get; set; }

    public object? FunctionCalls { get; set; }

    public NetEvolve.Schemas.XPath.Abstractions.IXPathKeyProvider? Keys { get; set; }
    public NetEvolve.Schemas.XPath.Abstractions.IXPathDecimalFormatProvider? DecimalFormats { get; set; }
    public bool XsltAssertions { get; set; }

    public System.Func<
        NetEvolve.Schemas.Xml.Model.XmlDocumentTree,
        NetEvolve.Schemas.Xml.Model.XmlDocumentTree
    >? DocumentFilter { get; set; }

    public System.Func<string>? DocumentScope { get; set; }

    /// <summary>Gets or sets the units that remain for <see cref="TryChargeWork"/>; <see langword="null"/> for no budget.</summary>
    internal long? Budget { get; set; }

    public bool TryChargeWork(long units)
    {
        if (Budget is not { } remaining)
        {
            return true;
        }

        Budget = remaining - units;
        return Budget >= 0;
    }

    internal List<QueryFocus> Focuses { get; } = [];

    internal List<string> Events { get; } = [];

    internal int Active { get; private set; }

    internal int Count(string eventName)
    {
        var count = 0;
        foreach (var recorded in Events)
        {
            if (string.Equals(recorded, eventName, System.StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    internal int MaxActive { get; private set; }

    public QueryStatus TryEvaluateBoolean(QueryExpression expression, in QueryFocus focus, out bool value)
    {
        value = false;
        Focuses.Add(focus);
        try
        {
            value = MiniQuery.Effective(((MiniExpression)expression).Node.Evaluate(this, in focus));
            return QueryStatus.Ok;
        }
        catch (MiniQuery.Failure failure)
        {
            _problem = failure.Problem;
            return QueryStatus.Problem;
        }
    }

    public QueryStatus TryEvaluate(QueryExpression expression, in QueryFocus focus, ISequenceSink sink)
    {
        Focuses.Add(focus);
        try
        {
            var value = ((MiniExpression)expression).Node.Evaluate(this, in focus);
            for (var i = 0; i < value.Count; i++)
            {
                var item = value[i];
                sink.Item(in item);
            }

            return QueryStatus.Ok;
        }
        catch (MiniQuery.Failure failure)
        {
            _problem = failure.Problem;
            return QueryStatus.Problem;
        }
    }

    public QueryStatus TryBindVariable(int slot, QueryExpression value, in QueryFocus focus)
    {
        Focuses.Add(focus);
        try
        {
            _values[slot] = ((MiniExpression)value).Node.Evaluate(this, in focus);
            Events.Add($"bind:{slot}");
            return QueryStatus.Ok;
        }
        catch (MiniQuery.Failure failure)
        {
            _problem = failure.Problem;
            return QueryStatus.Problem;
        }
    }

    public void BindVariable(int slot, string value) => _values[slot] = XdmSequence.Create(XdmItem.FromString(value));

    public SchematronProblem GetProblem() => _problem;

    public void FailWith(in SchematronProblem problem) => _problem = problem;

    public void SetValue(int slot, in XdmSequence value) => _values[slot] = value;

    // Only xs:string and xs:integer convert, which is all the tests of the let content need.
    public QueryStatus TryBindParameter(int slot, string value, string type, in DocumentLocation location)
    {
        if (type == "xs:string")
        {
            _values[slot] = XdmSequence.Create(XdmItem.FromString(value));
            return QueryStatus.Ok;
        }

        if (type == "xs:integer" && long.TryParse(value, out var integer))
        {
            _values[slot] = XdmSequence.Create(XdmItem.FromInteger(integer));
            return QueryStatus.Ok;
        }

        _problem = new SchematronProblem(SchematronDiagnosticCodes.LetType, "no conversion", location, "XTTE0590");
        return QueryStatus.Problem;
    }

    public QueryStatus TryBindConverted(
        int slot,
        in XdmSequence value,
        QueryExpression typeSource,
        string constraint,
        in DocumentLocation location
    )
    {
        _values[slot] = value;
        return QueryStatus.Ok;
    }

    public bool TryGetValue(int slot, out XdmSequence value) => _values.TryGetValue(slot, out value);

    public void ClearValue(int slot) => _ = _values.Remove(slot);

    public void EnterFunction()
    {
        Active++;
        MaxActive = Math.Max(MaxActive, Active);
        Events.Add("enter");
    }

    public void ExitFunction()
    {
        Active--;
        Events.Add("exit");
    }

    public void Dispose() { }

    internal XdmSequence CallFunction(string uri, string local, XdmSequence[] arguments)
    {
        if (
            Table is null
            || Caller is null
            || !Table.TryGet(new XPathQName(uri, local), arguments.Length, out var function)
        )
        {
            throw MiniQuery.Fail("XPST0017", $"No function {local}#{arguments.Length}.");
        }

        return Caller.TryCall(function, arguments, out var result) == QueryStatus.Ok
            ? result
            : throw new MiniQuery.Failure(Caller.GetProblem());
    }
}
