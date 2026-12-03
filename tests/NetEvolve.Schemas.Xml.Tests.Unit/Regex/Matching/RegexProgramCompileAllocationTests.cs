namespace NetEvolve.Schemas.Xml.Tests.Unit.Regex.Matching;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Compiling a parsed tree copies neither the nodes of the tree nor its character sets, and the caches of the counted-repeat
/// analysis come from the array pool, so the allocation of a compilation is the program itself.
/// </summary>
public class RegexProgramCompileAllocationTests
{
    private const string Uuid = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";

    [Test]
    public async Task TryCompile_OfAPatternWithCountedRepeats_AllocatesLittleBeyondTheProgram()
    {
        var syntax = new RegexSyntax(RegexDialect.Xsd, NameEdition.Xml10FifthEdition);
        var tree = RegexParser.Parse(Uuid.AsSpan(), syntax).Tree!;
        for (var i = 0; i < 3; i++)
        {
            _ = RegexProgram.TryCompile(tree, out _);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        var error = RegexProgram.TryCompile(tree, out var program);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        await Assert.That(error).IsEqualTo(RegexError.None);
        await Assert.That(program).IsNotNull();
        await Assert.That(allocated).IsLessThan(3_800L);
    }
}
