namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The in-scope named item types of one module (XQuery 4.0 draft, "Item Type Declarations"): the declared types of the module, and the public ones of the modules that
/// it imports directly. It is the seam through which the XPath package resolves a declared name in a sequence type, a cast, or an instance check; a
/// module owns its table, so a module sees the declarations of the modules it imports and no others. The table is created while the prolog is applied and
/// completed once the imports are known: <see cref="Link"/> adds the imported tables and <see cref="Check"/> reports the static errors that need them.
/// </summary>
internal sealed class DeclaredTypes : IXPathNamedItemTypes, IXPathLabeledRecordTypes
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const string SchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private readonly Dictionary<XPathQName, DeclaredType> _own = [];
    private readonly List<DeclaredType> _ordered = [];
    private readonly List<DeclaredTypes> _imports = [];
    private XPathStaticContext _context = XPathStaticContext.Default;

    /// <summary>Gets a value indicating whether the module has an <c>import module</c> declaration, so that the table is complete only after the link.</summary>
    public bool HasImports { get; private set; }

    /// <summary>Gets the static context of the module, which resolves the names inside its declarations.</summary>
    public XPathStaticContext Context => _context;

    /// <summary>Gets the table of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The table that this package attached to the context, <see langword="null"/> when the module needs none.</returns>
    public static DeclaredTypes? Of(XPathStaticContext context) => context.NamedItemTypes as DeclaredTypes;

    /// <summary>Creates the table of a prolog and attaches it to the builder of the static context, when the prolog declares a type or imports a module.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="builder">The builder of the static context of the module.</param>
    /// <param name="level">The language level.</param>
    /// <returns>The table, <see langword="null"/> when the level has no type declarations or the prolog has nothing that needs one.</returns>
    public static DeclaredTypes? Create(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext.Builder builder,
        XQueryVersion level
    )
    {
        if (level < XQueryVersion.V40)
        {
            return null;
        }

        var needed = false;
        foreach (var declaration in prolog)
        {
            if (declaration is TypeDeclaration or ModuleImportDeclaration)
            {
                needed = true;
                break;
            }
        }

        if (!needed)
        {
            return null;
        }

        var table = new DeclaredTypes();
        _ = builder.WithNamedItemTypes(table).WithLabeledRecordTypes(table);
        return table;
    }

    /// <summary>Reads the declarations of the prolog: expands the names and finds the static errors that need no other module.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="context">The static context of the module with its prolog applied and this table attached.</param>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">
    /// A prefix is not bound (XPST0081), an annotation is not valid (XQST0045, XQST0106), a name is reserved (XQST0045), a public name of a library module is not in
    /// its target namespace (XQST0048), or a name is declared twice (XQST0146).
    /// </exception>
    public void Initialize(IReadOnlyList<PrologDeclaration> prolog, XPathStaticContext context)
    {
        _context = context;
        string? target = null;
        foreach (var declaration in prolog)
        {
            if (declaration is ModuleImportDeclaration)
            {
                HasImports = true;
            }
            else if (declaration is Namespaces.NamespaceDeclaration { IsModuleDeclaration: true } module)
            {
                target = module.NamespaceName;
            }
        }

        foreach (var declaration in prolog)
        {
            if (declaration is TypeDeclaration item)
            {
                var isPrivate = AnnotationRules.Check(item.Annotations, context, AnnotationSite.TypeDeclaration);
                AnnotationWalker.Check(item.Definition, context);
                Add(item.Name, isPrivate, item, target);
            }
        }
    }

    /// <summary>Sets the tables of the modules that the module imports directly; the table sees their public names.</summary>
    /// <param name="imported">The tables of the imported modules, each module once.</param>
    public void Link(IReadOnlyList<DeclaredTypes> imported)
    {
        _imports.Clear();
        foreach (var table in imported)
        {
            if (!ReferenceEquals(table, this) && !_imports.Contains(table))
            {
                _imports.Add(table);
            }
        }
    }

    /// <summary>
    /// Finds the static errors that need the tables of the imported modules: a name declared twice in the static context (XQST0146), a cycle of declared item types
    /// (XQST0140), and a definition that names an unknown type (XPST0051).
    /// </summary>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">A declaration is not valid.</exception>
    public void Check()
    {
        CheckNames();
        var done = new HashSet<DeclaredType>();
        foreach (var entry in _ordered)
        {
            if (entry.Item is not null)
            {
                Walk(entry.Item.Definition, this, entry, [], done);
            }
        }

        // The names resolve now, and no cycle can send the binder into a loop.
        foreach (var entry in _ordered)
        {
            if (entry.Item is { } item)
            {
                _ = SequenceTypeInfo.Bind(item.Definition, _context);
            }
        }
    }

    /// <inheritdoc/>
    public bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration)
    {
        if (Find(name) is { } found && found.Entry.Item is { } item)
        {
            itemType = item.Definition.ItemType!;
            declaration = found.Owner._context;
            return true;
        }

        itemType = null!;
        declaration = null!;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGet(XPathQName name, out LabeledRecordType type)
    {
        type = null!;
        return false;
    }

    private (DeclaredType Entry, DeclaredTypes Owner)? Find(XPathQName name)
    {
        if (_own.TryGetValue(name, out var own))
        {
            return (own, this);
        }

        foreach (var imported in _imports)
        {
            if (imported._own.TryGetValue(name, out var entry) && !entry.IsPrivate)
            {
                return (entry, imported);
            }
        }

        return null;
    }

    private void Add(QualifiedName written, bool isPrivate, PrologDeclaration declaration, string? target)
    {
        if (!NamedItemTypes.TryExpandName(written, _context, out var name))
        {
            throw TypeErrorCodes.Create(
                "XPST0081",
                $"The prefix of the type name '{written.LocalName}' is not declared.",
                written.Location.Offset,
                written.Location.Length
            );
        }

        if (name.NamespaceName is XmlNamespace or SchemaNamespace or SchemaInstanceNamespace or FunctionNamespace)
        {
            throw TypeErrorCodes.Create(
                TypeErrorCodes.ReservedNamespace,
                $"The type '{written.LocalName}' is in the namespace '{name.NamespaceName}', which the language reserves.",
                written.Location.Offset,
                written.Location.Length
            );
        }

        if (target is not null && !isPrivate && !string.Equals(name.NamespaceName, target, StringComparison.Ordinal))
        {
            throw TypeErrorCodes.Create(
                TypeErrorCodes.OutsideTargetNamespace,
                $"The public type '{written.LocalName}' is not in the target namespace '{target}' of its library module.",
                written.Location.Offset,
                written.Location.Length
            );
        }

        var entry = new DeclaredType(name, isPrivate, declaration);
        if (_own.ContainsKey(name))
        {
            throw Duplicate(written);
        }

        _own.Add(name, entry);

        _ordered.Add(entry);
    }

    // The names must be unique in the static context: the declared names of the module and the public names of the modules it imports.
    private void CheckNames()
    {
        var seen = new Dictionary<XPathQName, DeclaredTypes>();
        foreach (var imported in _imports)
        {
            foreach (var entry in imported._ordered)
            {
                if (entry.IsPrivate)
                {
                    continue;
                }

                if (_own.TryGetValue(entry.Name, out var clash))
                {
                    throw Duplicate(NameOf(clash));
                }

                // The same module can come in through two imports only once, because the link drops a repeat; two modules cannot both declare the name.
                if (seen.ContainsKey(entry.Name))
                {
                    throw Duplicate(NameOf(entry));
                }

                seen.Add(entry.Name, imported);
            }
        }
    }

    private static QualifiedName NameOf(DeclaredType entry) =>
        entry.Declaration is TypeDeclaration item
            ? item.Name
            : new QualifiedName(entry.Declaration.Location, null, entry.Name.LocalName);

    private static XPathException Duplicate(QualifiedName name) =>
        TypeErrorCodes.Create(
            TypeErrorCodes.DuplicateName,
            $"The type name '{name.LocalName}' is declared twice in the static context.",
            name.Location.Offset,
            name.Location.Length
        );

    // Depth-first over the names inside a definition: a path that comes back to a declared item type on it is a cycle. A labeled record type ends the path,
    // because a reference to one is not replaced by its definition.
    private static void Walk(
        SyntaxNode node,
        DeclaredTypes owner,
        DeclaredType root,
        List<DeclaredType> path,
        HashSet<DeclaredType> done
    )
    {
        if (
            node is AtomicType atomic
            && NamedItemTypes.TryExpandName(atomic.Name, owner._context, out var name)
            && owner.Find(name) is { } found
            && found.Entry.Item is { } target
            && !done.Contains(found.Entry)
        )
        {
            if (ReferenceEquals(found.Entry, root) || path.Contains(found.Entry))
            {
                throw TypeErrorCodes.Create(
                    TypeErrorCodes.Cycle,
                    $"The item type '{NameOf(found.Entry).LocalName}' refers to itself without passing through a labeled record type.",
                    atomic.Location.Offset,
                    atomic.Location.Length
                );
            }

            path.Add(found.Entry);
            Walk(target.Definition, found.Owner, root, path, done);
            path.RemoveAt(path.Count - 1);
            _ = done.Add(found.Entry);
        }

        foreach (var child in node.Children)
        {
            Walk(child, owner, root, path, done);
        }
    }
}
