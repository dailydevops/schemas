namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Core;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Prolog.Output;
using NetEvolve.Schemas.XQuery.Prolog.Types;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// Applies the prolog of a module (XQuery 1.0, section 4) to the static context of the caller: the namespace declarations, the default
/// namespaces, the base URI, and the default collation fill the XPath static context, and the other setters become <see cref="PrologSettings"/>.
/// The context of the caller is not changed.
/// </summary>
internal static class PrologProcessor
{
    private const string AnyNamespace = "##any";

    /// <summary>Checks and applies the declarations.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="context">The static context of the caller.</param>
    /// <returns>The static context of the body and the settings.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">A declaration is not valid (XPST0003, XPST0081, XQST0033, XQST0038, XQST0046, XQST0055, XQST0065 to XQST0070, XQST0032).</exception>
    public static PrologResult Process(IReadOnlyList<PrologDeclaration> prolog, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(prolog);
        ArgumentNullException.ThrowIfNull(context);

        PrologValidation.Check(prolog);
        if (prolog.Count == 0)
        {
            return new PrologResult(context, PrologSettings.Default);
        }

        var builder = context.ToBuilder();
        var boundarySpace = BoundarySpaceMode.Strip;
        var construction = ConstructionMode.Strip;
        var ordering = OrderingMode.Ordered;
        var emptyOrder = EmptyOrderMode.Least;
        var copyNamespaces = XQueryConstructionOptions.Default;
        SetterDeclaration? baseUri = null;
        SetterDeclaration? collation = null;
        var fixedElementNamespace = false;
        foreach (var declaration in prolog)
        {
            switch (declaration)
            {
                case NamespaceDeclaration binding:
                    // An empty namespace name removes the binding, which is how a query drops a predeclared prefix such as local (section 4.13).
                    if (binding.NamespaceName.Length == 0)
                    {
                        _ = builder.Namespaces.Remove(binding.Prefix);
                    }
                    else
                    {
                        _ = builder.WithNamespace(binding.Prefix, binding.NamespaceName);
                    }

                    break;
                case ModuleImportDeclaration { Prefix: { } importPrefix } import:
                    _ = builder.WithNamespace(importPrefix, import.TargetNamespace);
                    break;
                case SchemaImportDeclaration { Prefix: { } schemaPrefix } schema:
                    _ = builder.WithNamespace(schemaPrefix, schema.TargetNamespace);
                    break;
                case SchemaImportDeclaration { IsDefaultElementNamespace: true } schemaDefault:
                    _ = builder.WithDefaultElementNamespace(
                        schemaDefault.TargetNamespace.Length == 0 ? null : schemaDefault.TargetNamespace
                    );
                    break;
                case DefaultNamespaceDeclaration { Kind: DefaultNamespaceKind.Element } element:
                    // XQuery 4.0: the exact text ##any makes an unprefixed element name match in every namespace; below 4.0 it is a namespace name.
                    _ =
                        context.Version == XPathVersion.V40
                        && string.Equals(element.NamespaceName, AnyNamespace, StringComparison.Ordinal)
                            ? builder.WithAnyElementNamespace()
                            : builder.WithDefaultElementNamespace(
                                element.NamespaceName.Length == 0 ? null : element.NamespaceName
                            );
                    fixedElementNamespace = element.IsFixed;
                    break;
                case DefaultNamespaceDeclaration function:
                    _ = builder.WithDefaultFunctionNamespace(function.NamespaceName);
                    break;
                case SetterDeclaration setter:
                    switch (setter.Kind)
                    {
                        case SetterKind.BoundarySpace:
                            boundarySpace =
                                setter.Value == "preserve" ? BoundarySpaceMode.Preserve : BoundarySpaceMode.Strip;
                            break;
                        case SetterKind.Construction:
                            construction =
                                setter.Value == "preserve" ? ConstructionMode.Preserve : ConstructionMode.Strip;
                            break;
                        case SetterKind.OrderingMode:
                            ordering = setter.Value == "unordered" ? OrderingMode.Unordered : OrderingMode.Ordered;
                            break;
                        case SetterKind.EmptyOrder:
                            emptyOrder = setter.Value == "greatest" ? EmptyOrderMode.Greatest : EmptyOrderMode.Least;
                            break;
                        case SetterKind.CopyNamespaces:
                            copyNamespaces = new XQueryConstructionOptions(
                                setter.Value.StartsWith("preserve", StringComparison.Ordinal),
                                setter.Value.EndsWith(",inherit", StringComparison.Ordinal)
                            );
                            break;
                        case SetterKind.BaseUri:
                            baseUri = setter;
                            break;
                        default:
                            collation = setter;
                            break;
                    }

                    break;
                default:
                    break;
            }
        }

        if (baseUri is not null)
        {
            ApplyBaseUri(builder, context, baseUri.Value);
        }

        if (collation is not null)
        {
            ApplyDefaultCollation(builder, collation);
        }

        var (options, warnings) = ResolveOptions(prolog, builder, LanguageLevel.Of(context.Version));
        var decimalFormats = DecimalFormatTable.Create(prolog, builder);
        var types = DeclaredTypes.Create(prolog, builder, LanguageLevel.Of(context.Version));
        var staticContext = builder.Build();
        types?.Initialize(prolog, staticContext);
        DirectConstructorSettings.SetBoundarySpace(
            staticContext,
            boundarySpace == BoundarySpaceMode.Preserve
                ? Construction.Direct.BoundarySpaceMode.Preserve
                : Construction.Direct.BoundarySpaceMode.Strip
        );
        // The two declarations may come in either order, and the sink reads both from one place, so the construction mode joins the copy modes here.
        DirectConstructorSettings.SetCopyNamespaces(
            staticContext,
            copyNamespaces.WithPreservedTypes(construction == ConstructionMode.Preserve)
        );
        DirectConstructorSettings.SetFixedElementNamespace(staticContext, fixedElementNamespace);
        DirectConstructorSettings.SetEmptyGreatest(staticContext, emptyOrder == EmptyOrderMode.Greatest);
        return new PrologResult(
            staticContext,
            new PrologSettings(
                boundarySpace,
                construction,
                ordering,
                emptyOrder,
                copyNamespaces,
                options,
                warnings,
                decimalFormats
            )
        );
    }

