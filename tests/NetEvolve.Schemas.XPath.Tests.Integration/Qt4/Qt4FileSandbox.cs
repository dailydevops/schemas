namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The private directories behind the <c>expath-file</c> cases: one fresh temporary directory per test run, with a directory of its own for
/// every case that holds a copy of the sandpit of the test set. The directory of the case is the only read root and the only write root, and the copy inside it is the base directory of
/// the case, with the extended functions (copy, move, temporary files, tree walks) enabled inside it, so neither the suite nor any other directory is ever written. The run directory is deleted at process exit.
/// </summary>
internal static class Qt4FileSandbox
{
    private static readonly Lazy<string> RunDirectory = new(
        CreateRunDirectory,
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    /// <summary>Creates a new sandbox and the policy that grants it.</summary>
    /// <param name="sandpit">The sandpit directory to copy; the sandbox stays empty when it does not exist.</param>
    /// <returns>The policy.</returns>
    public static XPathFileAccess Create(string sandpit)
    {
        var root = Directory.CreateDirectory(Path.Combine(RunDirectory.Value, Guid.NewGuid().ToString("N"))).FullName;
        var directory = Directory.CreateDirectory(Path.Combine(root, "sandpit")).FullName;
        if (Directory.Exists(sandpit))
        {
            Copy(new DirectoryInfo(sandpit), directory);
        }

        // The roots are the directory of the case, which holds nothing but the copy, so the base directory is no root itself.
        return new XPathFileAccess([root], [root], directory).WithExtendedFunctions();
    }

    // Plain files and directories only: a link of the suite is not followed.
    private static void Copy(DirectoryInfo source, string target)
    {
        foreach (var entry in source.EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget is not null)
            {
                continue;
            }

            var destination = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo directory)
            {
                _ = Directory.CreateDirectory(destination);
                Copy(directory, destination);
            }
            else
            {
                _ = ((FileInfo)entry).CopyTo(destination);
            }
        }
    }

    private static string CreateRunDirectory()
    {
        var directory = Directory.CreateTempSubdirectory("qt4-file-").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A temporary directory that stays behind does no harm to a result.
            }
        };
        return directory;
    }
}
