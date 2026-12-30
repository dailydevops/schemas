namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.SchemaValidation;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// <c>fn:xsd-validator</c> without a validator of the host (Functions and Operators 4.0, qt4cg/qtspecs commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): the registration, the option map, and FODC0009 when the host cannot validate. The validation
/// itself is tested with a real validator in the XSD package.
/// </summary>
public class XsdValidatorFunctionTests
{
    private static string Error(string expression) => ArrayFixture.Code(expression, XPathVersion.V40);

    [Test]
    [Arguments(0, true)]
    [Arguments(1, true)]
    [Arguments(2, false)]
    public async Task Registry_ResolvesInXPath40Only(int arity, bool registered, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("xsd-validator", arity, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("xsd-validator", arity, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("xsd-validator", arity, out _, XPathVersion.V31)).IsFalse();
        await Assert
            .That(Delta3Harness.TryResolve("xsd-validator", arity, out _, XPathVersion.V40))
            .IsEqualTo(registered);
    }

    [Test]
    [Arguments("xsd-validator()")]
    [Arguments("xsd-validator({})")]
    [Arguments("xsd-validator({ 'validation-mode': 'lax' })")]
    public async Task WithoutAValidatorOfTheHost_IsFodc0009(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo("FODC0009");
    }

    [Test]
    [Arguments("xsd-validator(1)")]
    [Arguments("xsd-validator({ 'unknown': 1 })")]
    [Arguments("xsd-validator({ 1: 1 })")]
    [Arguments("xsd-validator({ 'trust-external': 'maybe' })")]
    [Arguments("xsd-validator({ 'trust-external': (true(), false()) })")]
    [Arguments("xsd-validator({ 'use-imported-schema': 1 })")]
    [Arguments("xsd-validator({ 'validation-mode': 'bogus' })")]
    [Arguments("xsd-validator({ 'validation-mode': 'by-type' })")]
    [Arguments("xsd-validator({ 'validation-mode': 5 })")]
    [Arguments("xsd-validator({ 'schema': 1 })")]
    [Arguments("xsd-validator({ 'schema': parse-xml('<a/>')/* })")]
    [Arguments("xsd-validator({ 'xsd-version': 'one' })")]
    [Arguments("xsd-validator({ 'type': 'xs:int' })")]
    [Arguments("xsd-validator({ 'schema-location': 1 })")]
    public async Task InvalidOptions_AreTypeErrorsBeforeTheValidatorIsAsked(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task AnOptionKeyInANamespace_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error("xsd-validator({ QName('urn:x', 'x:vendor'): 1 })")).IsEqualTo("FODC0009");
    }
}
