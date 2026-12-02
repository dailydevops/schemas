namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;

/// <summary>The options of the compile entry point (DEF-10, issue #22): safe defaults and checked limits.</summary>
public class SchematronCompileOptionsTests
{
    [Test]
    public async Task Defaults_DisableDynamicEvaluationAndBoundTheLimits()
    {
        var options = new SchematronCompileOptions();

        await Assert.That(options.AllowDynamicEvaluation).IsFalse();
        await Assert
            .That(options.MaxDynamicExpressionLength)
            .IsEqualTo(SchematronCompileOptions.DefaultMaxDynamicExpressionLength);
        await Assert
            .That(options.MaxCompiledExpressionCache)
            .IsEqualTo(SchematronCompileOptions.DefaultMaxCompiledExpressionCache);
        await Assert.That(SchematronCompileOptions.Default.AllowDynamicEvaluation).IsFalse();
    }

    [Test]
    public async Task Constructor_KeepsTheValues()
    {
        var options = new SchematronCompileOptions(true, 10, 3);

        await Assert.That(options.AllowDynamicEvaluation).IsTrue();
        await Assert.That(options.MaxDynamicExpressionLength).IsEqualTo(10);
        await Assert.That(options.MaxCompiledExpressionCache).IsEqualTo(3);
    }

    [Test]
    public async Task Constructor_ExpressionLengthBelowOne_Throws() =>
        await Assert
            .That(() => new SchematronCompileOptions(maxDynamicExpressionLength: 0))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Constructor_ExpressionLengthAboveTheCeiling_Throws() =>
        await Assert
            .That(() =>
                new SchematronCompileOptions(
                    maxDynamicExpressionLength: SchematronCompileOptions.MaxDynamicExpressionLengthCeiling + 1
                )
            )
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Constructor_CacheBelowOne_Throws() =>
        await Assert
            .That(() => new SchematronCompileOptions(maxCompiledExpressionCache: 0))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task Constructor_CacheAboveTheCeiling_Throws() =>
        await Assert
            .That(() =>
                new SchematronCompileOptions(
                    maxCompiledExpressionCache: SchematronCompileOptions.MaxCompiledExpressionCacheCeiling + 1
                )
            )
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task EntryPoint_NullOptions_Throws() =>
        await Assert
            .That(() => SchemaValidator.ForSchematron("<schema/>".AsSpan(), null, null!))
            .Throws<ArgumentNullException>();

    [Test]
    public async Task EntryPoint_OptionsOverloads_MirrorTheFiveSourceKindsWithARequiredOptionsParameter()
    {
        var overloads = typeof(SchematronSchemaValidatorExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method =>
                string.Equals(method.Name, "ForSchematron", StringComparison.Ordinal)
                && method.GetParameters().Length == 3
            )
            .ToArray();

        await Assert.That(overloads.Length).IsEqualTo(5);
        foreach (var overload in overloads)
        {
            var parameters = overload.GetParameters();
            await Assert.That(parameters[1].Name).IsEqualTo("systemId");
            await Assert.That(parameters[1].IsOptional).IsFalse();
            await Assert.That(parameters[2].Name).IsEqualTo("options");
            await Assert.That(parameters[2].ParameterType).IsEqualTo(typeof(SchematronCompileOptions));
            await Assert.That(parameters[2].IsOptional).IsFalse();
        }
    }
}
