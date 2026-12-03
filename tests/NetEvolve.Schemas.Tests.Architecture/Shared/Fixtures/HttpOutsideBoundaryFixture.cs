namespace NetEvolve.Schemas.Tests.Architecture.Shared.Fixtures;

/// <summary>Violating fixture: uses a System.Net.Http type outside the one namespace that may.</summary>
internal static class HttpOutsideBoundaryFixture
{
    public static System.Net.Http.HttpClient? Client { get; set; }
}
