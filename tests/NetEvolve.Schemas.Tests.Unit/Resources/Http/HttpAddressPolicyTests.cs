namespace NetEvolve.Schemas.Tests.Unit.Resources.Http;

using System.Net;
using NetEvolve.Schemas.Resources.Http;

internal sealed class HttpAddressPolicyTests
{
    [Test]
    [Arguments("127.0.0.1")]
    [Arguments("127.255.255.254")]
    [Arguments("0.0.0.0")]
    [Arguments("0.1.2.3")]
    [Arguments("10.0.0.1")]
    [Arguments("172.16.0.1")]
    [Arguments("172.31.255.255")]
    [Arguments("192.168.1.1")]
    [Arguments("169.254.169.254")]
    [Arguments("100.64.0.1")]
    [Arguments("100.127.255.255")]
    [Arguments("192.0.0.8")]
    [Arguments("198.18.0.1")]
    [Arguments("198.19.255.255")]
    [Arguments("224.0.0.1")]
    [Arguments("240.0.0.1")]
    [Arguments("255.255.255.255")]
    [Arguments("::1")]
    [Arguments("::")]
    [Arguments("fe80::1")]
    [Arguments("febf::1")]
    [Arguments("fc00::1")]
    [Arguments("fd12:3456::1")]
    [Arguments("fec0::1")]
    [Arguments("ff02::1")]
    [Arguments("::ffff:127.0.0.1")]
    [Arguments("::ffff:10.1.2.3")]
    [Arguments("64:ff9b::7f00:1")]
    [Arguments("64:ff9b::a00:1")]
    [Arguments("::1.2.3.4")]
    [Arguments("::2")]
    public async Task IsRestricted_NonPublicAddress_ReturnsTrue(string address) =>
        await Assert.That(HttpAddressPolicy.IsRestricted(IPAddress.Parse(address))).IsTrue();

    [Test]
    [Arguments("8.8.8.8")]
    [Arguments("93.184.216.34")]
    [Arguments("172.15.255.255")]
    [Arguments("172.32.0.1")]
    [Arguments("100.63.255.255")]
    [Arguments("100.128.0.1")]
    [Arguments("198.17.255.255")]
    [Arguments("198.20.0.1")]
    [Arguments("223.255.255.255")]
    [Arguments("2606:4700:4700::1111")]
    [Arguments("2001:db8::1")]
    [Arguments("::ffff:8.8.8.8")]
    [Arguments("64:ff9b::808:808")]
    [Arguments("64:ff9b:1::1")]
    [Arguments("169.253.1.1")]
    [Arguments("192.0.1.1")]
    [Arguments("192.1.0.1")]
    [Arguments("100.1.0.1")]
    [Arguments("172.1.0.1")]
    [Arguments("198.1.0.1")]
    [Arguments("fe00::1")]
    [Arguments("fb00::1")]
    public async Task IsRestricted_PublicAddress_ReturnsFalse(string address) =>
        await Assert.That(HttpAddressPolicy.IsRestricted(IPAddress.Parse(address))).IsFalse();

    [Test]
    public async Task IsRestricted_Null_Throws() =>
        await Assert.That(() => HttpAddressPolicy.IsRestricted(null!)).Throws<System.ArgumentNullException>();
}
