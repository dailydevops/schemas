namespace NetEvolve.Schemas.Schematron;

/// <summary>The rules of a relative result document path (#2717): anything that is not plainly relative is refused, never normalized.</summary>
internal static class ResultDocumentPath
{
    /// <summary>Returns why <paramref name="path"/> is refused, or <see langword="null"/> when it is a plain relative path.</summary>
    internal static string? Check(string path)
    {
        foreach (var c in path)
        {
            // A percent sign is refused as a whole, so no encoded form of a refused character gets through.
            if (char.IsControl(c) || c is '\\' or ':' or '%' or '?' or '#')
            {
                return "The result document path has a character that is not allowed.";
            }
        }

        foreach (var segment in path.Split('/'))
        {
            if (segment is "" or "." or "..")
            {
                return "The result document path is not a plain relative path.";
            }
        }

        return null;
    }
}
