namespace NetEvolve.Schemas.XPath.Functions.Math;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the math group: its module initializer stages <see cref="Register"/> into the default catalog (#123, AP8,
/// option B), so no shared list names the group. The group holds the 14 functions of the <c>math</c> namespace that XPath 3.0 and 3.1 define, and the four that XPath 4.0 adds (<c>math:e</c>, <c>math:sinh</c>,
/// <c>math:cosh</c>, and <c>math:tanh</c>).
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
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new MathFunction("pi", 0, false, static (_, _) => System.Math.PI));
        builder.Add(new MathFunction("exp", 1, true, static (x, _) => System.Math.Exp(x)));
        builder.Add(new MathFunction("exp10", 1, true, static (x, _) => Pow(10, x)));
        builder.Add(new MathFunction("log", 1, true, static (x, _) => System.Math.Log(x)));
        builder.Add(new MathFunction("log10", 1, true, static (x, _) => System.Math.Log10(x)));
        builder.Add(new MathFunction("pow", 2, true, static (x, y) => Pow(x, y)));
        builder.Add(new MathFunction("sqrt", 1, true, static (x, _) => System.Math.Sqrt(x)));
        builder.Add(new MathFunction("sin", 1, true, static (x, _) => FdLibm.Sin(x)));
        builder.Add(new MathFunction("cos", 1, true, static (x, _) => FdLibm.Cos(x)));
        builder.Add(new MathFunction("tan", 1, true, static (x, _) => FdLibm.Tan(x)));
        builder.Add(new MathFunction("asin", 1, true, static (x, _) => System.Math.Asin(x)));
        builder.Add(new MathFunction("acos", 1, true, static (x, _) => System.Math.Acos(x)));
        builder.Add(new MathFunction("atan", 1, true, static (x, _) => System.Math.Atan(x)));
        builder.Add(new MathFunction("atan2", 2, false, static (y, x) => System.Math.Atan2(y, x)));

        // Functions and Operators 4.0 adds these four; XPath 3.1 and lower do not see them.
        builder.Add(new MathFunction("e", 0, false, static (_, _) => System.Math.E, XPathVersionMask.V40));
        builder.Add(new MathFunction("sinh", 1, true, static (x, _) => System.Math.Sinh(x), XPathVersionMask.V40));
        builder.Add(new MathFunction("cosh", 1, true, static (x, _) => System.Math.Cosh(x), XPathVersionMask.V40));
        builder.Add(new MathFunction("tanh", 1, true, static (x, _) => System.Math.Tanh(x), XPathVersionMask.V40));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("pi", "xs:double");
        builder.Declare("acos", "xs:double?");
        builder.Declare("asin", "xs:double?");
        builder.Declare("atan", "xs:double?");
        builder.Declare("cos", "xs:double?");
        builder.Declare("exp", "xs:double?");
        builder.Declare("exp10", "xs:double?");
        builder.Declare("log", "xs:double?");
        builder.Declare("log10", "xs:double?");
        builder.Declare("sin", "xs:double?");
        builder.Declare("sqrt", "xs:double?");
        builder.Declare("tan", "xs:double?");
        builder.Declare("pow", "xs:double?");
        builder.Declare("atan2", "xs:double");
        builder.Declare("e", "xs:double");
        builder.Declare("sinh", "xs:double?");
        builder.Declare("cosh", "xs:double?");
        builder.Declare("tanh", "xs:double?");
    }

    /// <summary>
    /// <see cref="System.Math.Pow(double, double)"/> with the IEEE special cases fixed, so that <c>pow(1, NaN)</c> and <c>pow(-1, ±INF)</c> give 1 on
    /// every target framework (Functions and Operators 3.1, 4.8.5).
    /// </summary>
    internal static double Pow(double x, double y)
    {
        if (x == 1d || y == 0d)
        {
            return 1d;
        }

        if (x == -1d && double.IsInfinity(y))
        {
            return 1d;
        }

        return System.Math.Pow(x, y);
    }
}
