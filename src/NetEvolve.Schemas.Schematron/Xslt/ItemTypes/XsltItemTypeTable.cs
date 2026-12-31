namespace NetEvolve.Schemas.Schematron.Xslt.ItemTypes;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.RecordTypes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The named item types of a stylesheet (XSLT 4.0 draft, "Named Item Types"): of several declarations for one name the one of the highest
/// import precedence is in effect, and two at that precedence are the error XTSE4030. A name that refers to itself, directly or
/// through other names, is the error XTSE4035. The table is the <c>in-scope named item types</c> of every static context of the build: of the
/// expressions through the binding, and of the <see langword="as"/> attributes through <see cref="XsltElementReader.StaticContext(XPathNode)"/>.
/// </summary>
internal sealed class XsltItemTypeTable : IXPathNamedItemTypes, IXPathLabeledRecordTypes
{
    // The as of a declaration is parsed from the element alone, without a binding, so the table is kept per module tree (as the schema
    // types of xsl:import-schema are). ponytail: keyed by the tree; a tree that two concurrent builds share sees the last registration.
    private static readonly ConditionalWeakTable<object, XsltItemTypeTable> Tables = new();

    private readonly Dictionary<XPathQName, XsltItemTypeDeclaration> _byName;
    private readonly Dictionary<XPathNode, XsltRecordInfo> _records;
    private readonly Dictionary<XPathQName, LabeledRecordType> _recordTypes;

    private XsltItemTypeTable(
        Dictionary<XPathQName, XsltItemTypeDeclaration> byName,
        Dictionary<XPathNode, XsltRecordInfo> records,
        Dictionary<XPathQName, LabeledRecordType> recordTypes,
        HashSet<XPathNode> excludedFields
    )
    {
        _byName = byName;
        _records = records;
        _recordTypes = recordTypes;
        ExcludedFields = excludedFields;
    }

    /// <summary>Gets the <c>xsl:field</c> elements whose <c>use-when</c> is false; they are not part of their record type.</summary>
    internal HashSet<XPathNode> ExcludedFields { get; }

    /// <inheritdoc />
    public bool TryGet(XPathQName name, out LabeledRecordType type) => _recordTypes.TryGetValue(name, out type!);

    /// <summary>Gets the merged fields and constraints of a record type declaration, including the fields of its base record type.</summary>
    /// <param name="element">The <c>xsl:record-type</c> element.</param>
    /// <param name="record">The merged record when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the declaration is in the table and valid.</returns>
    internal bool TryGetRecord(XPathNode element, out XsltRecordInfo record)
    {
        if (_records.TryGetValue(element, out var found))
        {
            record = found;
            return true;
        }

        record = null!;
        return false;
    }

    /// <summary>Gets the named item types of the build that the module of an element belongs to.</summary>
    /// <param name="element">The element of a stylesheet module.</param>
    /// <returns>The table, or <see langword="null"/> when the build declared no named item type.</returns>
    internal static XsltItemTypeTable? Of(XPathNode element) =>
        element.Tree is { } tree && Tables.TryGetValue(tree, out var table) ? table : null;

    /// <summary>Reads the declarations of the linked modules and registers the table.</summary>
    /// <param name="modules">The linked modules whose <c>use-when</c> conditions are applied.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="table">The table, or <see langword="null"/> when no module declares a named item type.</param>
    /// <returns><see langword="true"/> when no name is declared twice at one precedence and none is recursive.</returns>
    internal static bool TryBuild(XsltModuleSet modules, IProblemSink problems, out XsltItemTypeTable? table)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(problems);

