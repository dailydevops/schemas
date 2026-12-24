namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// Runs a case of a W3C QT3 set through the XQuery entry. The expected result is the string value (<c>=</c>) or the error code (<c>!</c>)
/// of the catalog, as in the other QT3 selections of this project.
/// </summary>
internal static class PrologQt3Check
{
    public static (string Value, string Code) Expected(string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);

        return expected[0] == '!' ? (string.Empty, expected[1..]) : (expected[1..], string.Empty);
    }

    public static (string Value, string Code) Actual(string query) => Run(query);
}
