namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Xslt.Registry;

/// <summary>
/// The registration file of the context item instructions: its module initializer stages <see cref="Register"/> into the shared
/// catalog (design #150 EP-10, option A). The folder registers <c>xsl:global-context-item</c>, a declaration.
/// </summary>
internal static class Registration
{
    // Decision (#150, maintainer approval of 2026-11-17, point 2): registration through a module initializer, as the other folders do.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => XsltRegistryCatalog.Shared.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the instructions of the folder.</summary>
    /// <param name="builder">The registry builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A name is already registered.</exception>
    internal static void Register(XsltRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new XsltGlobalContextItemInstruction());
    }
}
