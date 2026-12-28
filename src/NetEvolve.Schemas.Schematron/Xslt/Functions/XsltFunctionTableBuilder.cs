namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Collects the functions of one schema. Two functions with the same expanded name and arity at the same import precedence are the
/// static error XTSE0770; the one of the higher precedence wins, and one of a lower precedence is ignored (XSLT 2.0 section 10.3).
/// </summary>
internal sealed class XsltFunctionTableBuilder
{
    private readonly Dictionary<(string Owner, XPathQName Name), List<Entry>> _byName = [];
    private int _count;
    private int _slotEnd;

    /// <summary>Adds a function.</summary>
    /// <param name="function">The function.</param>
    /// <param name="precedence">The import precedence of its module; a higher number wins.</param>
    /// <param name="problem">The problem when the result is <see langword="false"/>: NES3200 with <c>XTSE0770</c>.</param>
    /// <returns><see langword="false"/> when a function of the same name, arity, and precedence is already added.</returns>
    internal bool TryAdd(XsltFunctionComponent function, int precedence, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(function);

        problem = default;
        if (!_byName.TryGetValue((function.Owner, function.Name), out var overloads))
        {
            overloads = [];
            _byName.Add((function.Owner, function.Name), overloads);
        }

        // The arity range of a function is MinArity to Arity (XSLT 4.0 draft, "Function Name and Arity"); without optional parameters it is one arity.
        // Every function of the name that overlaps is checked first, so a conflict is found whatever the order of the declarations.
        var overlapping = new List<int>();
        for (var i = 0; i < overloads.Count; i++)
        {
            if (Overlaps(overloads[i].Function, function))
            {
                overlapping.Add(i);
            }
        }

        var eclipsed = false;
        foreach (var i in overlapping)
        {
            var existing = overloads[i];
            if (existing.Precedence == precedence)
            {
                problem = new SchematronProblem(
                    SchematronDiagnosticCodes.LetDuplicate,
                    $"The function '{function.DisplayName}' with {Describe(function)} is declared more than once at the same import precedence; the other declaration is at line {existing.Function.Location.Line}.",
                    function.Location,
                    "XTSE0770"
                );
                return false;
            }
        }

        foreach (var i in overlapping)
        {
            // The declaration of the higher precedence has to include the whole range of the other one (XTSE0769); the other one is eclipsed.
            var existing = overloads[i];
            var higher = precedence > existing.Precedence ? function : existing.Function;
            var lower = precedence > existing.Precedence ? existing.Function : function;
            if (higher.MinArity > lower.MinArity || higher.Arity < lower.Arity)
            {
                problem = new SchematronProblem(
                    SchematronDiagnosticCodes.LetDuplicate,
                    $"The function '{function.DisplayName}' with {Describe(higher)} overrides the function with {Describe(lower)} only in part of its arity range.",
                    function.Location,
                    "XTSE0769"
                );
                return false;
            }

            eclipsed |= existing.Precedence > precedence;
        }

        if (eclipsed)
        {
            return true;
        }

        for (var k = overlapping.Count - 1; k >= 0; k--)
        {
            overloads.RemoveAt(overlapping[k]);
            _count--;
        }

        overloads.Add(new Entry(function, precedence));
        _count++;
        return true;
    }

    /// <summary>Keeps the slots below <paramref name="slotEnd"/> free for a body that is called but is no function of the table, the initial value of a record field.</summary>
    /// <param name="slotEnd">The first slot above the body.</param>
    internal void Reserve(int slotEnd) => _slotEnd = Math.Max(_slotEnd, slotEnd);

    /// <summary>Creates the table from a copy of the functions added so far.</summary>
    /// <returns>The table.</returns>
    internal XsltFunctionTable Build()
    {
        var byName = new Dictionary<(string Owner, XPathQName Name), XsltFunctionComponent[]>(_byName.Count);
        foreach (var pair in _byName)
        {
            var functions = new XsltFunctionComponent[pair.Value.Count];
            for (var i = 0; i < functions.Length; i++)
            {
                functions[i] = pair.Value[i].Function;
            }

            byName.Add(pair.Key, functions);
        }

        return new XsltFunctionTable(byName, _count, _slotEnd);
    }

    private static bool Overlaps(XsltFunctionComponent left, XsltFunctionComponent right) =>
        left.MinArity <= right.Arity && right.MinArity <= left.Arity;

    private static string Describe(XsltFunctionComponent function) =>
        function.MinArity == function.Arity
            ? $"{function.Arity} parameters"
            : $"{function.MinArity} to {function.Arity} parameters";

    private readonly struct Entry
    {
        internal Entry(XsltFunctionComponent function, int precedence)
        {
            Function = function;
            Precedence = precedence;
        }

        internal XsltFunctionComponent Function { get; }

        internal int Precedence { get; }
    }
}
