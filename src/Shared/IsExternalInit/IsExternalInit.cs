#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>
/// Polyfill: the compiler reads it by name for an <see langword="init"/> accessor. Only a project with such a property compiles this file.
/// </summary>
internal static class IsExternalInit;
#endif
