namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary>
/// The managed BLAKE3 of <c>fn:hash</c> against digests of the reference implementation (the <c>blake3</c> package, version 1.0.12) for
/// the input of the official test vectors: the octet <c>i mod 251</c> at position <c>i</c>. The lengths cross every boundary of the algorithm:
/// block (64), chunk (1,024), and the shapes of the tree above one chunk.
/// </summary>
public class Blake3Tests
{
    [Test]
    [Arguments(0, "AF1349B9F5F9A1A6A0404DEA36DCC9499BCB25C9ADC112B7CC9A93CAE41F3262")]
    [Arguments(1, "2D3ADEDFF11B61F14C886E35AFA036736DCD87A74D27B5C1510225D0F592E213")]
    [Arguments(63, "E9BC37A594DAAD83BE9470DF7F7B3798297C3D834CE80BA85D6E207627B7DB7B")]
    [Arguments(64, "4EED7141EA4A5CD4B788606BD23F46E212AF9CACEBACDC7D1F4C6DC7F2511B98")]
    [Arguments(1023, "10108970EEDA3EB932BAAC1428C7A2163B0E924C9A9E25B35BBA72B28F70BD11")]
    [Arguments(1024, "42214739F095A406F3FC83DEB889744AC00DF831C10DAA55189B5D121C855AF7")]
    [Arguments(1025, "D00278AE47EB27B34FAECF67B4FE263F82D5412916C1FFD97C8CB7FB814B8444")]
    [Arguments(2048, "E776B6028C7CD22A4D0BA182A8BF62205D2EF576467E838ED6F2529B85FBA24A")]
    [Arguments(2049, "5F4D72F40D7A5F82B15CA2B2E44B1DE3C2EF86C426C95C1AF0B6879522563030")]
    [Arguments(3073, "7124B49501012F81CC7F11CA069EC9226CECB8A2C850CFE644E327D22D3E1CD3")]
    [Arguments(5120, "9CADC15FED8B5D854562B26A9536D9707CADEDA9B143978F319AB34230535833")]
    [Arguments(31744, "62B6960E1A44BCC1EB1A611A8D6235B6B4B78F32E7ABC4FB4C6CDCCE94895C47")]
    [Arguments(102400, "BC3E3D41A1146B069ABFFAD3C0D44860CF664390AFCE4D9661F7902E7943E085")]
    public async Task Hash_MatchesTheReferenceImplementation(
        int length,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var input = new byte[length];
        for (var i = 0; i < input.Length; i++)
        {
            input[i] = (byte)(i % 251);
        }

        await Assert.That(Convert.ToHexString(Blake3.Hash(input))).IsEqualTo(expected);
    }
}