    // A relative URI is resolved against the base URI of the caller (section 4.5); without one it stays relative, which the static context treats as none.
    private static void ApplyBaseUri(XPathStaticContext.Builder builder, XPathStaticContext context, string value)
    {
        var resolved = value;
        if (
            !HasScheme(value)
            && context.StaticBase.Text is { } baseText
            && Uri.TryCreate(baseText, UriKind.Absolute, out var absoluteBase)
            && Uri.TryCreate(absoluteBase, value, out var combined)
        )
        {
            resolved = combined.AbsoluteUri;
        }

        // The string overload: the base URI of a query has no length limit, unlike System.Uri on some runtimes.
#pragma warning disable CA2234
        _ = builder.WithBaseUri(resolved);
#pragma warning restore CA2234
    }

    // A URI with a scheme is absolute. System.Uri is not asked: on Unix it reads a path such as /b as an absolute file URI, which a query means as a relative reference.
    internal static bool HasScheme(string value)
    {
        if (value.Length == 0 || !IsAsciiLetter(value[0]))
        {
            return false;
        }

        for (var i = 1; i < value.Length; i++)
        {
            if (value[i] == ':')
            {
                return true;
            }

            if (!IsAsciiLetter(value[i]) && value[i] is not (>= '0' and <= '9') && value[i] is not ('+' or '-' or '.'))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsAsciiLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    // The collation must be known to the context before it is set: the builder raises FOCH0002 and ArgumentException that a query must see as XQST0038.
    private static void ApplyDefaultCollation(XPathStaticContext.Builder builder, SetterDeclaration setter)
    {
        if (setter.Value.Length == 0 || !builder.Build().TryGetCollation(setter.Value, out _))
        {
            throw XQueryErrors.CreateException(
                PrologErrorCodes.DefaultCollation,
                $"The default collation '{setter.Value}' is not a known collation.",
                setter.ValueSpan.Offset,
                setter.ValueSpan.Length
            );
        }

        _ = builder.WithDefaultCollation(setter.Value);
    }

    private static (List<XQueryOption> Options, List<PrologWarning> Warnings) ResolveOptions(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext.Builder builder,
        XQueryVersion level
    )
    {
        var options = new List<XQueryOption>();
        var warnings = new List<PrologWarning>();

        // XQuery 1.0 leaves the output declarations to the implementation; XQuery 3.0 checks them, and not in a library module.
        var outputCheck =
            level != XQueryVersion.V10
                ? new OutputDeclarationCheck(
                    prolog.Count > 0 && prolog[0] is NamespaceDeclaration { IsModuleDeclaration: true },
                    level
                )
                : null;
        foreach (var declaration in prolog)
        {
            if (declaration is not OptionDeclaration option)
            {
                continue;
            }

            // The default element namespace does not apply to an option name: the name needs a prefix that is in scope, or a namespace URI that is not empty.
            // XQuery 3.0 reads an unprefixed name and a Q{} name as a name in no namespace, which an implementation may ignore.
            string? namespaceName;
            if (option.NamespaceUri is not null)
            {
                namespaceName = option.NamespaceUri;
            }
            else if (option.Prefix.Length == 0)
            {
                namespaceName = level != XQueryVersion.V10 ? string.Empty : null;
            }
            else if (!builder.Namespaces.TryGetValue(option.Prefix, out namespaceName))
            {
                namespaceName = null;
            }

            if (namespaceName is null)
            {
                throw XQueryErrors.CreateException(
                    PrologErrorCodes.UnboundPrefix,
                    option.NamespaceUri is not null ? $"The option name '{option.LocalName}' is in no namespace."
                        : option.Prefix.Length == 0 ? $"The option name '{option.LocalName}' needs a prefix."
                        : $"The prefix '{option.Prefix}' of the option name is not declared.",
                    option.NameSpan.Offset,
                    option.NameSpan.Length
                );
            }

            options.Add(new XQueryOption(namespaceName, option.LocalName, option.Value));
            if (string.Equals(namespaceName, OutputDeclarationCheck.Namespace, StringComparison.Ordinal))
            {
                outputCheck?.Check(option);
                var written = option.NamespaceUri is null ? option.Prefix + ':' : "Q{" + option.NamespaceUri + '}';
                warnings.Add(
                    new PrologWarning(
                        $"The serialization option '{written}{option.LocalName}' is ignored; the engine does not serialize.",
                        option.Location
                    )
                );
            }
        }

        return (options, warnings);
    }
}
