namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

/// <summary>
/// The names that the operating system itself has for an open file and for a directory: links, short names, and substituted drives resolved. The
/// base class library has no such call, so this asks Windows, Linux, and macOS directly.
/// </summary>
internal static class HandlePath
{
    private const int Capacity = 32_768;

    private static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
    private static readonly bool IsLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

    /// <summary>
    /// Refuses an open file that does not lie below the root: a link that appeared below the root after the path was checked is caught before the
    /// content is touched. Windows and Linux only; a name that cannot be determined there is a refusal. Other platforms have no check.
    /// </summary>
    internal static void Verify(FileStream stream, string root)
    {
        if (!IsWindows && !IsLinux)
        {
            return;
        }

        var file = IsWindows
            ? FinalName(stream.SafeFileHandle)
            : LinkTarget("/proc/self/fd/" + stream.SafeFileHandle.DangerousGetHandle().ToInt64());
        var real = Canonical(root);
        if (file is null || real is null || !IsWithin(file, real, StringComparison.Ordinal))
        {
            throw FileErrors.Denied("the opened file is not below the root.");
        }
    }

    /// <summary>Gets the resolved name of an existing file or directory; <see langword="null"/> when there is none to be had.</summary>
    internal static string? Canonical(string path)
    {
        if (IsWindows)
        {
            // No access rights, everything shared, an existing entry; the backup semantics flag is what opens a directory.
            using var handle = CreateFile(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            return handle.IsInvalid ? null : FinalName(handle);
        }

        var resolved = new byte[Capacity];
        return RealPath(Native(path), resolved) == IntPtr.Zero
            ? null
            : Encoding.UTF8.GetString(resolved, 0, Array.IndexOf(resolved, (byte)0));
    }

    /// <summary>Whether the path is the directory or lies below it, compared as whole segments.</summary>
    internal static bool IsWithin(string path, string directory, StringComparison comparison)
    {
        var prefix =
            directory[directory.Length - 1] == Path.DirectorySeparatorChar
                ? directory
                : directory + Path.DirectorySeparatorChar;
        return string.Equals(path, directory, comparison) || path.StartsWith(prefix, comparison);
    }

    private static string? FinalName(SafeFileHandle handle)
    {
        var buffer = new char[Capacity];
        var length = GetFinalPathNameByHandle(handle, buffer, Capacity, 0);
        return length is > 0 and < Capacity ? new string(buffer, 0, (int)length) : null;
    }

    private static string? LinkTarget(string link)
    {
        var buffer = new byte[Capacity];
        var length = ReadLink(Native(link), buffer, (IntPtr)Capacity).ToInt64();
        return length is > 0 and < Capacity ? Encoding.UTF8.GetString(buffer, 0, (int)length) : null;
    }

    private static byte[] Native(string path) => Encoding.UTF8.GetBytes(path + "\0");

#pragma warning disable SYSLIB1054 // LibraryImport needs unsafe code and does not exist for netstandard2.0.
    [DllImport("kernel32", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeFileHandle CreateFile(
        string name,
        uint access,
        uint share,
        IntPtr security,
        uint disposition,
        uint flags,
        IntPtr template
    );

    [DllImport("kernel32", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetFinalPathNameByHandle(
        SafeFileHandle handle,
        [Out] char[] path,
        uint size,
        uint flags
    );

    [DllImport("libc", EntryPoint = "realpath")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern IntPtr RealPath(byte[] path, [Out] byte[] resolved);

    [DllImport("libc", EntryPoint = "readlink")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern IntPtr ReadLink(byte[] path, [Out] byte[] buffer, IntPtr size);
#pragma warning restore SYSLIB1054
}
