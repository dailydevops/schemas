namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The static checks of a prolog that need no context: the order of its two parts (XPST0003), duplicate declarations, and the reserved
/// namespaces (XQST0070). They look only at the declarations of the prolog, never at the bindings that the caller's context brings, and they
/// raise the first error in source order.
/// </summary>
internal static class PrologValidation
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    /// <summary>Checks the declarations.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <exception cref="XPathException">A declaration is out of order, declared twice, or reserved.</exception>
    public static void Check(IReadOnlyList<PrologDeclaration> prolog)
    {
        var prefixes = new HashSet<string>(StringComparer.Ordinal);
        var setters = new HashSet<SetterKind>();
        var defaults = new HashSet<DefaultNamespaceKind>();
        var imports = new HashSet<string>(StringComparer.Ordinal);
        var schemaImports = new HashSet<string>(StringComparer.Ordinal);
        NamespaceDeclaration? moduleDeclaration = null;
        var secondPart = false;
        foreach (var declaration in prolog)
        {
            if (!declaration.IsFirstPart)
            {
                secondPart = true;
            }
            else if (secondPart)
            {
                throw Failure(
                    XQueryErrorCodes.Syntax,
                    "A namespace, default namespace, setter, or import declaration cannot follow a variable, function, or option declaration.",
                    declaration
                );
            }

            switch (declaration)
            {
                case NamespaceDeclaration binding:
                    if (binding.Prefix is "xml" or "xmlns" || binding.NamespaceName is XmlNamespace or XmlnsNamespace)
                    {
                        throw Failure(
                            PrologErrorCodes.ReservedNamespace,
                            $"The prefix '{binding.Prefix}' and the namespaces of 'xml' and 'xmlns' cannot be declared.",
                            declaration
                        );
                    }

                    if (binding.IsModuleDeclaration)
                    {
                        moduleDeclaration = binding;
                    }

                    if (!prefixes.Add(binding.Prefix))
                    {
                        throw Failure(
                            PrologErrorCodes.DuplicatePrefix,
                            $"The prefix '{binding.Prefix}' is declared twice.",
                            declaration
                        );
                    }

                    break;
                case ModuleImportDeclaration import:
                    if (!imports.Add(import.TargetNamespace))
                    {
                        throw Failure(
                            ModuleErrorCodes.DuplicateImport,
                            $"The namespace '{import.TargetNamespace}' is imported twice.",
                            declaration
                        );
                    }

                    if (import.Prefix is { } importPrefix)
                    {
                        if (
                            importPrefix is "xml" or "xmlns"
                            || import.TargetNamespace is XmlNamespace or XmlnsNamespace
                        )
                        {
                            throw Failure(
                                PrologErrorCodes.ReservedNamespace,
                                $"The prefix '{importPrefix}' and the namespaces of 'xml' and 'xmlns' cannot be bound by a module import.",
                                declaration
                            );
                        }

                        // An import of the module's own namespace under the prefix of the module declaration repeats that binding, which is no second one.
                        if (
                            !prefixes.Add(importPrefix)
                            && !(
                                moduleDeclaration is not null
                                && string.Equals(moduleDeclaration.Prefix, importPrefix, StringComparison.Ordinal)
                                && string.Equals(
                                    moduleDeclaration.NamespaceName,
                                    import.TargetNamespace,
                                    StringComparison.Ordinal
                                )
                            )
                        )
                        {
                            throw Failure(
                                PrologErrorCodes.DuplicatePrefix,
                                $"The prefix '{importPrefix}' is declared twice.",
                                declaration
                            );
                        }
                    }

                    break;
                case SchemaImportDeclaration schema:
                    if (!schemaImports.Add(schema.TargetNamespace))
                    {
                        throw Failure(
                            "XQST0058",
                            $"The namespace '{schema.TargetNamespace}' is imported as a schema twice.",
                            declaration
                        );
                    }

                    if (schema.IsDefaultElementNamespace && !defaults.Add(DefaultNamespaceKind.Element))
                    {
                        throw Failure(
                            PrologErrorCodes.DuplicateDefaultNamespace,
                            "The default element namespace is declared twice.",
                            declaration
                        );
                    }

                    if (schema.Prefix is { } schemaPrefix && !prefixes.Add(schemaPrefix))
                    {
                        throw Failure(
                            PrologErrorCodes.DuplicatePrefix,
                            $"The prefix '{schemaPrefix}' is declared twice.",
                            declaration
                        );
                    }

                    break;
                case DefaultNamespaceDeclaration standard:
                    if (standard.NamespaceName is XmlNamespace or XmlnsNamespace)
                    {
                        throw Failure(
                            PrologErrorCodes.ReservedNamespace,
                            "The namespaces of 'xml' and 'xmlns' cannot be a default namespace.",
                            declaration
                        );
                    }

                    if (!defaults.Add(standard.Kind))
                    {
                        throw Failure(
                            PrologErrorCodes.DuplicateDefaultNamespace,
                            standard.Kind == DefaultNamespaceKind.Element
                                ? "The default element namespace is declared twice."
                                : "The default function namespace is declared twice.",
                            declaration
                        );
                    }

                    break;
                case SetterDeclaration setter:
                    if (!setters.Add(setter.Kind))
                    {
                        throw Failure(
                            DuplicateCode(setter.Kind),
                            $"The {setter.Kind} declaration appears twice.",
                            declaration
                        );
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static string DuplicateCode(SetterKind kind) =>
        kind switch
        {
            SetterKind.BoundarySpace => PrologErrorCodes.DuplicateBoundarySpace,
            SetterKind.DefaultCollation => PrologErrorCodes.DefaultCollation,
            SetterKind.BaseUri => PrologErrorCodes.DuplicateBaseUri,
            SetterKind.Construction => PrologErrorCodes.DuplicateConstruction,
            SetterKind.OrderingMode => PrologErrorCodes.DuplicateOrderingMode,
            SetterKind.EmptyOrder => PrologErrorCodes.DuplicateEmptyOrder,
            _ => PrologErrorCodes.DuplicateCopyNamespaces,
        };

    private static XPathException Failure(string code, string message, PrologDeclaration declaration) =>
        XQueryErrors.CreateException(code, message, declaration.Location.Offset, declaration.Location.Length);
}
