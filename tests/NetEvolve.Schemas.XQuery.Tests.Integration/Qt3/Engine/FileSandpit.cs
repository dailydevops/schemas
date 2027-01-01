namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using System.Collections.Concurrent;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The file access of one case of an EXPath file test set under XQuery 4.0: a private temporary directory that holds a copy of the sandpit directory
/// of the environment, granted as the only read and write root and as the base directory, with the extended functions of the file module enabled inside it. The copy lives until the process ends; the sandpit of the suite is never
/// written, and no other case gets a file access policy (file access stays denied by default).
/// </summary>
internal sealed class FileSandpit : IDisposable
{
    // The query of a case and every assertion of it are separate evaluations that see the same files, so the copy belongs to the case, not to one
    // evaluation. The engine has no end-of-case call, so the copies go with the process; a run creates one small directory per case of the file test sets.
    private static readonly ConcurrentDictionary<string, Lazy<FileSandpit?>> Copies = new(StringComparer.Ordinal);

    private const string TestSetPrefix = "file-";

    private readonly string _directory;

    static FileSandpit() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            foreach (var copy in Copies.Values)
            {
                if (copy.IsValueCreated)
                {
                    copy.Value?.Dispose();
                }
            }
        };

    private FileSandpit(string directory, XPathFileAccess policy)
    {
        _directory = directory;
        Policy = policy;
    }

    /// <summary>Gets the policy that grants the private directory.</summary>
    public XPathFileAccess Policy { get; }

    /// <summary>Gets the sandpit of a case; the query and the assertions of the case get the same one.</summary>
    /// <param name="testCase">The case.</param>
    /// <param name="level">The language level of the run.</param>
    /// <param name="suiteRoot">The directory of the suite; a sandpit that is not below it is not copied.</param>
    /// <param name="testSetFile">The test-set file of the case.</param>
    /// <returns>The sandpit, or <see langword="null"/> for a case that is not a case of an XQuery 4.0 file test set.</returns>
    public static FileSandpit? TryCreate(Qt3Case testCase, XQueryVersion level, string suiteRoot, string testSetFile)
    {
        if (level != XQueryVersion.V40 || !testCase.TestSet.StartsWith(TestSetPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        // The suite root belongs to the key, because a test of the runner builds its own suite with the same case names.
        return Copies
            .GetOrAdd($"{suiteRoot}\n{testCase.TestSet}/{testCase.Name}", _ => new Lazy<FileSandpit?>(() =>
                Create(testCase, suiteRoot, testSetFile)
            ))
            .Value;
    }

    private static FileSandpit Create(Qt3Case testCase, string suiteRoot, string testSetFile)
    {
        var directory = Directory.CreateTempSubdirectory("qt4-sandpit-").FullName;
        try
        {
            if (
                CaseEnvironmentElements.SandpitOf(
                    CaseEnvironmentElements.Of(suiteRoot, testSetFile, testCase.Name),
                    suiteRoot
                ) is
                { } source
            )
            {
                Copy(source, directory);
            }

            // The extended functions (file:write, file:append, file:copy, file:move, file:descendants, the temporary names) stay inside the same
            // private directory; the cases of the file test sets call them, and no other case gets a policy at all.
            return new FileSandpit(
                directory,
                new XPathFileAccess([directory], [directory], directory).WithExtendedFunctions()
            );
        }
        catch
        {
            Delete(directory);
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose() => Delete(_directory);

    // Plain files and directories only: a link of the suite is not followed.
    private static void Copy(string source, string target)
    {
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget is not null)
            {
                continue;
            }

            var destination = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo directory)
            {
                _ = Directory.CreateDirectory(destination);
                Copy(directory.FullName, destination);
            }
            else
            {
                File.Copy(entry.FullName, destination);
            }
        }
    }

    private static void Delete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A temporary directory that stays behind does no harm to the result of the case.
        }
    }
}
