namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Loading.XInclude;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Parsing.Core;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The state of one resolution. Phase one discovers the documents in a worklist, one entry per reference and without recursion,
/// so the nesting of includes costs no stack however deep a chain is (decision OQ-5, condition 2); phase two rebuilds the models
/// from the last discovered document to the first, so every document is rebuilt after the documents it references.
/// </summary>
internal sealed partial class ResolveRun : IProblemSink
{
    private readonly SchematronSchema _schema;
    private readonly IModuleLoader _loader;
    private readonly IProblemSink _problems;
    private readonly SchematronEdition _edition;
    private readonly bool _xsltBinding;
    private readonly List<InclusionModule> _modules = [];
    private readonly Dictionary<SchematronNode, InclusionModule> _children = [];
    private readonly CancellationToken _cancellationToken;
    private bool _failed;
    private bool _limitReported;
    private bool _hasTopLevelExtends;

    internal ResolveRun(
        SchematronSchema schema,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken = default
    )
    {
        _cancellationToken = cancellationToken;
        _schema = schema;
        _loader = loader;
        _problems = problems;
        _edition = schema.Edition;
        _xsltBinding = CoreParseRun.IsXsltBinding(schema.QueryBinding);
    }

    internal SchematronSchema? Run()
    {
        _modules.Add(new InclusionModule(_schema, _schema.Location.Source, -1));
        for (var i = 0; i < _modules.Count; i++)
        {
            Scan(i);
        }

        if (_failed)
        {
            return null;
        }

        for (var i = _modules.Count - 1; i >= 0; i--)
        {
            _modules[i].Resolved = Rebuild(_modules[i]);
        }

        if (_hasTopLevelExtends)
        {
            CheckDuplicateIds((SchematronSchema)_modules[0].Resolved!);
        }

        return _failed ? null : (SchematronSchema?)_modules[0].Resolved;
    }

    /// <summary>Counts the problem and passes it on; the limit is reported once, because every reference behind it fails the same way.</summary>
    public void Add(in SchematronProblem problem)
    {
        _failed = true;
        if (problem.Code == CoreDiagnosticCodes.ExternalResourceLimitExceeded)
        {
            if (_limitReported)
            {
                return;
            }

            _limitReported = true;
        }

        _problems.Add(in problem);
    }

    private void Report(DiagnosticCode code, string message, DocumentLocation location)
    {
        var problem = new SchematronProblem(code, message, location);
        Add(in problem);
    }

    // Phase one.

    private void Scan(int index)
    {
        switch (_modules[index].Model)
        {
            case SchematronContainer container:
                foreach (var include in container.Includes)
                {
                    _hasTopLevelExtends |= include.FromExtends;
                    Load(
                        index,
                        include,
                        include.Href,
                        ModuleKind.SchematronInclude,
                        container is SchematronSchema ? FragmentTarget.Container : FragmentTarget.LibraryContainer
                    );
                }

                ScanDiagnostics(index, container.Diagnostics);
                if (container is SchematronSchema schema)
                {
                    foreach (var phase in schema.Phases)
                    {
                        ScanPhase(index, phase);
                    }
                }

                foreach (var rules in container.Rules)
                {
                    ScanRules(index, rules.Rules);
                }

                foreach (var pattern in container.Patterns)
                {
                    ScanPattern(index, pattern);
                }

                break;
            case SchematronPhase phase:
                ScanPhase(index, phase);
                break;
            case SchematronDiagnostics diagnostics:
                ScanDiagnostics(index, diagnostics);
                break;
            case SchematronRules rules:
                ScanRules(index, rules.Rules);
                break;
            case SchematronPatternBase pattern:
                ScanPattern(index, pattern);
                break;
            case SchematronRule rule:
                ScanRule(index, rule);
                break;
            default:
                break;
        }
    }

    private void ScanPhase(int index, SchematronPhase phase)
    {
        foreach (var include in phase.Includes)
        {
            Load(index, include, include.Href, ModuleKind.SchematronInclude, FragmentTarget.Phase);
        }
    }

    private void ScanDiagnostics(int index, SchematronDiagnostics? diagnostics)
    {
        if (diagnostics is null)
        {
            return;
        }

        foreach (var include in diagnostics.Includes)
        {
            Load(index, include, include.Href, ModuleKind.SchematronInclude, FragmentTarget.Diagnostics);
        }
    }