        table = null;
        var all = new List<(XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)>();
        var seen = new HashSet<(XPathNode, int)>();
        foreach (var placement in modules.Declarations)
        {
            if (!seen.Add((placement.Element, placement.Precedence)))
            {
                continue;
            }

            if (
                IsDeclaration(placement.Element, "item-type")
                && XsltItemTypeInstruction.TryRead(placement.Element, out var declaration, out _)
            )
            {
                all.Add((placement, declaration));
            }
            else if (
                IsDeclaration(placement.Element, "record-type")
                && XsltRecordTypeInstruction.TryRead(placement.Element, modules.ExcludedFields, out var record, out _)
            )
            {
                all.Add((placement, new XsltItemTypeDeclaration(record)));
            }
        }

        if (all.Count == 0)
        {
            return true;
        }

        var ok = true;
        var winners =
            new Dictionary<XPathQName, (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)>();
        foreach (var entry in all)
        {
            var name = entry.Declaration.Name;
            if (!winners.TryGetValue(name, out var known) || entry.Placement.Precedence > known.Placement.Precedence)
            {
                winners[name] = entry;
            }
        }

        foreach (var entry in all)
        {
            var winner = winners[entry.Declaration.Name];
            if (
                entry.Placement.Precedence == winner.Placement.Precedence
                && !entry.Placement.Element.Equals(winner.Placement.Element)
                && IsFirstOfLoser(all, entry, winner)
            )
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The item type '{entry.Declaration.Name}' has two declarations of the same import precedence (XTSE4030).",
                        XsltElementResolver.LocationOf(entry.Placement.Element, entry.Placement.SystemId),
                        "XTSE4030"
                    )
                );
                ok = false;
            }
        }

        var records = new Dictionary<XPathNode, XsltRecordInfo>();
        var recordsOk = XsltRecordResolver.TryResolve(winners, records, problems);
        ok &= recordsOk;
        var byName = new Dictionary<XPathQName, XsltItemTypeDeclaration>();
        var recordTypes = new Dictionary<XPathQName, LabeledRecordType>();
        foreach (var pair in winners)
        {
            // A record type is a nominal type of its own, never a named item type; one that failed to resolve is reported and left out.
            if (pair.Value.Declaration.Record is null)
            {
                byName.Add(pair.Key, pair.Value.Declaration);
            }
            else if (records.TryGetValue(pair.Value.Placement.Element, out var info))
            {
                recordTypes.Add(pair.Key, info.Type);
            }
        }

        var built = new XsltItemTypeTable(byName, records, recordTypes, modules.ExcludedFields);
        if (!CheckCycles(winners, problems))
        {
            // A name that refers to itself would send every sequence type that mentions it into the matcher without end.
            return false;
        }

        table = built;
        foreach (var placement in modules.Declarations)
        {
            if (placement.Element.Tree is { } tree)
            {
                _ = Tables.Remove(tree);
                Tables.Add(tree, table);
            }
        }

        // The expressions of the record types see the names of the stylesheet, so they compile once the table is in place.
        return XsltRecordResolver.Check(records, problems) && ok;
    }

    /// <inheritdoc />
    public bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration)
    {
        if (_byName.TryGetValue(name, out var found))
        {
            itemType = found.ItemType;
            // The names inside the item type bind where the declaration stands, and its own references resolve through the same table.
            declaration = XsltElementReader
                .StaticContext(found.Element)
                .ToBuilder()
                .WithVersion(XPathVersion.V40)
                .Build();
            return true;
        }

        itemType = null!;
        declaration = null!;
        return false;
    }

    // The first of the declarations that lose against the winner reports, so a third declaration does not repeat the message.
    private static bool IsFirstOfLoser(
        List<(XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)> all,
        (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration) entry,
        (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration) winner
    )
    {
        foreach (var (placement, declaration) in all)
        {
            if (
                declaration.Name.Equals(entry.Declaration.Name)
                && placement.Precedence == winner.Placement.Precedence
                && !placement.Element.Equals(winner.Placement.Element)
            )
            {
                return placement.Element.Equals(entry.Placement.Element);
            }
        }

        return true;
    }

    // XTSE4035: depth first over the names that the item types mention; a name reached again while it is open is a cycle.
    private static bool CheckCycles(
        Dictionary<XPathQName, (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)> winners,
        IProblemSink problems
    )
    {
        var state = new Dictionary<XPathQName, bool>();
        var ok = true;
        foreach (var pair in winners)
        {
            ok &= Visit(pair.Key, winners, state, problems);
        }

        return ok;
    }

    private static bool Visit(
        XPathQName name,
        Dictionary<XPathQName, (XsltModuleDeclaration Placement, XsltItemTypeDeclaration Declaration)> winners,
        Dictionary<XPathQName, bool> state,
        IProblemSink problems
    )
    {
        if (state.TryGetValue(name, out var done))
        {
            if (done)
            {
                return true;
            }

            var (placement, _) = winners[name];
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The item type '{name}' refers to itself, directly or through other named item types (XTSE4035).",
                    XsltElementResolver.LocationOf(placement.Element, placement.SystemId),
                    "XTSE4035"
                )
            );
            return false;
        }

        state[name] = false;
        var ok = true;
        var (_, declaration) = winners[name];
        if (declaration.ItemType is null)
        {
            state[name] = true;
            return true;
        }

        var context = XsltElementReader.StaticContext(declaration.Element);
        var references = new List<XPathQName>();
        Collect(declaration.ItemType, context, references);
        foreach (var reference in references)
        {
            if (winners.ContainsKey(reference))
            {
                ok &= Visit(reference, winners, state, problems);
                if (!ok)
                {
                    break;
                }
            }
        }

        state[name] = true;
        return ok;
    }

    private static void Collect(ItemType item, XPathStaticContext context, List<XPathQName> references)
    {
        switch (item)
        {
            case AtomicType atomic:
                if (atomic.Name.NamespaceUri is { } uri)
                {
                    references.Add(new XPathQName(uri, atomic.Name.LocalName));
                }
                else if (atomic.Name.Prefix is null)
                {
                    references.Add(
                        new XPathQName(
                            context.AnyElementNamespace
                                ? "http://www.w3.org/2001/XMLSchema"
                                : context.DefaultElementNamespace ?? string.Empty,
                            atomic.Name.LocalName
                        )
                    );
                }
                else if (context.TryResolveNamespace(atomic.Name.Prefix, out var resolved))
                {
                    references.Add(new XPathQName(resolved!, atomic.Name.LocalName));
                }

                break;
            case ParenthesizedItemType parenthesized:
                Collect(parenthesized.Inner, context, references);
                break;
            case ChoiceItemType choice:
                foreach (var alternative in choice.Alternatives)
                {
                    Collect(alternative, context, references);
                }

                break;
            case TypedMapTest map:
                Collect(map.KeyType, context, references);
                CollectSequence(map.ValueType, context, references);
                break;
            case TypedArrayTest array:
                CollectSequence(array.MemberType, context, references);
                break;
            case TypedFunctionTest function:
                foreach (var parameter in function.ParameterTypes)
                {
                    CollectSequence(parameter, context, references);
                }

                CollectSequence(function.ReturnType, context, references);
                break;
            case TypedRecordTest record:
                foreach (var field in record.Fields)
                {
                    if (field.Type is { } fieldType)
                    {
                        CollectSequence(fieldType, context, references);
                    }
                }

                break;
            default:
                break;
        }
    }

    private static void CollectSequence(SequenceType type, XPathStaticContext context, List<XPathQName> references)
    {
        if (type.ItemType is { } item)
        {
            Collect(item, context, references);
        }
    }

    private static bool IsDeclaration(XPathNode element, string local)
    {
        if (element.Tree is not { } tree)
        {
            return false;
        }

        var names = tree.Names;
        var name = element.Node.Name;
        return !name.NamespaceUri.IsEmpty
            && string.Equals(
                names.GetString(name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            )
            && string.Equals(names.GetString(name.Local), local, StringComparison.Ordinal);
    }
}
