# NetEvolve.Schemas.XPath

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.XPath.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XPath/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.XPath.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XPath/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

An XPath engine for .NET that compiles an expression once and evaluates it against documents of `NetEvolve.Schemas.Xml`. It implements XPath 2.0 and XPath 1.0 compatibility mode, denies external resources by default, and bounds every evaluation. It is the expression engine behind `NetEvolve.Schemas.Schematron`, and it is usable on its own.

## Features

- Compiled, immutable expressions - compile once with `XPathExpression.Compile` or `TryCompile`, evaluate many times with `Evaluate` or `TryEvaluate`; use `EvaluateBoolean` or `TryEvaluateBoolean` when only the effective boolean value of a test is needed
- XPath 2.0 (Second Edition) - the language and the function library, measured against the W3C QT3 test suite, see [Conformance](#conformance)
- XPath 1.0 compatibility mode - a switch of the static context, see [XPath 1.0 compatibility mode](#xpath-10-compatibility-mode)
- Variables and host functions - bind values on the evaluation context and register your own functions on the static context
- Deny-by-default resources - `fn:doc` and the text functions reach nothing unless a resolver is set
- Bounded evaluation - limits for recursion depth, sequence size, range size, string length, integer width, and decimal scale, see [Evaluation limits](#evaluation-limits)
- XPath 3.0, 3.1, and parts of 4.0 behind a version gate - the syntax and function library exist, and the public entry does not open the gate yet, see [Limitations](#limitations)

## Installation

### NuGet Package Manager

```powershell
Install-Package NetEvolve.Schemas.XPath
```

### .NET CLI

```bash
dotnet add package NetEvolve.Schemas.XPath
```

### PackageReference

```xml
<PackageReference Include="NetEvolve.Schemas.XPath" Version="x.y.z" />
```

`x.y.z` stands for a released version; the available versions are listed on the [package page on nuget.org](https://www.nuget.org/packages/NetEvolve.Schemas.XPath).

## Quick Start

`XPathExpression.Compile` parses and compiles the expression and throws `XPathException` for a static error. An `XPathEvaluationContext` carries the context item, the variables, and the resolver of one evaluation; `Evaluate` returns the result as an `XdmSequence`. A document is an `XmlDocumentTree` of `NetEvolve.Schemas.Xml`, wrapped in an `XPathNode`.

The samples in this readme need these namespaces:

```
using System;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
```

```csharp
var order = new XPathNode(
    XmlDocumentLoader.Load("""<order><line price="10"/><line price="15"/></order>""".AsSpan()).Document
);
var expression = XPathExpression.Compile("sum(/order/line/@price)");

using var context = new XPathEvaluationContext();
context.SetContextItem(XdmItem.FromNode(order));
var result = expression.Evaluate(context);
```

Here `result` holds one item, the `xs:double` 25. Read an item with `TryGetDouble`, `TryGetInteger`, `TryGetString`, `TryGetBoolean`, or `TryGetNode`. `XdmSequence.CopyTo(Span<XdmItem>)` copies the items in order into a destination that holds at least `Count` items; a shorter destination throws `ArgumentOutOfRangeException`, which is an `ArgumentException`.

## Usage

### Compile without exceptions

`TryCompile` returns an `XPathCompileResult` and never throws for the expression: `Success` tells the outcome, `Expression` is the compiled expression or `null`, and `Diagnostic` holds the error code, the kind, the message, and the position.

```csharp
var compiled = XPathExpression.TryCompile("1 +");
```

Here `compiled.Success` is `false` and `compiled.Diagnostic.Code` is `XPST0003`. `TryCompile` accepts a `string` or a `ReadOnlySpan<char>`; `Compile` accepts a `string`.

### Variables

A variable is declared on the static context, with `WithVariable`, and bound on every evaluation context, with `Variables.Set`. Rebinding between evaluations is cheap; the compiled expression is not touched. `TryEvaluate` returns an `XPathResult` with a status instead of throwing for a dynamic error. `EvaluateBoolean` returns the effective boolean value of the result, without building the result sequence where the value is known earlier (a path test stops at its first node); it raises the errors of `Evaluate` and `FORG0006` for a value without an effective boolean value, and `TryEvaluateBoolean` reports them as a status and a diagnostic.

```csharp
var order = new XPathNode(
    XmlDocumentLoader.Load("""<order><line price="10"/><line price="15"/></order>""".AsSpan()).Document
);
var limit = new XPathQName(string.Empty, "limit");
var statics = XPathStaticContext.Default.ToBuilder().WithVariable(limit).Build();
var expression = XPathExpression.Compile("count(/order/line[@price > $limit])", statics);

using var context = new XPathEvaluationContext();
context.SetContextItem(XdmItem.FromNode(order));
context.Variables.Set(limit, XdmItem.FromInteger(12));
var result = expression.TryEvaluate(context);
```

Here `result.Status` is `Ok` and `result.Value` holds the integer 1. An unbound variable is the dynamic error `XPDY0002`.

### Host functions

A host function derives from `XPathHostFunction`: it names itself with an `XPathQName`, states its minimum and maximum arity, and reads its arguments from the `XPathFunctionCall`. It sets `Result` and returns `Ok`, or sets `Diagnostic` and returns `Error`. A function must be stateless or thread-safe, because compiled expressions are shared. `WithFunction` registers one function and `WithLibrary` registers an `XPathFunctionLibrary`; a later layer wins over an earlier one, and every host layer wins over the built-in library.

A host function may override `DeclaredResultType` to declare its static result type as an `XPathHostResultType` (item type and occurrence). The static signature of the function, for example the one of a named function reference, then reports that type instead of the default `item()*`, which later static typing relies on. The declaration is a promise that the engine does not check against the value `Invoke` returns.

```csharp
internal sealed class DoubleFunction() : XPathHostFunction(new XPathQName("urn:example:app", "double"), 1, 1)
{
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.Count != 1 || !argument[0].TryGetInteger(out var value))
        {
            invocation.Diagnostic = XPathDiagnostic.Create(new XPathErrorCode("urn:example:app", "APP0001"));
            return XPathEvaluationStatus.Error;
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromInteger(value * 2));
        return XPathEvaluationStatus.Ok;
    }
}
```

```csharp
var statics = XPathStaticContext
    .Default.ToBuilder()
    .WithNamespace("app", "urn:example:app")
    .WithFunction(new DoubleFunction())
    .Build();
var expression = XPathExpression.Compile("app:double(21)", statics);

using var context = new XPathEvaluationContext();
var result = expression.TryEvaluate(context);
```

Here `result.Value` holds the integer 42. A call with an argument that is no single integer fails with the code `{urn:example:app}APP0001`.

A function can declare its parameters by overriding `DeclaredParameters` with a list of `XPathHostParameter` values, each with a name, an `XPathHostItemType`, and an `XPathHostOccurrence`. The engine then applies the function conversion rules to every argument (atomization, the cast of `xs:untypedAtomic`, numeric and URI promotion, `XPTY0004` for a mismatch) before `Invoke` runs. The last parameter applies to further arguments of a variadic function; the count lies within the arity range, otherwise `Compile` throws `InvalidOperationException`. For example, `[new XPathHostParameter("value", XPathHostItemType.Integer)]` declares one required integer.

The limits of host functions are listed under [Limitations](#limitations).

### XPath 1.0 compatibility mode

`WithXPath10Compatibility(true)` on the static context compiles the expression in the compatibility mode of XPath 2.0 (Appendix I): the first item of a sequence is used where one item is expected, and operands and function arguments convert to numbers and strings by the XPath 1.0 rules. The Schematron query bindings `xslt` and `xpath` use this mode. The mode follows XPath 2.0, so the incompatibilities listed in Appendix I.1 remain; the [rules and the known differences](https://github.com/dailydevops/schemas/blob/main/src/NetEvolve.Schemas.XPath/Compatibility/README.md) are documented beside the code.

```csharp
var compatible = XPathStaticContext.Default.ToBuilder().WithXPath10Compatibility(true).Build();
var expression = XPathExpression.Compile("'3' + 4", compatible);

using var context = new XPathEvaluationContext();
var result = expression.Evaluate(context);
```

Here `result` holds the `xs:double` 7; without the mode the same expression is the type error `XPTY0004`.

### XPathNavigator

The namespace `NetEvolve.Schemas.XPath.Interop` connects the library tree with `System.Xml.XPath`, in both directions.

**Tree to navigator.** `CreateNavigator` on an `XmlTree` or an `XPathNode` gives a read-only view that copies nothing, for `XslCompiledTransform` and other consumers. Whitespace-only text is `Text`, the implicit `xml` namespace node exists for `XPathNamespaceScope.All` only, an `xmlns=""` undeclaration gives no namespace node, `BaseURI` is that of the document node, `IsEmptyElement` is always `false`, and `SchemaInfo` is `null`. A navigator created with `XPathNavigatorOptions.TypedDocument` reports typed values through `TypedValue`, `ValueType`, and `ValueAs*`, the exact annotation through `TypeAnnotation`, and the nilled property through `IsNilled`; `SchemaInfo` is always `null` because the package does not reference `System.Xml.Schema`. `Select`, `Evaluate`, and `Matches` of such a navigator run the XPath 1.0 engine of the base class library: XPath 2.0 and later syntax fails with `System.Xml.XPath.XPathException`, and **none of the limits, the work budget, the cancellation, or the resolver policy of this library applies**.

**Navigator to engine.** `XPathNavigatorInterop.Import` copies the document or the element under any navigator into a tree, which is then evaluated like a parsed document. A file that imports `System.Xml.XPath` too has to qualify `XPathExpression`.

```csharp
var source = new XmlDocument();
source.LoadXml("<order><line/><line/></order>");

var import = XPathNavigatorInterop.Import(source.CreateNavigator()!, null, CancellationToken.None);
var expression = XPathExpression.Compile("count(//line)");

using var context = new XPathEvaluationContext();
context.SetContextItem(XdmItem.FromNode(import.Root));
var result = expression.Evaluate(context);
```

The snapshot loses:

- type annotations and typed values (`SchemaInfo` is not read), so every node is untyped;
- the identity of the source nodes and later changes of the source (`KeepSourceMap` maps a node of the snapshot back to a source navigator);
- the DTD, so `fn:id` and the unparsed entity functions find nothing;
- CDATA sections, whitespace kinds, `<a/>` versus `<a></a>`, the XML declaration, and positions;
- a base URI that does not follow from the `BaseURI` of the navigator and the `xml:base` attributes.

`MaxNodes` (default 5,000,000) and `Limits.MaxDepth` of `XPathNavigatorImportOptions` bound the copy; both throw `XmlParseException` (`XML1108`, `XML1102`).

**Versions.** The adapters have no version switch and do not open the version gate: an imported tree behaves like a parsed one under 2.0, under the 1.0 compatibility mode, and with the error `XP0001` for 3.0 and later. The 1.0 compatibility mode is not identical to the XPath 1.0 engine of the base class library, see the [compatibility readme](https://github.com/dailydevops/schemas/blob/main/src/NetEvolve.Schemas.XPath/Compatibility/README.md); for example `string(1 div 0)` is `INF` here and `Infinity` there.

### Input kinds

| Input | How it reaches the engine |
| --- | --- |
| Expression | A `string` for `Compile`, a `string` or a `ReadOnlySpan<char>` for `TryCompile`. |
| Document | An `XmlDocumentTree` loaded by `XmlDocumentLoader` of `NetEvolve.Schemas.Xml` from characters, bytes, a sequence, or a stream, wrapped in an `XPathNode` and set as the context item. |
| Context item | Any `XdmItem`: a node or an atomic value (`FromInteger`, `FromString`, `FromBoolean`, `FromDouble`, `FromDecimal`, `FromDateTime`, `FromDuration`, `FromNode`), with an optional position and size. |
| Variables | `XPathVariables` of the evaluation context, keyed by `XPathQName`. |
| Resolver | An `IXPathResourceResolver` on the context, see [Security defaults](#security-defaults). |

## Configuration

### Static context

`XPathStaticContext` is immutable. `XPathStaticContext.Default` is the XPath 2.0 context with the standard function namespace as default; `ToBuilder` derives a variant. The builder sets the language version, the compatibility mode, the static base URI, namespace prefixes, the default element namespace, declared variables, and host functions or libraries.

### Static typing

The optional XPath 2.0 Static Typing Feature is off by default: expressions are typed dynamically and only the basic static checks run. Turn it on with `XPathStaticContext.Builder.WithStaticTyping()`; `XPathStaticContext.StaticTyping` reports it. The option is accepted for XPath 2.0 and 3.x contexts, and `Build()` rejects it together with XPath 1.0 compatibility mode.

```csharp
var context = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();
```

With the option on, a compile-time pass infers the static type of each expression and reports static type errors with the source position; the compiled expression is not created. The error codes are `XPTY0004` (an operand, an argument, a map key, or a lookup or dynamic call operand that cannot match the required type), `XPTY0019` (a step over an operand that cannot be a node), `XPTY0020` (an axis step or leading slash whose context item cannot be a node), and `XPST0005` (a path, filter, conditional, or binding whose static type is the empty sequence; the expression `()` itself is allowed).

The inference is pessimistic. Where a rule cannot be applied, or a type is not known precisely (`item()`, `xs:anyAtomicType`, a function without a declared result type, which is `item()*`), the type widens and the expression is accepted. An error is raised only where no combination of the operand types can succeed, so the option does not reject a valid expression. An occurrence above one is not checked statically, and the dynamic check stays. The static type of the context item is `item()`. The option is part of the static context, so a cache keyed by the context stays correct.

### Security defaults

External resources are denied by default. An `XPathEvaluationContext` has no resolver, so `fn:doc`, `fn:doc-available`, and the text functions reach nothing: `fn:doc` raises `FODC0002`, and no file system or network is touched. `fn:collection` and `fn:uri-collection` raise `FODC0002` until the host declares a collection (`XPathEvaluationContext.AvailableCollections`, `DefaultCollection`) or hands over a resolver that implements `ICollectionResourceResolver`; `SandboxedFileSystemResourceResolver` lists a directory as a collection only when constructed with `allowDirectoryEnumeration: true`.

```csharp
var expression = XPathExpression.Compile("doc('https://example.com/orders.xml')");

using var context = new XPathEvaluationContext();
var result = expression.TryEvaluate(context);
```

Here `result.Status` is `Error` and `result.Diagnostic.Code` is `FODC0002`. To opt in, set `ResourceResolver` of the context to an `IXPathResourceResolver`, which is an `IResourceResolver` of the core package `NetEvolve.Schemas`. Every request counts against the limit of external resources below. A document type declaration in a loaded document is refused by the secure reader defaults.

### Evaluation limits

Every evaluation is bounded, so a hostile or faulty expression ends with an error instead of exhausting memory. The limits flow from the `ValidationLimits` of the core package (`ValidationLimits.Default`); a test asserts that the defaults in this table equal the defaults in code.

| Limit | Default | Source and error |
| --- | --- | --- |
| Recursion depth | 200 | `MaxDepth` up to the ceiling of 200: depth of an expression and of recursive evaluation. The parser nests at most 100 levels by default (parentheses, predicates, function arguments, conditionals, unary signs, `XPST0003`); `XPathStaticContext.Builder.WithMaxRecursionDepth` sets that bound and, once set, the depth of the lowering and the evaluation to the same value. |
| Sequence size | 10,000,000 | `MaxEntityExpansion`: items of a sequence. |
| Range size | 10,000,000 | `MaxEntityExpansion`: the length of `a to b` (`XPDY0130`, the dynamic error that the QT3 cases for a very large range accept). A general comparison of an integer with a range (`x = a to b`) is decided from the bounds and is not charged. |
| String length | 10,000,000 | `MaxEntityExpansion`: characters of a constructed string. |
| Integer width | 10,000,000 | `MaxEntityExpansion`: bits of an `xs:integer` result beyond 64 bits (`XP0008`). |
| Decimal scale | 10,000,000 | `MaxEntityExpansion`: absolute scale of a decimal operand or product (`XP0009`). |
| External resources | 16 | `MaxExternalResources`: resolver requests of one evaluation context; a host raises it per context with `XPathEvaluationContext.MaxExternalResources` (one or more; it stays through `Reset()`). |
| Resource size | 16 MiB | `MaxResourceSize`: bytes of one resource. |

The recursion depth is configurable through `XPathStaticContext.Builder.WithMaxRecursionDepth` (from 1 up to the ceiling of 200, read back from `MaxRecursionDepth`; a larger value is rejected with `ArgumentOutOfRangeException`); the other five of the first six limits are held by the engine and are not configurable through the public API on main; the last two are the defaults of `ValidationLimits` and are applied to the resources of a context. The ceiling is the depth that stays safe on a 1 MB stack, independent of `ValidationLimits.MaxDepthCeiling`; a `MaxDepth` above it is clamped to it. An exceeded limit is an `XPathException` or a result with the status `Error`, never a crash.

### Benchmarks

The benchmark classes live in `benchmarks/NetEvolve.Schemas.Benchmarks/XPath`, and the recorded targets are in [`benchmarks/targets/xpath.json`](https://github.com/dailydevops/schemas/blob/main/benchmarks/targets/xpath.json) and, for the formatting functions and the JSON number parsing, in [`benchmarks/targets/xpath-formatting.json`](https://github.com/dailydevops/schemas/blob/main/benchmarks/targets/xpath-formatting.json). The gate that compares a run with the targets is described in the [benchmark targets readme](https://github.com/dailydevops/schemas/blob/main/benchmarks/targets/README.md). The figures are the targets of main at the time of writing: the recorded mean and the allocation per operation of one benchmark invocation. The ratio is the recorded mean divided by the mean of the `System.Xml` baseline of the same class, where a baseline exists.

| Benchmark | Mean | Allocated | Ratio to `System.Xml` |
| --- | ---: | ---: | ---: |
| `XPathLexBenchmarks.LexExpressions` | 6.2 us | 0 B | - |
| `XPathParseBenchmarks.ParseExpressions` | 26.9 us | 19,885 B | - |
| `XPathCompileBenchmarks.CompileCompatible` | 15.3 us | 20,306 B | 3.7 |
| `XPathCompileExtendedBenchmarks.CompileExtended` | 23.0 us | 17,413 B | - |
| `XPathAxisWalkBenchmarks.WalkDescendants` | 16.1 us | 0 B | 1.1 |
| `XPathPredicateBenchmarks.EvaluatePredicates` | 356.0 us | 8,226 B | 8.3 |
| `XPathComparisonBenchmarks.EvaluateComparisons` | 116.7 us | 18,786 B | 4.6 |
| `XPathComparisonExtendedBenchmarks.EvaluateExtended` | 608.6 us | 30,446 B | - |

The targets file does not record the machine, the runtime, or the BenchmarkDotNet version; the gate tolerates the noise of a shared runner (15 percent on a ratio, 5 percent on a mean), and the figures are no comparison across machines.

## Conformance

The engine is measured against the W3C QT3 test suite, pinned by commit `201a6e466940cdfc727f4babfedcde5332b9f578` in [`tests/conformance/suites/qt3.json`](https://github.com/dailydevops/schemas/blob/main/tests/conformance/suites/qt3.json). No part of the suite is committed; it is fetched by checksum. The rate is passed / (passed + failed), truncated to one decimal, as the [Conformance workflow](https://github.com/dailydevops/schemas/blob/main/.github/workflows/conformance.yml) publishes it in its job summary. A skipped case is a case that the runner does not decide, such as the serialization assertions; it never counts as passed and is not part of the rate.

### XPath 2.0

<!-- conformance:xpath20:begin -->
**15,295 of 15,305 decided cases pass, a rate of 99.9%** on `net10.0`, the leg that runs the suites by default. The other 10 are known failures, and 0 skipped cases do not count. The 10 baseline entries are the files of `tests/conformance/baselines/qt3`, one file per test set (237 test sets), and the run fails on a regression and on a listed case that passes.
<!-- conformance:xpath20:end -->

Reproduce the numbers on a clone: set `GITHUB_STEP_SUMMARY` to a file and run the conformance tests; one line per suite with its counts and its rate is appended to that file, and a failed case is listed below its line.

```bash
dotnet test --project tests/NetEvolve.Schemas.XPath.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/*/*[Category=Conformance]"
```

The XPath 2.0 selection excludes the cases that need XSD 1.1, XML 1.1, static typing, the namespace axis, or a collation other than the codepoint collation, and the five `fn-element-with-id` cases, which call a function of XPath 3.0. The cases that need schema import or schema validation are selected: the runner registers the schemas of the environment through the provider of `NetEvolve.Schemas.Xsd` and validates the sources that declare `validation="strict"` or `"lax"` (XSD 1.0 only). The type annotations of the validated document of the context item are used; a source bound to a variable stays untyped. The selection rules are in [`Qt3Selector.cs`](https://github.com/dailydevops/schemas/blob/main/tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3/Runner/Qt3Selector.cs) and the [suite manifest notes](https://github.com/dailydevops/schemas/blob/main/tests/conformance/suites/README.md).

### Exclusions

Each deferred feature is its own issue.

| Feature | Deferral | Behavior |
| --- | --- | --- |
| Schema-aware processing | DEF-40 ([#52](https://github.com/dailydevops/schemas/issues/52)) | Partly supported: a host registers an `IXPathSchemaProvider` with `XPathStaticContext.Builder.WithSchemaProvider`, and the atomic types it defines work in `cast as`, `castable as`, `instance of`, and as constructor functions. List and union types work in `cast as`, `castable as`, and `instance of`: a list cast splits the string at white space and casts each token to the item type (`IXPathSchemaType.ItemTypeName`), a union cast tries the member types in declaration order (`IXPathSchemaType.MemberTypeNames`), and the type validates the whole value last; `instance of` matches an item against the item type of a list or any member type of a union. A name whose item or member types the provider does not define stays XPST0051. A host can set an `IXPathTypedDocument` (for example an `XsdAnnotatedResult` of `NetEvolve.Schemas.Xsd`) as `XPathEvaluationContext.TypedDocument`, so `fn:data`, `instance of`, and `treat as` use the type annotations and typed values of its nodes. Limitations: no constructor functions for list and union types, no list type as a member of a union or as the item type of a list, and anonymous item or member types are not in scope. `schema-element()` and `schema-attribute()` match through the element and attribute declarations of the provider in `instance of`, `treat as`, and the other sequence types, with substitution groups, but not as a node test of a path step and not inside `document-node()`, where they report `XPST0008`; an `IXPathTypedDocument` supplies annotations only, no declarations. The provider of the `NetEvolve.Schemas.Xsd` package supplies no element or attribute declarations yet, so with it these tests match nothing. `import schema` in the prolog is not supported, the provider is registered through the API only. The QT3 cases that need `schemaImport` or `schemaValidation` run with the schemas of their environment; the cases that still fail are known failures with a linked issue. |
| Static typing feature | DEF-41 ([#53](https://github.com/dailydevops/schemas/issues/53)) | Implemented as an opt-in option, see [Static typing](#static-typing). The default QT3 profile runs with the option off, so its cases that need `staticTyping` stay excluded. |
| Namespace axis | DEF-42 ([#54](https://github.com/dailydevops/schemas/issues/54)) | Supported in every mode. Under XPath 4.0 the axis also delivers the implicit `xml` namespace node, and the namespace nodes of two elements are distinct nodes; before XPath 4.0 the implicit `xml` node is not delivered, so the QT3 cases that count it stay excluded. A `namespace-node()` step without an axis selects from the namespace axis, as XPath 3.0 specifies (a host without that axis reports `XQST0134`). In XQuery the namespace axis is available from 4.0 on; XQuery 3.1 and lower reject it with `XQST0134`. |
| Unicode Collation Algorithm collations | DEF-43 ([#55](https://github.com/dailydevops/schemas/issues/55)) | Comparison, grouping, and sorting at primary, secondary, and tertiary strength are available (`http://www.w3.org/2013/collation/UCA`, default tertiary), without substring matching (FOCH0004); Unicode collation URIs also accept `reorder` for the scripts Latn, Grek, Cyrl, Geor, Armn, Hebr, and Arab; `lang`, `version`, and `reorder` with any other code raise FOCH0002. |
| `fn:collection`, `fn:uri-collection` | DEF-49 ([#61](https://github.com/dailydevops/schemas/issues/61)) | Implemented and deny by default. The QT3 collection test sets stay excluded until the catalog environments with collections are wired. |

### XPath 3.0 and 3.1

The QT3 runner compiles each query of a tier under the version of that tier (XPath 3.0 or 3.1), so the figures are results of the later language versions. A case counts once, in the first tier that selects it, so the figures cover the cases that the earlier tier does not select. The figures are generated from the conformance run on `net10.0` with the pinned suite, like the XPath 2.0 figures.

<!-- conformance:xpath3-tiers:begin -->
| Tier | New cases | Pass | Fail | Skipped | Rate | Baseline |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| XPath 3.0 | 4,095 | 4,089 | 6 | 0 | 99.8% | 6 baseline entries in `tests/conformance/baselines/qt3-xp30` |
| XPath 3.1 | 2,043 | 2,043 | 0 | 0 | 100.0% | 0 baseline entries in `tests/conformance/baselines/qt3-xp31` |
<!-- conformance:xpath3-tiers:end -->

The selection rules, the exclusion list of the later tiers, and the regeneration commands are in the [selections readme](https://github.com/dailydevops/schemas/blob/main/tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3/Selections/README.md).
**Selecting the language level.** `XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V30)` (or `V31`) sets the level of a static context; the default is `V20`. The public entry does not compile 3.0 or 3.1 yet, see [Limitations](#limitations): the figures above come from the QT3 runner, which compiles each tier under its own version through an internal gate, so they say how far the engine is on the way to the later levels, not what a caller can compile today.

**Target frameworks.** A QT3 result does not depend on the target framework, so the Conformance workflow runs the suites on `net10.0` only and the figures above are the figures of that leg. A run on `net9.0`, which runs the `netstandard2.0` build, passes the same baseline gates, so its failure sets equal those of `net10.0`.

#### Excluded cases of XPath 3.0 and 3.1

An excluded case is not part of the figures. The exclusion files in `tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3/Exclusions/Xp3` list every excluded case with its reason; a case that has several reasons is listed once. Counts per group on the pinned suite (XPath 3.0 / XPath 3.1):

| Reason | Cases | Deferral |
| --- | ---: | --- |
| The case applies to XQuery or XSLT only | 9,096 / 9,002 | none |
| The case applies to another XPath version | 2,790 / 34 | none |
| Schema-aware processing (the features `typedData` and `schema-location-hint`) | 0 / 0 | DEF-40 ([#52](https://github.com/dailydevops/schemas/issues/52)) |
| Static typing | 46 / 46 | DEF-41 ([#53](https://github.com/dailydevops/schemas/issues/53)) |
| Namespace axis (the implicit `xml` node) | 36 / 36 | DEF-42 ([#54](https://github.com/dailydevops/schemas/issues/54)) |
| Unicode Collation Algorithm collations | 28 / 243 | DEF-43 ([#55](https://github.com/dailydevops/schemas/issues/55)) |
| Serialization | 319 / 319 | DEF-46 ([#58](https://github.com/dailydevops/schemas/issues/58)) |
| `fn:collection`, `fn:uri-collection` | 58 / 58 | DEF-49 ([#61](https://github.com/dailydevops/schemas/issues/61)) |
| `fn:parse-json`, `fn:json-doc` | 0 / 248 | DEF-44 ([#56](https://github.com/dailydevops/schemas/issues/56)) |
| `fn:json-to-xml`, `fn:xml-to-json` | 0 / 228 | DEF-45 ([#57](https://github.com/dailydevops/schemas/issues/57)) |
| `fn:load-xquery-module` | 0 / 80 | DEF-48 ([#60](https://github.com/dailydevops/schemas/issues/60)) |
| A default language other than the engine default | 0 / 1 | DEF-69 ([#81](https://github.com/dailydevops/schemas/issues/81)) |
| XSD 1.1 case | 78 / 78 | none |
| XML 1.1 case | 8 / 11 | none |
| Host collation, remote HTTP resource, fully-normalized `fn:normalize-unicode` | 9 / 9 | none |
| A case that expects a processor without XSLT or XSLT 3.0 (features `fn-transform-XSLT`, `fn-transform-XSLT30`) | 0 / 4 | none |

The selection is preliminary for the groups whose issue is closed: the engine implements those functions, and the exclusion entries wait for the cleanup of the selection.

#### Functions not implemented

Every 3.0 and 3.1 function of Functions and Operators that the engine does not provide in full is listed here with its deferred issue:

| Function | Deferred issue | State |
| --- | --- | --- |
| `fn:transform` | none | Implemented by the XSLT runner of the Schematron package, which the QT3 runner uses. The package registers it behind the version gate, so it is not callable through the public entry yet; it delegates to the `IXPathTransformProvider` of the host slot `Transform`, and a call without a provider reports `FOXT0001`. The Schematron package supplies the provider, and it runs a stylesheet with XSLT 4.0 when the `xslt-version` option, or without it the `[xsl:]version` attribute of the outermost element of the stylesheet, is above 3.0, and with XSLT 3.0 otherwise. The QT3 cases of the test set `fn-transform` that apply to XPath 3.1 run; 3 of them and 1 case of `fn-function-lookup` expect a processor without XSLT or XSLT 3.0 and are not applicable. |
| `fn:load-xquery-module` | DEF-48 ([#60](https://github.com/dailydevops/schemas/issues/60)) | Registered behind the version gate, so it is not callable through the public entry yet. A zero-length module URI reports `FOQM0001`; the package has no XQuery processor of its own, so a call reports `FOQM0006`. With a provider on the evaluation context the stub checks the types of the options (`XPTY0004`) and asks the provider; the provider is an internal seam that the XQuery package sets for the span of an evaluation (see its README), and the function registry does not change. |
| `fn:element-with-id` | DEF-79 ([#91](https://github.com/dailydevops/schemas/issues/91)) | Implemented for XPath 3.0 and 3.1 for ID-typed element content that a type annotation provides, and for DTD-declared ID attributes. The XPath 2.0 selection excludes the five QT3 cases `fn-element-with-id-1` to `-5`, because the function does not exist there; they pass in the XPath 3.0 tier. |

Collation-dependent behavior of other functions is covered by DEF-43 ([#55](https://github.com/dailydevops/schemas/issues/55)), and schema-aware processing by [#52](https://github.com/dailydevops/schemas/issues/52), static typing by [#53](https://github.com/dailydevops/schemas/issues/53), see [Exclusions](#exclusions).

### XPath 4.0

The whole pinned QT4 suite runs against the `xpath4` binding (`XPathVersion.V40`), as the QT3 suite does for the earlier levels. The suite is the `master` branch of [qt4cg/qt4tests](https://github.com/qt4cg/qt4tests), pinned by commit `722ef04708942469ad7c2891bc6101e7ee457a39` (2026-12-23) and by checksum in `tests/conformance/suites/qt4.json`; it is fetched on first use and never committed.

**Selection.** Every test set of the catalog is read. A case is selected when its `spec` dependencies include `XP40`, `XP40+`, or an earlier open-ended `XP` token (`XP10+` to `XP31+`); a case that applies to XQuery or XSLT only, or to one other XPath version, is excluded with that reason. No other dependency excludes a case: a case that needs a feature the engine lacks is a known failure, so the figures cannot hide a gap. The rules are in [`Qt4Selector.cs`](https://github.com/dailydevops/schemas/blob/main/tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt4/Qt4Selector.cs); `selected.txt` records the number of selected cases per test set.

**Baseline policy.** A case that does not pass is listed in `tests/conformance/baselines/qt4/<test-set>.txt` as `<test-set>/<case-name>`, one file per test set. `Qt4ConformanceTests` runs one test per test set and fails on a regression (a failing case outside the file) and on a listed case that passes, so a case cannot leave or enter the baseline without a change to the file. A fix removes its cases from the files in the same change. Regenerate the files and the counts with the explicit test `Qt4ConformanceTests.Baseline_Regenerate`, also after a re-pin of the suite. The `Conformance` workflow runs the selection.

<!-- conformance:xpath40-qt4:begin -->
**33,499 of 33,794 decided cases pass, a rate of 99.1%** on `net10.0`. The other 295 are known failures, and 0 skipped cases do not count. The 295 baseline entries are the files of `tests/conformance/baselines/qt4`, one file per test set that has a known failure (49 of the selected test sets), and the run fails on a regression and on a listed case that passes.
<!-- conformance:xpath40-qt4:end -->

## Limitations

- **XPath 3.0 and 3.1 are not enabled.** `XPathStaticContext.WithVersion` accepts `V30` and `V31`, but `Compile` and `TryCompile` reject them with the engine error `XP0001`; only XPath 2.0 compiles. The syntax of 3.0 ([#328](https://github.com/dailydevops/schemas/issues/328)), `let`, the simple map operator, and string concatenation ([#355](https://github.com/dailydevops/schemas/issues/355)), and the syntax of 3.1 for maps, arrays, lookup, and arrow ([#356](https://github.com/dailydevops/schemas/issues/356)) are implemented behind the same gate. The math functions ([#329](https://github.com/dailydevops/schemas/issues/329)), `fn:analyze-string` ([#332](https://github.com/dailydevops/schemas/issues/332)), and `fn:format-integer` ([#330](https://github.com/dailydevops/schemas/issues/330)) exist in the function library and are gated to the later versions, so they are not callable through the public entry yet. Function items, inline functions, dynamic calls, and partial application ([#353](https://github.com/dailydevops/schemas/issues/353)) are implemented behind the same gate.
- **XPath 4.0 slices ([#50](https://github.com/dailydevops/schemas/issues/50), open).** Under `V40` the engine has these parts of the XPath 4.0 draft: the `otherwise` operator, the braced conditional `if (C) { T }`, the mapping arrow `=!>`, the focus function `fn { E }` (and `function { E }`) and `fn` as a synonym of `function`, the operator synonyms `precedes`, `follows`, `×`, and `÷`, keyword arguments (`name := value`) for inline and user functions, the constructor functions of record types, and a small set of built-in functions, and simple record types in sequence types (`record()`, `record(a, b as xs:string*)`, `record('a b' as xs:integer)`, and `record(*)`), choice item types (`(xs:string | xs:integer)`), enumeration types (`enum('a', 'b')`), and the functions `fn:foot`, `fn:trunk`, `fn:items-at`, `fn:replicate`, `fn:all-equal`, and `fn:all-different`, `fn:civil-timezone` (the time zone rules of the platform through `TimeZoneInfo`, so results can differ between hosts; a named place raises `FODT0004` where the platform does not resolve IANA names, such as .NET Framework on Windows; an absent place gives the implicit timezone; [#3334](https://github.com/dailydevops/schemas/issues/3334)), the QName functions `fn:parse-QName`, `fn:expanded-QName`, and `fn:in-scope-namespaces` (see `Functions/QNames/README.md`), and the string functions `fn:trim-space`, `fn:index-of-substring`, `fn:substring-before-last`, `fn:substring-after-last`, `fn:char`, `fn:characters`, `fn:graphemes`, `fn:pad-string`, `fn:collation`, `fn:collation-available`, and `fn:hash` ([#2773](https://github.com/dailydevops/schemas/issues/2773); see `Functions/Strings/README.md` for the limits), and the sequence functions `fn:identity`, `fn:void`, `fn:insert-separator`, `fn:slice`, `fn:atomic-equal`, `fn:duplicate-values`, `fn:starts-with-subsequence`, `fn:ends-with-subsequence`, and `fn:contains-subsequence` ([#2774](https://github.com/dailydevops/schemas/issues/2774); the callback of the three subsequence functions is a function item of arity two or lower; `fn:atomic-equal` compares `xs:hexBinary` and `xs:base64Binary` by their octets as the baseline says, and so do map keys and `fn:distinct-values` under `V40`; before XPath 4.0 the two types are kept apart), and the date, time, and duration functions `fn:seconds`, `fn:duration-to-seconds`, `fn:unix-dateTime`, `fn:parts-of-dateTime`, `fn:build-dateTime`, and `fn:days-in-month` ([#3333](https://github.com/dailydevops/schemas/issues/3333); `fn:seconds` converts any number to `xs:decimal` and raises `FOCA0002` for NaN and the infinities; `fn:duration-to-seconds` accepts an `xs:duration` without months; `fn:unix-dateTime` counts milliseconds; `fn:parts-of-dateTime` returns a record that is an instance of `fn:dateTime-record`; `fn:build-dateTime` coerces the fields of the record itself and raises `FODT0005` for a field set that no type has, then `FODT0003`, then `FORG0001`; `fn:build-dateTime`, `fn:parts-of-dateTime`, and `fn:days-in-month` use the numbering of the draft with a year 0000, and so do the cast constructors, the comparison, and the arithmetic, because XPath 4.0 follows XSD 1.1: `xs:date('0000-01-01')` is valid, the year 0 lies between -0001 and 0001, and `fn:unix-dateTime` gives the year 0000; XPath 3.1 and lower keep the numbering of XML Schema 1.0, which has no year 0, and reject the year 0000 ([#3518](https://github.com/dailydevops/schemas/issues/3518), [#3566](https://github.com/dailydevops/schemas/issues/3566))), and the map functions `map:items`, `map:entries`, `map:empty`, `map:filter`, and `map:build` and the array functions `array:empty`, `array:index-of`, `array:index-where`, `array:slice`, `array:foot`, `array:trunk`, `array:build`, `array:split`, `array:sort-by`, `array:sort-with`, and `array:items` ([#2775](https://github.com/dailydevops/schemas/issues/2775); a callback may declare fewer parameters than the draft passes, and the extra arguments are dropped; `map:build` follows the option parameter conventions, so an option other than `duplicates` is `XPTY0004` unless its name is a namespaced `xs:QName`; `array:sort-by` reads a sort key definition as a map with the entries `key`, `collation`, and `order` and orders an `xs:anyURI` key without the collation; `array:members` and `array:of-members` work on JNodes, see slice 5 of [#3011](https://github.com/dailydevops/schemas/issues/3011) below).. The CSV functions `fn:parse-csv`, `fn:csv-to-xml`, and `fn:csv-doc` are registered under `V40` ([#3341](https://github.com/dailydevops/schemas/issues/3341); `fn:csv-doc` reads through the resource resolver like `fn:unparsed-text`; the result of `fn:csv-to-xml` is untyped, and a character that XML cannot hold becomes U+FFFD there). The higher-order functions `fn:while-do`, `fn:do-until`, `fn:every`, `fn:some`, `fn:index-where`, `fn:take-while`, `fn:drop-while`, `fn:partition`, `fn:scan`, `fn:highest`, `fn:lowest`, `fn:sort-by`, `fn:sort-with`, `fn:partial-apply`, `fn:op`, `fn:transitive-closure`, and `fn:function-annotations` are registered under `V40` ([#2776](https://github.com/dailydevops/schemas/issues/2776)), and so are the changed signatures of existing functions, each as a `V40` overload that is resolved before the unchanged XPath 3.1 one, so XPath 3.1 behaves as before: `fn:for-each`, `fn:filter`, `fn:for-each-pair`, `map:for-each`, `array:for-each`, `array:filter`, and `array:for-each-pair` pass the position as an extra argument, `fn:filter` and `array:filter` read the empty sequence as false, a callback of `fn:fold-left`, `fn:fold-right`, `fn:sort`, `array:fold-left`, `array:fold-right`, and `array:sort` may declare fewer parameters (a callback with more parameters is `XPTY0004`), the key of `fn:sort` and `array:sort` may be the empty sequence, `fn:apply` ignores the members of the array beyond the arity of the function and raises `FOAP0001` only when the array is smaller, and `map:get` and `array:get` take a default. `fn:highest` and `fn:lowest` read an untyped key as a number, as `fn:min` does, while `fn:sort` still orders it as a string. `fn:op` compiles `fn($x, $y) { $x ⊙ $y }` once per operator, so each operator has the semantics of the expression; `fn:op` also accepts `but with`. `fn:transitive-closure` works on XML nodes and JNodes (the result puts the XML nodes before the JNodes), leaves the start node out unless a step reaches it, and ends on a cycle. `fn:function-annotations` returns one single-entry map per annotation of a function item, in source order; the key is the `xs:QName` of the annotation and the value is the sequence of its literals (empty when it has none). The function items of a declared or inline function, a partial application, and a coerced function keep their annotations, and the annotation assertions of a function test are matched (`%public` holds for every function that is not `%private`). The JNode item model ([#3011](https://github.com/dailydevops/schemas/issues/3011), slice 1) adds the item kind `XdmItemKind.JNode`, the public view `XPathJNode`, and the functions `fn:jtree`, `fn:jvalue`, and `fn:jkey` under `V40`: a JNode has a key, a value, and a parent, its children (the members of an array, the entries of a map in map order, the items of a sequence of two or more items) are produced on demand, and two navigations to the same member give the same node. Slice 2 adds the item type `jnode(...)` under `V40` with every form of the grammar (`jnode()`, `jnode(*)`, `jnode(())`, a string, numeric, or NCName key, and an optional value type) for `instance of`, `treat as`, and parameter and result types, the subtyping of the draft, and the split of `node()` (any XNode or JNode) and `xnode()` (any XNode). Slice 3 adds navigation: every axis works on a JNode tree (`attribute` and `namespace` are `XPTY0004`; `item` returns a node whose parent is the origin but that is not one of its children, and it is a node of its own, so it is never the same node as a child with the same key), a name test on a JNode selects by key (an unprefixed name is the string key whatever the default element namespace is; any other name or wildcard matches an `xs:QName` key; `*` and `node()` match every JNode, `xnode()` none), the dynamic node test `{ E }` and `jnode(...)` as a node test (`child::jnode('a')`, `descendant::jnode(*, xs:integer)`) work, the path operator converts a map or an array on its left to a root JNode, a step that is not navigational (`$m/'a'`, `$a/(1 to 3)`) selects children by key with an absent focus, the leading `/` and `//` start at the root of the tree of a JNode, and JNodes are ordered, deduplicated, and compared (`is`, `<<`, `>>`, `union`, `intersect`, `except`) by their own rules, XNodes before JNodes. Limitations: the children of a node are produced by a scan, so a key selector reads the whole level; the draft renames `XPTY0019` and `XPTY0020` to `XPTY0004` for `V40`, which this slice does for the leading `/` and `//` on an item that is not a node, a map, or an array ([#3152](https://github.com/dailydevops/schemas/issues/3152)) for an axis step on such an item, and for a step before the last one of a path that delivers an atomic value other than a map or an array; the left operand of a path keeps its order and duplicates when a later step gives atomic values or uses `position()`; the `following` axis of an item node includes the children of its parent, and an item node has no siblings; under the JSON and adaptive methods a JNode is serialized as its value (adaptive writes it like an array member, so a value that is not one item is parenthesized), and under the XML, HTML, and text methods it is `SENR0001`. Slice 4 adds the values of a JNode: atomization of a JNode is the atomization of its value (so arithmetic, comparisons, casts, and atomic function parameters read it; a map value is `FOTY0013`), `fn:string` of a JNode is `string(jvalue(.))`, `fn:deep-equal` compares the values of two JNodes and ignores key and parent (a JNode is never deep-equal to another kind of item); `fn:deep-equal` under `V40` returns `true` for two function items that are neither maps nor arrays when they are recognizably equivalent (the same named function, the same inline function expression by its token sequence with identical captured variables, or a partial application of equivalent functions with identical bound arguments; any other pair is `false`) and never raises `FOTY0015` for them, while XPath 2.0 to 3.1 keep `FOTY0015` ([#3152](https://github.com/dailydevops/schemas/issues/3152)), and the coercion rules replace a JNode that is not an instance of the required type by the items of its value (function and inline-function parameters, and the `map` and `array` functions, so `map:size(.)` works on a JNode whose value is a map). A JNode is still no map key (decision 4 of the issue): a key that is a JNode is `XPTY0004`. `fn:type-of` is not registered in this engine, so its JNode result is not part of this slice. Slice 5 adds the node functions on JNodes: `fn:root` gives the parentless JNode of the tree, `fn:innermost` and `fn:outermost` take JNodes and XNodes (a JNode has its parent as ancestor, and the node reached by the `item` axis is a descendant of its origin; the XML nodes come before the JNodes in the result), `fn:transitive-closure` follows a step over JNodes, `array:members($array)` is `jtree($array)/child::*` (an argument that is a JNode is read as the array it wraps), and `array:of-members` builds an array whose members are the values of the JNodes. In XPath 4.0 `fn:root`, `fn:innermost`, and `fn:outermost` take the argument as `item()` and raise `XPTY0004` when it is not a generic node. `fn:distinct-ordered-nodes` and `fn:siblings` are registered under `V40` for XNodes and JNodes (`fn:siblings` of a node that is no child of its parent, that is a root, an attribute, a namespace node, or a node of the `item` axis, is the node alone). `fn:path` of a JNode gives one step for each key from the root, or from the JNode of the option `origin` ([#3434](https://github.com/dailydevops/schemas/issues/3434)). Slice 6 of the issue removes the remaining limits. A loop of `fn:while-do` or `fn:do-until` charges the work budget of the evaluation context on every iteration. `fn:generate` is registered under `V40` ([#3340](https://github.com/dailydevops/schemas/issues/3340)) and gives a lazy sequence: each item charges the work budget, and reading more than `MaxSequenceSize` items is `XP0004`. `fn:head`, `fn:exists`, `fn:subsequence`, and a predicate such as `[20]` read only the items they need; every other consumer reads the whole sequence, so it ends only for a finite one. The options form of `fn:parse-xml` is registered under `V40` with the `xsd-validation` option ([#3232](https://github.com/dailydevops/schemas/issues/3232); see `Functions/Documents/README.md`). The `xsd-validation` option of `fn:parse-xml` also takes `type Q{uri}local` ([#3277](https://github.com/dailydevops/schemas/issues/3277)); it needs a validator that can assess a type (`FODC0009` otherwise) and a type that the schema defines (`FODC0008` otherwise), and schema location hints are still never fetched. `fn:doc` and `fn:doc-available` take the load options of the draft under `V40` as well, with the same rule for external resources ([#3356](https://github.com/dailydevops/schemas/issues/3356); a document type declaration is read, an external subset or entity needs `trust-external` and `AllowExternalEntities`, `dtd-validation` and the ignorable whitespace of the DTD are supported, and the failures are told apart as FODC0007 and FODC0016; see `Functions/Documents/README.md`). `fn:deep-equal` takes its options map or collation URI under `V40` and compares by the rules of the draft ([#3352](https://github.com/dailydevops/schemas/issues/3352)): atomic items as `fn:compare` does, nodes with adjacent text merged after the comments and processing instructions are removed, and every option of the draft, with these limits: `debug` writes no messages, `items-equal` sees the first text node of a merged run, `ordered: false` and `unordered-elements` match one to one and greedily, and the functions of XPath 3.1 and lower are unchanged. `fn:parse-xml` and `fn:parse-xml-fragment` also take the options `base-uri`, `strip-space`, and `retain-location` and a binary value under `V40`, and `fn:parse-xml` the options `dtd-validation`, `xinclude`, and `trust-external` ([#3356](https://github.com/dailydevops/schemas/issues/3356); an external subset, entity, or parameter entity is read only when `trust-external` is `true` and the host has set `AllowExternalEntities`, otherwise it is `FODC0016`; see `Functions/Documents/README.md`). The numeric and math functions of the draft are registered under `V40` ([#3332](https://github.com/dailydevops/schemas/issues/3332); see `Functions/Numerics/README.md`): `math:e`, `math:sinh`, `math:cosh`, `math:tanh`, `fn:is-NaN`, `fn:divide-decimals` (the result is a map labeled `fn:division-record`), and `fn:round` with the nine rounding modes and an empty precision, as a `V40` overload that is resolved before the unchanged XPath 3.0 and 3.1 form. The constructor functions of the `xs` namespace take the signature `xs:T($value as xs:anyAtomicType? := .)` under `V40` ([#3349](https://github.com/dailydevops/schemas/issues/3349)): a call may leave the argument out, which is the context value (converted as an explicit argument is; an empty context value gives the empty sequence, an absent one `XPDY0002`), or name it `value`, and `xs:error` is callable (the empty sequence gives the empty sequence, any other value `FORG0001`). XPath 3.1 and lower keep the one-argument form. The type `xs:error` is supported under `V40` ([#3409](https://github.com/dailydevops/schemas/issues/3409)): it has no value, so `xs:error?` and `xs:error*` are `empty-sequence()`, `xs:error` and `xs:error+` match nothing, `cast as xs:error` is `FORG0001` for a value and `XPTY0004` for a missing or repeated operand (the empty sequence with `?` gives the empty sequence), and `castable as xs:error` is true only for the empty sequence with `?`. XPath 3.1 and lower keep `XPST0051` for the name. `fn:xsd-validator` ([#3347](https://github.com/dailydevops/schemas/issues/3347)) is registered under `V40`: it needs a host validator that can assemble a schema, which the `NetEvolve.Schemas.Xsd` package provides through `IXsdValidator.ToXPathDocumentValidator()` (no public seam; see `Functions/SchemaValidation/README.md`). The validation function of `fn:xsd-validator` also takes an attribute node, which is assessed on its own, without its element ([#3376](https://github.com/dailydevops/schemas/issues/3376); see `Functions/SchemaValidation/README.md`). Under XPath 4.0, `fn:matches`, `fn:replace`, and `fn:tokenize` follow the XPath 4.0 regular expression rules: a pattern may match the zero-length string, `\b`, `\B`, and lookahead and lookbehind assertions are supported, and `fn:replace` accepts a function item as the replacement; `fn:analyze-string` follows the same syntax, with the empty sequence for `$flags`, and a zero-length match is still `FORX0003` there; XPath 2.0, 3.0, and 3.1 keep their previous behavior. Under `V40` the regular expression functions also accept the flag `c` (comments between `#`), named capture groups `(?<name>...)` with `\k<name>` and `$<name>`, and the Script property in `\p{Script=Greek}` and `\P{Script=Grek}`; `\p{Script_Extensions=...}` is not supported yet. A back-reference to a group inside a skipped optional part matches the empty string. `fn:invisible-xml` is registered under `V40`: it compiles an Invisible XML grammar, given as text or as its XML representation, into a function that parses a string, using the library's own Earley processor; the work, size, and depth of the parse are bounded, and a breach is the limit error `XP0011`, never a parse failure. The functions of the EXPath Binary Module 4.0 (`bin:*`, namespace `http://expath.org/ns/binary`, [#3359](https://github.com/dailydevops/schemas/issues/3359)) are registered under `V40`: they work on `xs:hexBinary` and `xs:base64Binary` values in memory and do no I/O, every size is checked against the evaluation limits before it is allocated, `bin:unpack-integer` and `bin:unpack-unsigned-integer` read up to 64 octets, and the supported encodings are `UTF-8`, `UTF-16`, `UTF-16LE`, `UTF-16BE`, `ISO-8859-1`, and `US-ASCII` (see `Functions/Binary/README.md`). `fn:parse-html` and `fn:html-doc` parse HTML with a built-in implementation of the HTML Living Standard tokenizer and tree construction (no dependency) and follow the script data escape states, so a comment opener inside a script hides an inner script end tag from the end of the element; they refuse input whose decoded text is longer than `XPathLimits.MaxStringLength` (`XP0006`). Frameset documents, XHTML detection, and encodings other than UTF-8, UTF-16, windows-1252 (the labels ISO-8859-1, Latin-1, and US-ASCII), and windows-1251 are not supported yet ([#3345](https://github.com/dailydevops/schemas/issues/3345)). The method call `M =?> f(args)` (XPath 4.0) looks up the entry `f` in each map of `M`, calls that function item with the map as its first argument followed by `args`, and concatenates the results. Under `V40`, casts and implicit conversions to `xs:float` and `xs:double` accept `+INF` (XSD 1.1); earlier versions reject it. A cast to `xs:anyURI` accepts every string of XML characters, as XSD 1.1 does (whitespace still collapses); XPath 2.0 to 3.1 reject a malformed percent escape and an empty scheme with `FORG0001`. A variable may be named like a keyword, such as `$function` or `$if`, and can be called directly. `fn:update` (XPath 4.0) returns a copy of an XML, map, or array tree in which selected nodes are deleted, replaced, renamed, given a new value, or get new siblings; the supplied value is never modified. Result nodes are untyped. Under XPath 4.0, a predicate of an axis step or filter expression that yields a sequence of numbers selects those positions; a map constructor entry without a colon may be any expression that yields maps or JNodes, whose entries join the map (a duplicate key is `XQDY0137`, any other item `XPTY0004`); a dynamic function call, an arrow, and a method call accept a sequence of function items or the empty sequence as their target (the function items are called in order and their results joined); and a lookup accepts a decimal key with an integer value for an array. Under `V40`, `||` takes operands of any number of atomic items ([#3543](https://github.com/dailydevops/schemas/issues/3543)), and the map of `fn:random-number-generator` has the entry `take` ([#3542](https://github.com/dailydevops/schemas/issues/3542)). Under XPath 4.0 the Unicode case-insensitive collation is available, `xs:hexBinary` and `xs:base64Binary` values compare with each other by their octets, and `xs:QName`, the Gregorian types, and `xs:duration` are ordered by the comparison operators. Under `V40`, `fn:year-from-dateTime`, `fn:month-from-dateTime`, `fn:day-from-dateTime`, `fn:hours-from-dateTime`, `fn:minutes-from-dateTime`, `fn:seconds-from-dateTime`, and `fn:timezone-from-dateTime` accept `xs:date`, `xs:time`, and the Gregorian types and return the empty sequence for a component the value does not have, and `*` and `div` take an `xs:duration` and a number; XPath 3.1 and lower are unchanged. Under XPath 4.0 the default element namespace `##any` (`declare default element namespace '##any'`) makes an unprefixed element name match in every namespace. `fn:format-number` formats a subnormal double with its exact value under XPath 4.0; earlier versions keep the shortest round-trip digits. Under XPath 4.0, `for member` binds the members of every array, and `for key` and `for value` the keys and values of every map, of the binding sequence in order; the position variable counts across all of them, and an item of another kind is `XPTY0004` before the first iteration. The declared type of a `for` or quantified variable applies the coercion rules to each item, and the coercion rules cast an `xs:string` value to `xs:anyURI` where that type is required. Under XPath 4.0, `fn:generate-id` and `fn:has-children` accept JNodes as well as XNodes. Under XPath 4.0, `fn:json-to-xml` with `validate=true` validates its result against the embedded schema for the XML representation of JSON, using the document validator of the host, and raises `FOJS0004` when the host has no validator that can assemble a schema; XPath 3.1 and lower always raise `FOJS0004` for that option. Under XPath 4.0, `fn:serialize` honors the `canonical` serialization parameter: Canonical XML 1.1 with comments for the `xml` and `xhtml` methods and RFC 8785 for the `json` method, `SERE0024` when the result cannot be canonicalized or the method has no canonical form; it writes NaN and the infinities in the `json` method as `null`, `1e9999`, and `-1e9999`, writes a map in the `adaptive` method as `{...}` without the `map` keyword, and writes a carriage return in text and attribute values of the `xml` method as `&#xD;`. Under XPath 4.0, the prefix `err` is predeclared (a namespace binding of the caller replaces it), and `fn:namespace-uri-for-prefix` raises `XPTY0004` for a prefix that is neither an NCName nor the empty string. Under XSLT 4.0 (the `xslt4` query binding), the `as` types of a stylesheet are read as XPath 4.0, so the 4.0 coercion rules apply to the value. Under XPath 4.0, `cast as` and `castable as` accept array, map, and record target types and cast the members, keys, and values one by one; a value that cannot be cast is `FORG0001` for `cast as` and `false` for `castable as`. `schema-element()` matches the elements of a validated document against the declarations of the compiled XSD schema, including a declaration with a complex type; XPath 3.1 and lower raise `XPST0008` for such a declaration. Under `V40` a map is an instance of `function(xs:anyAtomicType) as item()*` and of no function type with another parameter type, because function parameter types are invariant; before XPath 4.0 the parameter types stay contravariant. Under `V40`, `fn:concat` takes any number of arguments, each a sequence of atomic items, `fn:trim-space` and `map:merge` take the 4.0 options (the `duplicates` option of `map:merge` may be a function item), and `fn:format-number` takes an option map, `fn:format-integer` writes radix pictures such as `16^xxxx`, and `fn:format-date`, `fn:format-dateTime`, and `fn:format-time` take two to five arguments. Under `V40`, `fn:resolve-uri` ignores the fragment of the base URI and takes the empty sequence as the base, which stands for the static base URI.
- **XPath 4.0 message and system properties ([#3338](https://github.com/dailydevops/schemas/issues/3338)).** `fn:message` and `fn:system-properties` are registered under `V40`. `fn:message` returns the empty sequence and hands its label (the empty string when absent) and value to the host slot `Trace`, as `fn:trace` does. `fn:system-properties` reports what this package does: `xpath-version` 4.0, `xsd-version` 1.1 (the casting rules of XPath 4.0), `product-name` `NetEvolve.Schemas.XPath`, `product-version` the assembly version, `accepts-typed-data` `true`, `supports-dynamic-xslt` and `supports-dynamic-xquery` `true` while the context carries the provider of `fn:transform` or `fn:load-xquery-module`, `supports-xinclude`, `supports-invisible-xml`, and `supports-binary-library` `true`, `schema-aware` `true` unless schema import is rejected (as in XQuery), and every other feature flag `false` (`supports-dtd-validation`, `supports-dtd-attribute-typing`, `supports-file-library`, `supports-arithmetic-mode-decimal`). The XSLT properties that an XSLT host adds to the map are not included.
- **XPath 4.0 baseline.** The baseline for every XPath 4.0 feature is the `master` branch of the specification repository [qt4cg/qtspecs](https://github.com/qt4cg/qtspecs) (owner decision on [#50](https://github.com/dailydevops/schemas/issues/50), 2026-12-23), pinned to commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49` of 2026-12-15 (merge of pull request #3136). Features are checked against that commit, not against the published editor's draft.
- **XPath 4.0 record types follow the baseline.** A simple record type is a map with exactly the declared fields: every field needs an entry whose key is an `xs:string` and whose value matches the declared type (`item()*` when none is written), and no other entry may exist. The field order does not matter, and a field whose type allows the empty sequence still needs its entry. Extensible records (`, *`) and optional fields (`b?`) are not part of the baseline (dropped in qtspecs pull request #2413) and are a syntax error. Two fields with the same name raise `XPST0021`. `record(*)` parses, but it matches only a record, a map that carries the label of a labeled record type. XPath has no syntax to declare a labeled record type; a host language declares them in the static context (an internal table, no public API), and without a host `record(*)` matches no item. A labeled record type is nominal: a map matches it only when its label is that type or a type that extends it, so a plain map with the same entries does not, and two types with the same fields are distinct. The label is not part of the public contract and a map function that derives another map (`map:put`, `map:remove`, `map:merge`, `map:filter`) delivers a plain map. Under XPath 4.0 the built-in functions that return a built-in record (for example `fn:parse-uri`, `fn:parse-csv`, `fn:random-number-generator`, `fn:load-xquery-module`) label their map with that record type, so `instance of` and `fn:type-of` report it; the values of the map returned by `fn:element-to-map-plan` carry the labels `fn:element-conversion-plan-record` (element entries) and `fn:attribute-conversion-plan-record` (entries whose key starts with `@`). Coercion (including function arguments and results) applies the defaults, the fixed fields, and the integrity constraint, rejects entries that name no field, and orders the entries by field declaration (`XPTY0004`, `XPDY0157`); the cast to a labeled record type discards such entries and casts a field value to an atomic, map, array, choice (including enumeration), simple record, or labeled record field type; the lookup (`?`) of a key that no field of a labeled record type declares raises `XPTY0004` (a plain map and a simple record give the empty sequence); `but with` on a record keeps its label. The field types bind on first use, so a record type may refer to itself. Not covered yet: an initializing expression or constraint that needs the dynamic context. A simple record type in a function signature is not compared field by field for the static subtype checks, but a labeled record type is no subtype of it; a labeled record type is a subtype of another one only through `extends`, and of `record(*)`. The key type of a map type cannot be a labeled record type (`XPST0152`); calling a labeled record with a key that is no field is `XPTY0004`; a union of labeled record types in a function parameter, record field, or `let` converts a plain map to the first alternative that accepts it. Under `V31` and below the syntax is a static error (`XPST0003`).
- **XPath 4.0 choice and enumeration types follow the baseline.** A choice item type `(A | B | ...)` matches an item that matches any alternative; a parenthesized single item type is unchanged, and an occurrence indicator after the closing parenthesis applies to the whole sequence. An enumeration type `enum('a', 'b')` matches an item that is an `xs:string` (or a type derived from it, whatever its annotation) whose characters equal one of the listed strings, compared by Unicode codepoint; `xs:untypedAtomic` and `xs:anyURI` items do not match in `instance of` and `treat as`. Listing a string twice is accepted and has no further effect. Function conversion coerces an untyped, URI, or node value to a choice or enumeration type (the first alternative that accepts it; an enumeration converts to `xs:string` and must then be a listed string), `cast as` and `castable as` accept a choice or enumeration type, and under XQuery 4.0 also a declared item type name that is one, and the subtype checks of function signatures compare choice and enumeration types (an enumeration is a subtype of `xs:string` and of any enumeration that lists its strings; a choice is a subtype when every alternative is, and another type is a subtype of a choice when it is a subtype of one alternative). Not implemented: the member-wise coercion of an array, map, or simple record that is an alternative of a choice (its members are matched, not converted; a labeled record alternative does coerce a map). The key type of `map(K, V)` may be any item type: each key of the map has to match it, so a key type that no atomic value matches, such as `node()`, admits only the empty map. Under `V31` and below the syntax is a static error (`XPST0003`).
- **XPath 4.0 type annotation functions.** Under `V40` the engine has `fn:type-of`, `fn:atomic-type-annotation`, `fn:node-type-annotation`, and `fn:schema-type` ([#3337](https://github.com/dailydevops/schemas/issues/3337)). The schema types are the built-in types and the simple types of the schema provider of the static context. Limitations: a complex type of a schema, and an anonymous atomic type, are described only for a typed document and a schema provider that supply them, as `XsdAnnotatedResult` and the provider from `ToXPathSchemaProvider()` of the `NetEvolve.Schemas.Xsd` package do; an anonymous list or union type is reported as its built-in type, a list or union type of a provider has no constructor, and of the functions that return a labeled record only these label it.
- **XPath 4.0 ternary is a project extension.** Under `V40` the parser accepts `C ?? T !! E` ([#50](https://github.com/dailydevops/schemas/issues/50)). It is not part of the XPath 4.0 editor's draft (checked 2026-12-11). It is the same as `if (C) then T else E`: the effective boolean value of `C` selects the branch, and only the chosen branch is evaluated. It may change or be removed if the draft or the final specification defines a different construct.
- **Host functions.** A host function that overrides no `DeclaredParameters` receives its arguments as evaluated, without function conversion or atomization ([#586](https://github.com/dailydevops/schemas/issues/586)); the declared item types are the ones of `XPathHostItemType`, so a kind test other than `node()` or a further atomic type cannot be declared. A function that needs a host slot (current item, current group, regex groups, decimal formats, keys) states it in `HostRequirements`, and the slots are set on `XPathEvaluationContext.Host`.
- **`fn:location` reports elements only** ([#3339](https://github.com/dailydevops/schemas/issues/3339), XPath 4.0). An element of a document that was loaded with positions gives a `fn:location-record`: `system-id` is the document URI (empty without one), `public-id` is empty, and `line-number` and `column-number` are those of the `<` of the start tag, counted from one. Every other node (attributes, text, comments, processing instructions, constructed nodes, and the result of `fn:parse-xml-fragment`) gives the empty sequence, which the draft permits. An element included through XInclude reports the document URI of the including tree with the line and column of the included resource; an element from the replacement text of an entity reports the position of the reference.
- **Documents and base URI.** A relative reference passed to `fn:json-doc` or `fn:unparsed-binary` is resolved against the static base URI of the static context and then handed to the resource resolver of the evaluation context; a relative reference without an absolute static base URI is `FOUT1170` and never reaches the resolver. A document is loaded with the secure reader defaults. The [document functions readme](https://github.com/dailydevops/schemas/blob/main/src/NetEvolve.Schemas.XPath/Functions/Documents/README.md) lists the rest.
- **Schema-aware processing, UCA collations, and `fn:collection`** are not fully supported (static typing is opt-in, see [Static typing](#static-typing)), see [Exclusions](#exclusions).
- **Evaluation limits** other than the recursion depth are not configurable through the public API on main, see [Evaluation limits](#evaluation-limits).
- **Year range.** Dates and dateTimes accept a year of up to 17 digits, the range of the datatype layer ([#100](https://github.com/dailydevops/schemas/issues/100), [#301](https://github.com/dailydevops/schemas/issues/301)); the separate `XsdBigDateTime.Parse` of the datatype layer keeps longer years exactly, and `XsdBigDuration.Parse` does the same for the year and month counts of a duration ([#409](https://github.com/dailydevops/schemas/issues/409)); XPath uses both only with `XPathStaticContext.Builder.WithUnboundedTemporal(true)` ([#2434](https://github.com/dailydevops/schemas/issues/2434)); Functions and Operators 1.0 lets an implementation choose a smaller range. Eight QT3 cases expect a rejection beyond a smaller range and are a deliberate deviation (decision in [#889](https://github.com/dailydevops/schemas/issues/889), baseline tracked in [#2736](https://github.com/dailydevops/schemas/issues/2736)): the four `castable as` cases `cbcl-castable-date-001`, `cbcl-castable-date-002`, `cbcl-castable-dateTime-001`, and `cbcl-castable-dateTime-002` (excluded from the selection) and the four cases `cbcl-adjust-date-to-timezone-002` and `-003` and `cbcl-adjust-dateTime-to-timezone-002` and `-003` (listed in the baseline), which expect `FODT0001`. Four further cases, `cbcl-cast-date-001` and `-002` and `cbcl-cast-dateTime-001` and `-002` (`cast as` beyond the supported year range, listed in the baseline), are the same limitation, tracked in [#2297](https://github.com/dailydevops/schemas/issues/2297). The QT3 XQuery 1.0 runner applies the same decision ([#2871](https://github.com/dailydevops/schemas/issues/2871)): its selection excludes every case whose query uses the year `25252734927766555` (17 digits, the largest year of the library), among them the ten `misc-CombinedErrorCodes/FODT0001-*` cases that expect `FODT0001` for date arithmetic. It also excludes `op-subtract-yearMonthDuration-from-dateTime/cbcl-subtract-yearMonthDuration-from-dateTime-002`, which expects `FODT0001` for the year `-25252734927766554` plus a further 3214267297 years, a result of 17 digits ([#3291](https://github.com/dailydevops/schemas/issues/3291)).
- **Conformance.** The cases with serialization assertions and compound assertions are skipped by the runner and are not part of the rate.
- **Compilers older than C# 14.** The API of this package has no C# 14 extension members, so every compiler calls it the same way; the C# 14 calling path of `SchemaValidator.ForSchematron` belongs to the Schematron package.

## Requirements

- .NET Standard 2.0, .NET 10, or .NET 11 (the package targets `netstandard2.0`, `net10.0`, and `net11.0`; the tests run on `net9.0`, `net10.0`, and `net11.0`, and `net9.0` runs the `netstandard2.0` build)
- `NetEvolve.Schemas.Xml` and `NetEvolve.Arguments` as dependencies; on `netstandard2.0` also `Microsoft.Bcl.AsyncInterfaces`, `System.Memory`, and `System.Threading.Tasks.Extensions`

## Related Packages

- [**NetEvolve.Schemas**](https://www.nuget.org/packages/NetEvolve.Schemas/) - Core abstractions: validation limits, resource resolvers, and the validator anchor
- [**NetEvolve.Schemas.Xml**](https://www.nuget.org/packages/NetEvolve.Schemas.Xml/) - XML 1.0 reader and the document tree that the expressions run on
- [**NetEvolve.Schemas.Schematron**](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron/) - ISO Schematron validation on top of this engine

## Documentation

For complete documentation, please visit the [official documentation](https://github.com/dailydevops/schemas/blob/main/README.md).

## Contributing

Contributions are welcome! Please read the [Contributing Guidelines](https://github.com/dailydevops/schemas/blob/main/CONTRIBUTING.md) before submitting a pull request.

## Support

- **Issues**: Report bugs or request features on [GitHub Issues](https://github.com/dailydevops/schemas/issues)
- **Documentation**: Read the full documentation at [https://github.com/dailydevops/schemas](https://github.com/dailydevops/schemas)

## Further reading

- [How SearchValues Saved Us From Scaling Hell](https://daily-devops.net/posts/searchvalues-saved-us-from-scaling-hell/): how SearchValues speeds up string scanning in modern .NET

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/dailydevops/schemas/blob/main/LICENSE) file for details.

---

> [!NOTE]
> **Made with ❤️ by the NetEvolve Team**
> Visit us at [https://www.daily-devops.net](https://www.daily-devops.net) for more information about our services and solutions.
