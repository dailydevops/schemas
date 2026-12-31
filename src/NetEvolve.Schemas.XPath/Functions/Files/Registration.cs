namespace NetEvolve.Schemas.XPath.Functions.Files;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binary;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The registration file of the EXPath File Module 4.0: its module initializer stages <see cref="Register"/> into the default catalog (#123, AP8,
/// option B). The functions are in the namespace <c>http://expath.org/ns/file</c> and exist in XPath 4.0 only; no prefix is declared by default. Every function fails with <c>file:access-denied</c> unless the host sets <c>XPathEvaluationContext.FileAccess</c>.
/// </summary>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        System.ArgumentNullException.ThrowIfNull(builder);

        var path = new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne);
        var text = new XPathParameterType(XPathItemType.String, Occurrence.ZeroOrOne);
        var strings = new XPathParameterType(XPathItemType.String, Occurrence.ZeroOrMore);
        var flag = new XPathParameterType(XPathItemType.Boolean, Occurrence.ZeroOrOne);
        var integer = new XPathParameterType(XPathItemType.Integer, Occurrence.ZeroOrOne);
        var options = new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne);
        var items = new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore);
        var binary = BinaryArguments.Binary;

        // Paths and separators
        builder.Add(new FileFunction("dir-separator", 0, [], FilePaths.DirSeparator));
        builder.Add(new FileFunction("path-separator", 0, [], FilePaths.PathSeparator));
        builder.Add(new FileFunction("line-separator", 0, [], FilePaths.LineSeparator));
        builder.Add(new FileFunction("base-dir", 0, [], FilePaths.BaseDirectory));
        builder.Add(new FileFunction("current-dir", 0, [], FilePaths.BaseDirectory));
        builder.Add(new FileFunction("name", 1, [path], FilePaths.Name));
        builder.Add(new FileFunction("parent", 1, [path], FilePaths.Parent));
        builder.Add(new FileFunction("is-absolute", 1, [path], FilePaths.IsAbsolute));
        builder.Add(new FileFunction("resolve-path", 1, [path, text], FilePaths.ResolvePath));
        builder.Add(new FileFunction("path-to-uri", 1, [path], FilePaths.PathToUri));
        builder.Add(new FileFunction("path-to-native", 1, [path], FilePaths.PathToNative));

        // Questions about the file system
        builder.Add(new FileFunction("exists", 1, [path], FilePaths.Exists));
        builder.Add(new FileFunction("is-dir", 1, [path], FilePaths.IsDir));
        builder.Add(new FileFunction("is-file", 1, [path], FilePaths.IsFile));
        builder.Add(new FileFunction("size", 1, [path, flag], FilePaths.Size));
        builder.Add(new FileFunction("last-modified", 1, [path], FilePaths.LastModified));
        builder.Add(new FileFunction("list", 1, [path, flag, text], FilePaths.List));
        builder.Add(new FileFunction("children", 1, [path], FilePaths.Children));

        // Reading
        builder.Add(new FileFunction("read-binary", 1, [path, integer, integer], FileReading.ReadBinary));
        builder.Add(new FileFunction("read-text", 1, [path, options], FileReading.ReadText));
        builder.Add(new FileFunction("read-text-lines", 1, [path, options], FileReading.ReadTextLines));

        // Writing: each of these needs a write root as well
        builder.Add(new FileFunction("write-text", 2, [path, path, text], FileWriting.WriteText));
        builder.Add(new FileFunction("write-text-lines", 2, [path, strings, text], FileWriting.WriteTextLines));
        builder.Add(new FileFunction("write-binary", 2, [path, binary, integer], FileWriting.WriteBinary));
        builder.Add(new FileFunction("append-text", 2, [path, path, text], FileWriting.AppendText));
        builder.Add(new FileFunction("append-text-lines", 2, [path, strings, text], FileWriting.AppendTextLines));
        builder.Add(new FileFunction("append-binary", 2, [path, binary], FileWriting.AppendBinary));
        builder.Add(new FileFunction("create-dir", 1, [path], FileWriting.CreateDir));
        builder.Add(new FileFunction("delete", 1, [path, flag], FileWriting.Delete));

        // The functions of the second opt-in (XPathFileAccess.AllowExtendedFunctions): without it, every call is file:access-denied.
        builder.Add(new FileFunction("write", 2, [path, items, options], FileTrees.Write));
        builder.Add(new FileFunction("append", 2, [path, items, options], FileTrees.Append));
        builder.Add(new FileFunction("copy", 2, [path, path], FileTrees.Copy));
        builder.Add(new FileFunction("move", 2, [path, path], FileTrees.Move));
        builder.Add(new FileFunction("create-temp-dir", 0, [text, text, text], FileTrees.CreateTempDir));
        builder.Add(new FileFunction("create-temp-file", 0, [text, text, text], FileTrees.CreateTempFile));
        builder.Add(new FileFunction("descendants", 1, [path, options], FileTrees.Descendants));
        builder.Add(new FileFunction("list-roots", 0, [], FileTrees.ListRoots));
        builder.Add(new FileFunction("temp-dir", 0, [], FileTrees.TempDir));

        // Result types of the signatures; a function that is not listed keeps the default item()*.
        builder.Declare("dir-separator", "xs:string");
        builder.Declare("path-separator", "xs:string");
        builder.Declare("line-separator", "xs:string");
        builder.Declare("base-dir", "xs:string");
        builder.Declare("current-dir", "xs:string");
        builder.Declare("name", "xs:string");
        builder.Declare("parent", "xs:string?");
        builder.Declare("is-absolute", "xs:boolean");
        builder.Declare("resolve-path", "xs:string");
        builder.Declare("path-to-uri", "xs:anyURI");
        builder.Declare("path-to-native", "xs:string");
        builder.Declare("exists", "xs:boolean");
        builder.Declare("is-dir", "xs:boolean");
        builder.Declare("is-file", "xs:boolean");
        builder.Declare("size", "xs:integer");
        builder.Declare("last-modified", "xs:dateTime");
        builder.Declare("list", "xs:string*");
        builder.Declare("children", "xs:string*");
        builder.Declare("read-binary", "xs:base64Binary");
        builder.Declare("read-text", "xs:string");
        builder.Declare("read-text-lines", "xs:string*");
        foreach (
            var name in new[]
            {
                "write-text",
                "write-text-lines",
                "write-binary",
                "append-text",
                "append-text-lines",
                "append-binary",
                "create-dir",
                "delete",
                "write",
                "append",
                "copy",
                "move",
            }
        )
        {
            builder.Declare(name, "empty-sequence()");
        }

        builder.Declare("create-temp-dir", "xs:string");
        builder.Declare("create-temp-file", "xs:string");
        builder.Declare("descendants", "xs:string*");
        builder.Declare("list-roots", "xs:string*");
        builder.Declare("temp-dir", "xs:string");
    }
}