    private void ScanPattern(int index, SchematronPatternBase pattern)
    {
        foreach (var include in pattern.Includes)
        {
            Load(index, include, include.Href, ModuleKind.SchematronInclude, FragmentTarget.Pattern);
        }

        ScanRules(index, pattern.Rules);
    }

    private void ScanRules(int index, IReadOnlyList<SchematronRule> rules)
    {
        foreach (var rule in rules)
        {
            ScanRule(index, rule);
        }
    }

    private void ScanRule(int index, SchematronRule rule)
    {
        foreach (var item in rule.Items)
        {
            if (item is SchematronInclude include)
            {
                Load(index, include, include.Href, ModuleKind.SchematronInclude, FragmentTarget.Rule);
            }
            else if (item is SchematronExtends { Href: { } href } extends)
            {
                Load(index, extends, href, ModuleKind.SchematronExtends, FragmentTarget.Library);
            }
        }
    }

    private void Load(int parent, SchematronNode site, string href, ModuleKind kind, FragmentTarget target)
    {
        var at = site.Location;
        var hash = href.AsSpan().IndexOf('#');
        var fragmentId = hash >= 0 ? href.Substring(hash + 1) : null;
        if (hash == 0)
        {
            Report(
                SchematronDiagnosticCodes.Unsupported,
                $"The reference '{href}' points into the referencing document, which is not supported yet.",
                at
            );
            return;
        }

        if (hash > 0)
        {
            href = href.Substring(0, hash);
            if (target == FragmentTarget.Library)
            {
                target = FragmentTarget.LibraryOrRule;
            }
        }

        var reference = new ModuleReference(kind, href, _modules[parent].SystemId, at);
        if (!_loader.TryLoad(in reference, _cancellationToken, out var loaded, out var problem))
        {
            Add(in problem);
            return;
        }

        if (IsOnPath(parent, loaded.SystemId))
        {
            Report(
                kind == ModuleKind.SchematronInclude
                    ? SchematronDiagnosticCodes.IncludeCycle
                    : SchematronDiagnosticCodes.AbstractTargetInvalid,
                $"The reference '{href}' closes a cycle through the module '{loaded.SystemId}'.",
                at
            );
            return;
        }

        Accept(parent, site, loaded, target, fragmentId);
    }

    private void Accept(int parent, SchematronNode site, LoadedModule loaded, FragmentTarget target, string? fragmentId)
    {
        var at = site.Location;
        var start = loaded.Root.Node;
        if (fragmentId is not null)
        {
            // The fragment identifier names an element by id; the element is parsed as the root of the module.
            start = XPointerExpression.FindId(start, fragmentId, plainId: true);
            if (start.IsEmpty)
            {
                Report(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The module '{loaded.SystemId}' has no element with the id '{fragmentId}'.",
                    at
                );
                return;
            }
        }

        var status = SchematronCoreParser.TryParseFragment(
            start,
            loaded.SystemId,
            _edition,
            _xsltBinding,
            target,
            loaded.SystemId,
            site switch
            {
                SchematronInclude include => include.Language,
                SchematronExtends extends => extends.Language,
                _ => null,
            },
            this,
            out var fragment,
            out var rootName
        );
        switch (status)
        {
            case FragmentStatus.Parsed:
                var module = new InclusionModule(fragment!, loaded.SystemId, parent);
                _modules.Add(module);
                _children.Add(site, module);
                break;
            case FragmentStatus.Unsupported:
                Report(
                    SchematronDiagnosticCodes.Unsupported,
                    "The root element '"
                        + rootName
                        + "' of the module '"
                        + loaded.SystemId
                        + "' is allowed here by the grammar, but an included document with this root is not supported yet.",
                    at
                );
                break;
            case FragmentStatus.WrongRoot:
                Report(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The root element '{rootName}' of the module '{loaded.SystemId}' is not allowed at the place of the reference.",
                    at
                );
                break;
            default:
                break;
        }
    }

    private bool IsOnPath(int module, string systemId)
    {
        for (var i = module; i >= 0; i = _modules[i].Parent)
        {
            if (string.Equals(_modules[i].SystemId, systemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
