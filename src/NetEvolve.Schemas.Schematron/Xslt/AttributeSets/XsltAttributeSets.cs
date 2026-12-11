namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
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

    // The recursion depth is the length of a chain of use-attribute-sets, which is capped so that a long chain ends with a limit
    // problem and not with a stack overflow.
    private const int MaxChainDepth = 256;

    private readonly XsltAttributeSetTable _table;
    private readonly XsltAttributeCompiler? _compile;

    // The expansion of a set, once computed without a problem: the attributes in application order, an element only at its last
    // application, because a later application of the same element replaces the earlier one. The table does not change, so the
    // expansion holds for every use of the set.
    private readonly Dictionary<string, List<(XPathNode Element, string? SystemId, string Owner)>> _expansions = new(
        StringComparer.Ordinal
    );

    /// <summary>Gets or sets the owner of the package whose declaration compiles, empty for the stylesheet: the sets are looked up under it.</summary>
    internal string Owner { get; set; } = string.Empty;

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
        var attributes = new List<(XPathNode Element, string? SystemId, string Owner)>();
        var active = new HashSet<string>(StringComparer.Ordinal);
        if (own is not null)
        {
            _ = active.Add(XsltAttributeSetTable.OwnerKey(Owner, own));
        }

        // The sets that failed in this call: a diamond reaches one failing set on many paths, and each would walk it again.
        var failed = new HashSet<string>(StringComparer.Ordinal);
        var ok = TryCollect(instruction, useAttributeSets, Owner, problems, active, failed, attributes);
        Deduplicate(attributes);

        // The check of a declaration stops here: its attributes are compiled by the instructions that use it.
        var executables = new List<XsltExecutable>(attributes.Count);
        for (var i = 0; ok && own is null && i < attributes.Count; i++)
        {
            var (element, systemId, owner) = attributes[i];
            if (!_compile!(element, systemId, owner, names, problems, out var executable))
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
        string owner,
        IProblemSink problems,
        HashSet<string> active,
        HashSet<string> failed,
        List<(XPathNode Element, string? SystemId, string Owner)> attributes
    )
    {
        var ok = true;
        foreach (var token in value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var resolved = XsltAttributeSetTable.TryKey(instruction, token, out var key);
            key =
                resolved && TryOriginalOf(instruction, key, owner, out var original)
                    ? original
                    : _table.Resolve(owner, key);
            if (!resolved)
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
            else if (active.Contains(key))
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
            else if (_expansions.TryGetValue(key, out var known))
            {
                attributes.AddRange(known);
            }
            else if (failed.Contains(key))
            {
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
            else if (active.Count > MaxChainDepth)
            {
                XsltProblems.Report(
                    problems,
                    CoreDiagnosticCodes.DepthLimitExceeded,
                    $"The attribute sets used through '{token}' are nested deeper than {MaxChainDepth} sets.",
                    instruction
                );
                _ = failed.Add(key);
                ok = false;
            }
            else
            {
                ok &= TryExpand(key, entries, problems, active, failed, attributes);
            }
        }

        return ok;
    }

    // xsl:original in the use-attribute-sets of an overriding set, or of any element inside it, is the overridden set, which the linker moved
    // under the owner of the originals of the package (XSLT 3.0 3.5.3.4, #2344). Anywhere else the name stays unknown.
    private static bool TryOriginalOf(XPathNode instruction, string key, string owner, out string original)
    {
        original = string.Empty;
        if (key != VariableKey.Of(XsltInstructionRegistry.Namespace, "original"))
        {
            return false;
        }

        for (var node = instruction.Node; !node.IsEmpty; node = node.Parent)
        {
            if (
                XsltElementReader.IsXslt(node, "attribute-set")
                && XsltElementReader.IsXslt(node.Parent, "override")
                && XsltElementReader.TryGetAttribute(new XPathNode(node), "name", out var name)
                && XsltAttributeSetTable.TryKey(new XPathNode(node), name, out var set)
            )
            {
                original = XsltAttributeSetTable.OwnerKey(
                    XsltPackageViews.OriginalOf(XsltPackageViews.PackageOf(owner)),
                    set
                );
                return true;
            }
        }

        return false;
    }

    private bool TryExpand(
        string key,
        IReadOnlyList<XsltAttributeSetTable.Entry> entries,
        IProblemSink problems,
        HashSet<string> active,
        HashSet<string> failed,
        List<(XPathNode Element, string? SystemId, string Owner)> attributes
    )
    {
        var expansion = new List<(XPathNode Element, string? SystemId, string Owner)>();
        _ = active.Add(key);
        var ok = true;

        // Declaration by declaration: the used sets count as attributes at the beginning of the declaration that names them.
        foreach (var entry in entries)
        {
            if (XsltElementReader.TryGetAttribute(entry.Element, "use-attribute-sets", out var nested))
            {
                ok &= TryCollect(entry.Element, nested, entry.Owner, problems, active, failed, expansion);
            }

            for (var child = entry.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (XsltElementReader.IsXslt(child, "attribute"))
                {
                    expansion.Add((new XPathNode(child), entry.SystemId, entry.Owner));
                }
            }
        }

        _ = active.Remove(key);
        if (!ok)
        {
            _ = failed.Add(key);
            return false;
        }

        Deduplicate(expansion);
        _expansions[key] = expansion;
        attributes.AddRange(expansion);
        return true;
    }

    // An xsl:attribute that is applied again later replaces its earlier application, so only the last one of an element stays: the
    // result of the later application is the same, and a diamond of sets no longer grows with the number of its paths.
    private static void Deduplicate(List<(XPathNode Element, string? SystemId, string Owner)> attributes)
    {
        var seen = new HashSet<XPathNode>();
        var write = attributes.Count;
        for (var read = attributes.Count - 1; read >= 0; read--)
        {
            if (seen.Add(attributes[read].Element))
            {
                attributes[--write] = attributes[read];
            }
        }

        attributes.RemoveRange(0, write);
    }
}
