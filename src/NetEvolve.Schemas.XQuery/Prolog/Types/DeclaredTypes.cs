namespace NetEvolve.Schemas.XQuery.Prolog.Types;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Types.Records;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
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
            if (declaration is TypeDeclaration or RecordDeclaration or ModuleImportDeclaration)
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
            else if (declaration is RecordDeclaration record)
            {
                var isPrivate = AnnotationRules.Check(record.Annotations, context, AnnotationSite.TypeDeclaration);
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var field in record.Fields)
                {
                    if (!names.Add(field.Name))
                    {
                        throw TypeErrorCodes.Create(
                            TypeErrorCodes.DuplicateField,
                            $"The record type '{record.Name.LocalName}' has two fields named '{field.Name}'.",
                            field.Location.Offset,
                            field.Location.Length
                        );
                    }

                    AnnotationWalker.Check(field.Type, context);
                    AnnotationWalker.Check(field.Initializer, context);
                }

                AnnotationWalker.Check(record.Constraint, context);
                Add(record.Name, isPrivate, record, target);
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
            else if (entry.Record is { } record)
            {
                _ = BuildRecord(entry, this);
                foreach (var field in record.Fields)
                {
                    if (field.Type is { } type)
                    {
                        _ = SequenceTypeInfo.Bind(type, _context);
                    }
                }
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
        if (Find(name) is { } found && found.Entry.Record is not null)
        {
            type = BuildRecord(found.Entry, found.Owner);
            return true;
        }

        type = null!;
        return false;
    }

    /// <summary>Finds the constructor function of a labeled record type that is in scope.</summary>
    /// <param name="name">The expanded name of the function.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="constructor">The function when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is a record type and the arity is one of its constructor.</returns>
    public bool TryGetConstructor(XPathQName name, int arity, out RecordConstructor constructor)
    {
        constructor = null!;
        if (Find(name) is not { } found || found.Entry.Record is null)
        {
            return false;
        }

        var entry = found.Entry;

        // The functions are asked at compile time and by fn:function-lookup at run time, so the cache is guarded.
        lock (entry.Constructors)
        {
            if (entry.Constructors.TryGetValue(arity, out var known))
            {
                constructor = known;
                return true;
            }

            var record = BuildRecord(entry, found.Owner);
            var (names, required) = ConstructorParameters(record);
            if (arity < required || arity > names.Count)
            {
                return false;
            }

            constructor = new RecordConstructor(record, names.GetRange(0, arity).ToArray());

            // The function item of the constructor has the signature of the draft: the types of the fields, and the record type as the result.
            for (var i = 0; i < arity; i++)
            {
                var field = record.Fields[IndexOf(record.Fields, names[i])];
                if (field.Type is { } fieldType)
                {
                    constructor.DeclareParameter(
                        i,
                        SequenceTypeInfo.Bind(
                            fieldType,
                            field.Context is { } fieldContext ? fieldContext() : found.Owner._context
                        )
                    );
                }
            }

            constructor.DeclareResult(arity, arity, SequenceTypeInfo.OfLabeledRecord(record));
            entry.Constructors.Add(arity, constructor);
            return true;
        }
    }

    /// <summary>Finds the constructor function of an item type declaration that is a generalized atomic type and is in scope.</summary>
    /// <param name="name">The expanded name of the function.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="constructor">The function when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is such a type and the arity is one.</returns>
    public bool TryGetAtomicConstructor(XPathQName name, int arity, out TypedConstructorFunction constructor)
    {
        constructor = null!;
        if (arity != 1 || Find(name) is not { } found || found.Entry.Item is not { } item)
        {
            return false;
        }

        var entry = found.Entry;

        // The functions are asked at compile time and by fn:function-lookup at run time, so the cache is guarded.
        lock (entry.Constructors)
        {
            if (!entry.AtomicConstructorKnown)
            {
                entry.AtomicConstructor = TypedConstructorFunction.Create(
                    entry.Name,
                    item.Definition.ItemType!,
                    found.Owner._context
                );
                entry.AtomicConstructorKnown = true;
            }
        }

        if (entry.AtomicConstructor is null)
        {
            return false;
        }

        constructor = entry.AtomicConstructor;
        return true;
    }

    /// <summary>Checks that no constructor function of a record type declared here has the name and arity of a function of the module (XQST0034).</summary>
    /// <param name="functions">The functions of the module, <see langword="null"/> for none.</param>
    /// <exception cref="XPathException">A function and a constructor overlap.</exception>
    public void CheckConstructors(UserFunctions? functions)
    {
        if (functions is null)
        {
            return;
        }

        foreach (var entry in _ordered)
        {
            if (entry.Item is { } item)
            {
                // The constructor function takes its argument from the context item when it is left out (XQuery 4.0), so it has the arities zero and one.
                if (TryGetAtomicConstructor(entry.Name, 1, out _))
                {
                    for (var arity = 0; arity <= 1; arity++)
                    {
                        if (functions.TryResolve(entry.Name, arity, out _))
                        {
                            throw TypeErrorCodes.Create(
                                "XQST0034",
                                $"The function '{item.Name.LocalName}' with {arity} parameters is declared twice: it is also the constructor of the item type.",
                                item.Name.Location.Offset,
                                item.Name.Location.Length
                            );
                        }
                    }
                }

                continue;
            }

            if (entry.Record is not { } record)
            {
                continue;
            }

            var (names, required) = ConstructorParameters(BuildRecord(entry, this));
            for (var arity = required; arity <= names.Count; arity++)
            {
                if (functions.TryResolve(entry.Name, arity, out _))
                {
                    throw TypeErrorCodes.Create(
                        "XQST0034",
                        $"The function '{record.Name.LocalName}' with {arity} parameters is declared twice: it is also the constructor of the record type.",
                        record.Name.Location.Offset,
                        record.Name.Location.Length
                    );
                }
            }
        }
    }

    /// <summary>
    /// Compiles the initializing expressions and constraints of the record types that the module declares, against the static context of the module with its variables and
    /// functions, so that they see what the other declarations of the module see.
    /// </summary>
    /// <param name="variables">The global variables of the module in declaration order.</param>
    /// <param name="source">The text of the module.</param>
    /// <param name="context">The static context of the module, which resolves its functions.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="imported">The variables of the modules that this module imports.</param>
    /// <exception cref="XPathException">An expression does not compile.</exception>
    public void CompileExpressions(
        IReadOnlyList<GlobalVariable> variables,
        string source,
        XPathStaticContext context,
        LoweringRegistry registry,
        IReadOnlyList<GlobalVariable>? imported = null
    )
    {
        var builder = context.ToBuilder();
        if (imported is not null)
        {
            foreach (var variable in imported)
            {
                _ = builder.WithVariable(variable.Name, variable.Slot);
            }
        }

        foreach (var variable in variables)
        {
            _ = builder.WithVariable(variable.Name, variable.Slot);
        }

        var scope = builder.Build();
        DirectConstructorSettings.Copy(context, scope);
        foreach (var entry in _ordered)
        {
            if (entry.Record is null)
            {
                continue;
            }

            _ = BuildRecord(entry, this);
            foreach (var expression in entry.Expressions)
            {
                expression.Compile(source, scope, registry);
            }
        }
    }

    // The parameters of the constructor: the non-fixed fields in order, and the number of the leading ones that a positional call must supply, which is up to the last field
    // that has no initial value.
    private static (List<string> Names, int Required) ConstructorParameters(LabeledRecordType record)
    {
        var names = new List<string>(record.Fields.Count);
        var required = 0;
        foreach (var field in record.Fields)
        {
            if (field.IsFixed)
            {
                continue;
            }

            names.Add(field.Name);
            if (field.Initializer is null)
            {
                required = names.Count;
            }
        }

        return (names, required);
    }

    // Builds the record type of a declaration once: the fields of the base type, in order, then the fields of the declaration, where a fixed field replaces the
    // inherited one of the same name in place. The base type may be declared in an imported module, so the type is built on first use, not while the module is parsed.
    private static LabeledRecordType BuildRecord(DeclaredType entry, DeclaredTypes owner)
    {
        if (entry.Built is { } built)
        {
            return built;
        }

        var record = entry.Record!;
        if (entry.Building)
        {
            throw BadBase(record, $"The record type '{record.Name.LocalName}' extends itself, directly or indirectly.");
        }

        entry.Building = true;
        try
        {
            LabeledRecordType? baseType = null;
            var fields = new List<LabeledRecordField>();
            if (record.BaseName is { } baseName)
            {
                if (!NamedItemTypes.TryExpandName(baseName, owner._context, out var expanded))
                {
                    throw TypeErrorCodes.Create(
                        "XPST0081",
                        $"The prefix of the type name '{baseName.LocalName}' is not declared.",
                        baseName.Location.Offset,
                        baseName.Location.Length
                    );
                }

                if (owner.Find(expanded) is not { } found || found.Entry.Record is null)
                {
                    throw BadBase(
                        record,
                        $"The record type '{record.Name.LocalName}' extends '{baseName.LocalName}', which is not a labeled record type."
                    );
                }

                baseType = BuildRecord(found.Entry, found.Owner);
                foreach (var inherited in baseType.Fields)
                {
                    // The names inside the type of an inherited field bind in the module that declared the field.
                    var declaredIn = found.Owner;
                    fields.Add(
                        new LabeledRecordField(
                            inherited.Name,
                            inherited.Type,
                            inherited.IsFixed,
                            inherited.Initializer,
                            inherited.Context ?? (() => declaredIn._context)
                        )
                    );
                }
            }

            List<(Records.RecordFieldDeclaration Field, LabeledRecordField Existing)>? redeclared = null;
            foreach (var field in record.Fields)
            {
                Func<XPathEvaluationContext?, XdmSequence>? initializer = null;
                if (field.Initializer is { } syntax)
                {
                    var expression = new RecordExpression(syntax);
                    entry.Expressions.Add(expression);
                    initializer = expression.Evaluate;
                }

                var index = IndexOf(fields, field.Name);
                if (index < 0)
                {
                    fields.Add(new LabeledRecordField(field.Name, field.Type, field.IsFixed, initializer));
                    continue;
                }

                var existing = fields[index];
                if (!existing.IsFixed || !field.IsFixed)
                {
                    throw TypeErrorCodes.Create(
                        TypeErrorCodes.RedeclaredField,
                        $"The record type '{record.Name.LocalName}' redeclares the field '{field.Name}', which is not fixed in both the base type and this one.",
                        field.Location.Offset,
                        field.Location.Length
                    );
                }

                // A redeclared field keeps its place and takes the type of the inherited field when it has none; a type of its own must be a subtype.
                var context = field.Type is null ? existing.Context : () => owner._context;
                if (field.Type is not null && existing.Type is not null)
                {
                    (redeclared ??= []).Add((field, existing));
                }

                fields[index] = new LabeledRecordField(
                    field.Name,
                    field.Type ?? existing.Type,
                    true,
                    initializer,
                    context
                );
            }

            Func<XdmMap, XPathEvaluationContext?, bool>? constraint = null;
            if (record.Constraint is { } where)
            {
                var expression = new RecordExpression(where);
                entry.Expressions.Add(expression);
                constraint = expression.Holds;
            }

            entry.Built = new LabeledRecordType(entry.Name, baseType, fields, () => owner._context, constraint);

            // A type of its own for a redeclared field must be a subtype of the inherited one. The check binds the types, which can name this record type
            // (a field of the type of the record itself), so it runs once the type is built.
            if (redeclared is not null)
            {
                try
                {
                    foreach (var (field, existing) in redeclared)
                    {
                        var derived = SequenceTypeInfo.Bind(field.Type!, owner._context);
                        var inheritedType = SequenceTypeInfo.Bind(
                            existing.Type!,
                            existing.Context?.Invoke() ?? owner._context
                        );
                        if (!derived.IsSubtypeOf(inheritedType))
                        {
                            throw BadBase(
                                record,
                                $"The record type '{record.Name.LocalName}' redeclares the field '{field.Name}' with a type that is not a subtype of the inherited type."
                            );
                        }
                    }
                }
                catch (XPathException)
                {
                    entry.Built = null;
                    throw;
                }
            }

            return entry.Built;
        }
        finally
        {
            entry.Building = false;
        }
    }

    private static int IndexOf(IReadOnlyList<LabeledRecordField> fields, string name)
    {
        for (var i = 0; i < fields.Count; i++)
        {
            if (string.Equals(fields[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static XPathException BadBase(RecordDeclaration record, string message) =>
        TypeErrorCodes.Create(
            TypeErrorCodes.BadBase,
            message,
            record.Name.Location.Offset,
            record.Name.Location.Length
        );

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
        entry.Declaration switch
        {
            TypeDeclaration item => item.Name,
            RecordDeclaration record => record.Name,
            _ => new QualifiedName(entry.Declaration.Location, null, entry.Name.LocalName),
        };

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
