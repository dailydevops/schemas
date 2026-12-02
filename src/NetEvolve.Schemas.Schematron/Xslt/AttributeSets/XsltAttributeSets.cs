namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The attribute sets of one compile (XSLT 2.0 section 7.1, #34): the table of the declarations and the step that compiles an
/// attribute of a set. A use expands at compile time: for every name, in order, the sets that the declarations of the name use come
/// first (nested sets), then the <c>xsl:attribute</c> children of the declarations from the lowest import precedence to the highest.
/// The instruction runs the result before its own attributes and content, so a later attribute of one name replaces an earlier one.
/// </summary>
/// <remarks>
/// Limitation: the sets see the global variables and parameters only, as the stylesheet requires, because the compile hides the local
/// variables of the instruction that uses the set. Two sets that reach one another are XTSE0720 at every use and at each declaration.
/// </remarks>
internal sealed class XsltAttributeSets : IXsltAttributeSets
{
    private const string UnknownConstraint = "XTSE0710";
    private const string CircularConstraint = "XTSE0720";
    private const string UnboundPrefixConstraint = "XTSE0280";

    private readonly XsltAttributeSetTable _table;
    private readonly XsltAttributeCompiler? _compile;

    internal XsltAttributeSets(XsltAttributeSetTable table, XsltAttributeCompiler? compile)
    {
        ArgumentNullException.ThrowIfNull(table);

        _table = table;
        _compile = compile;
    }

    /// <summary>Gets the sets of a stylesheet without a declaration: every name is unknown.</summary>
    internal static XsltAttributeSets Empty { get; } = new(XsltAttributeSetTable.Create(XsltModuleSet.Empty), null);

    /// <inheritdoc />
    public bool TryCompile(
        XPathNode instruction,
        string useAttributeSets,
        List<string> names,
        IProblemSink problems,
        string? own,
        out XsltExecutable body
    )
    {
        ArgumentNullException.ThrowIfNull(useAttributeSets);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(problems);

        body = null!;
        var attributes = new List<(XPathNode Element, string? SystemId)>();
        var stack = new List<string>();
        if (own is not null)
        {
            stack.Add(own);
        }

        var ok = TryCollect(instruction, useAttributeSets, problems, stack, attributes);

        // The check of a declaration stops here: its attributes are compiled by the instructions that use it.
        var executables = new List<XsltExecutable>(attributes.Count);
        for (var i = 0; ok && own is null && i < attributes.Count; i++)
        {
            var (element, systemId) = attributes[i];
            if (!_compile!(element, systemId, names, problems, out var executable))
            {
                ok = false;
            }
            else if (executable is not null)
            {
                executables.Add(executable);

                // The locals of an attribute took slots above the visible names; the instruction must reserve them.
                if (executable is IXsltLocalSlots local)
                {
                    while (names.Count < local.SlotEnd)
                    {
                        names.Add(string.Empty);
                    }
                }
            }
        }

        if (ok)
        {
            body = new XsltBodyExecutable(executables.ToArray());
        }

        return ok;
    }

    private bool TryCollect(
        XPathNode instruction,
        string value,
        IProblemSink problems,
        List<string> stack,
        List<(XPathNode Element, string? SystemId)> attributes
    )
    {
        var ok = true;
        foreach (var token in value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!XsltAttributeSetTable.TryKey(instruction, token, out var key))
            {
                XsltProblems.Report(
                    problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The attribute set name '{token}' is not a QName or its prefix is not bound to a namespace.",
                    instruction,
                    UnboundPrefixConstraint
                );
                ok = false;
            }
            else if (stack.Contains(key))
            {
                XsltProblems.Report(
                    problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    $"The attribute set '{token}' uses itself, directly or through other attribute sets.",
                    instruction,
                    CircularConstraint
                );
                ok = false;
            }
            else if (!_table.TryGet(key, out var entries))
            {
                XsltProblems.Report(
                    problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The stylesheet declares no attribute set '{token}'.",
                    instruction,
                    UnknownConstraint
                );
                ok = false;
            }
            else
            {
                stack.Add(key);

                // Declaration by declaration: the used sets count as attributes at the beginning of the declaration that names them.
                foreach (var entry in entries)
                {
                    if (XsltElementReader.TryGetAttribute(entry.Element, "use-attribute-sets", out var nested))
                    {
                        ok &= TryCollect(entry.Element, nested, problems, stack, attributes);
                    }

                    for (var child = entry.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                    {
                        if (XsltElementReader.IsXslt(child, "attribute"))
                        {
                            attributes.Add((new XPathNode(child), entry.SystemId));
                        }
                    }
                }

                stack.RemoveAt(stack.Count - 1);
            }
        }

        return ok;
    }
}
