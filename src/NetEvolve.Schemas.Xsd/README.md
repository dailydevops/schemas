# NetEvolve.Schemas.Xsd

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.Xsd.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.Xsd/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.Xsd.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.Xsd/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

Compiles XML Schema (XSD) documents into an immutable, thread-safe validator and validates XML instances against it, from characters, bytes, sequences, streams, or an already loaded document tree. XSD 1.0 and XSD 1.1 are supported, each with a measured conformance rate; XSD 1.1 is the default version.

This readme describes the state of the main branch at the time of writing; the sections [Conformance](#conformance) and [Known limitations](#known-limitations) say what is missing. The package is published on [nuget.org](https://www.nuget.org/packages/NetEvolve.Schemas.Xsd); the install lines below use it.

## Features

- XSD 1.0 schema compilation - include, import, redefine, identity constraints, wildcards, derivation checks, and the built-in datatypes
- XSD 1.0 instance validation - content models, attributes, `xsi:type`, `xsi:nil`, `ID` and `IDREF`, identity constraints, and `ENTITY` values
- Version selection per validator - `WithVersion(XsdVersion.V10)` is strict XSD 1.0; the default is XSD 1.1 (see [Version selection](#version-selection))
- Tree validation with an annotated result - `ValidateTree` validates a loaded document tree and returns the issues with the validity, the type, and the defaulted attributes of every node
- Schema location hints - `xsi:schemaLocation` and `xsi:noNamespaceSchemaLocation` of an instance can load schema documents through the resolver; off by default
- Secure by default - every external resource is refused unless a resolver is set, a document type declaration of an instance is rejected unless enabled, and every run is bounded by the validation limits
- Coded diagnostics - every issue carries a stable code (`NES4xxx`), a severity, the constraint, and the line and column

## Installation

### NuGet Package Manager

```powershell
Install-Package NetEvolve.Schemas.Xsd
```

### .NET CLI

```bash
dotnet add package NetEvolve.Schemas.Xsd
```

### PackageReference

```xml
<PackageReference Include="NetEvolve.Schemas.Xsd" Version="x.y.z" />
```

`x.y.z` stands for a released version; see the package page for the available versions.

## Quick Start

`SchemaValidator.ForXsd()` creates the builder. Add the schema documents, build the validator once, and validate any number of instances with it. A failed constraint is an issue with severity `Error`, a stable code, a message, and a location; the `systemId` of the instance is the source of the location. A schema with an error never yields a validator: `Build` and `BuildAsync` throw one `SchemaCompilationException` that carries every issue.

The samples in this readme run in an async method that has a `CancellationToken cancellationToken`. They need these namespaces:

```
using System;
using System.Collections.Generic;
using System.IO;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
```

```csharp
const string schema = """
    <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
      <xs:element name="order">
        <xs:complexType>
          <xs:sequence>
            <xs:element name="quantity" type="xs:positiveInteger"/>
          </xs:sequence>
          <xs:attribute name="id" type="xs:ID" use="required"/>
        </xs:complexType>
      </xs:element>
    </xs:schema>
    """;

var validator = await SchemaValidator.ForXsd().AddSchema(schema.AsMemory()).BuildAsync(cancellationToken);
var result = await validator.ValidateAsync(
    """<order id="o1"><quantity>0</quantity></order>""".AsMemory(),
    "file:///orders/1.xml",
    cancellationToken
);
```

Here `result.IsValid` is `false`, and the single issue has the code `NES4625` (a value below the minimum of the type) at line 1 of `file:///orders/1.xml`.

## Usage

### Input kinds

The schema is added with `AddSchema`, as `ReadOnlyMemory<char>`, `ReadOnlyMemory<byte>`, or a `Stream`; the `systemId` is the base URI of the document, which `include` and `import` resolve against. `ReadOnlyMemory` input is copied, so the caller may reuse its buffer after `AddSchema` returns. A stream is read from its current position at `Build` or `BuildAsync` and is never disposed. The bytes of a stream are kept, so a second `Build` does not read it again, even if it cannot seek. `AddSchemaLocation(reference, namespaceName)` names a document that `Build` loads through the resolver as `ResourceKind.SchemaDocument`, with the namespace in `ResourceRequest.NamespaceUri`; a document with another target namespace is a schema error. An instance is validated with `Validate` (synchronous) or `ValidateAsync` from a `Stream`, `ReadOnlyMemory<char>`, `ReadOnlyMemory<byte>`, `ReadOnlySequence<char>`, or `ReadOnlySequence<byte>`; the synchronous overloads also take spans, and a `string` binds to the `ReadOnlySpan<char>` overload.

In the sample, `schemaStream` and `instanceStream` are streams over the schema document and over `<order>7</order>`.

```csharp
var validator = await SchemaValidator
    .ForXsd()
    .AddSchema(schemaStream, "file:///order.xsd")
    .BuildAsync(cancellationToken);

var fromStream = await validator.ValidateAsync(instanceStream, "file:///order.xml", cancellationToken);
var fromBytes = validator.Validate("<order>seven</order>"u8, "file:///order.xml", cancellationToken);
```

Here `fromStream` is valid, and `fromBytes` has one issue with the code `NES4616` (a value that is not of the type). The validator is immutable and thread-safe; the builder is not.

### Version selection

The version is a property of the validator, set with `WithVersion` before the build and readable as `Version`:

| Selection | Meaning |
| --- | --- |
| `XsdVersion.V11` (the default) | XSD 1.1. Every 1.1 construct is wired, including the datatypes `xs:precisionDecimal` and `xs:error`, so no 1.1 construct raises a "not supported yet" schema error (`NES4060` to `NES4077` are no longer reported). |
| `XsdVersion.V10` | Strict XSD 1.0. Every XSD 1.1 construct is a schema error with a code from `NES4020` to `NES4037` ("not allowed in strict 1.0 mode"). |

The sample builds a schema with the `xs:precisionDecimal` datatype, which exists in XSD 1.1 only, under both versions:

```csharp
const string schema = """
    <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
      <xs:simpleType name="price"><xs:restriction base="xs:precisionDecimal"/></xs:simpleType>
    </xs:schema>
    """;

var codes = new List<string>();
foreach (var version in new[] { XsdVersion.V11, XsdVersion.V10 })
{
    try
    {
        _ = await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema(schema.AsMemory())
            .BuildAsync(cancellationToken);
    }
    catch (SchemaCompilationException exception)
    {
        codes.Add($"{version}: {exception.Issues[0].Code}");
    }
}
```

Here `codes` holds only `V10: NES4112`: the schema builds under XSD 1.1, and strict 1.0 has no such datatype, so the reference does not resolve. A validator for XSD 1.0 is built like this:

```csharp
var validator = await SchemaValidator
    .ForXsd()
    .WithVersion(XsdVersion.V10)
    .AddSchema(schema.AsMemory())
    .BuildAsync(cancellationToken);
```

The default is XSD 1.1; see [XSD 1.1 status](#xsd-11-status). A schema that uses only XSD 1.0 constructs builds and validates under both versions.

### Streaming and tree validation

Every `Validate` and `ValidateAsync` call runs one pass over the events of the reader against the schema that was compiled once. Only the paths that need a document tree build one:

| Feature | Runs | Notes |
| --- | --- | --- |
| Content models, attributes, datatypes, `xsi:type`, `xsi:nil`, wildcards | streaming | No tree is built. |
| `ID`, `IDREF`, and `ENTITY` values | streaming | The check exists only when the schema names a type that needs it. |
| Identity constraints (`key`, `keyref`, `unique`) | streaming | The selector and field paths are evaluated on the events. |
| Assertions (`xs:assert`) | needs a subtree | Part of XSD 1.1: the subtree of an element with assertions is buffered and the assertions are evaluated at its end tag. A violation is reported as `cvc-assertion`. |
| `ValidateTree` with the annotated result | tree | Validates a loaded `XmlTree` or one element of it, and returns a copy of the content with the annotations. |

A `Stream` input passed to `ValidateAsync` is read in chunks and parsed incrementally; the identity-constraint and assertion listeners are event driven, so only the subtree of an element with assertions is held (bounded by the limits). The synchronous `Validate(Stream)` still reads the whole stream into pooled memory (up to `MaxInputSize`) first.

`IXsdValidator.ValidateTree` takes a document tree of the `NetEvolve.Schemas.Xml` package and returns an `XsdAnnotatedResult`: the `Result` with the issues, which equal those of the streaming path for the same content, and the `Document`, a copy of the tree whose nodes carry the annotations. `TryGetAnnotation` reads the validity, the type name (an anonymous type gets a synthetic name: the namespace `urn:netevolve:schemas:xsd:anonymous:` plus the escaped system identifier of its schema document, and the local name `type-n` for its position among the anonymous types of that document), whether the element is nilled, and the typed value of a node. The copy also holds what the schema adds: a defaulted attribute is an attribute node after the specified ones, and `IsSpecified` is `false` for it.

```csharp
var tree = XmlDocumentLoader.Load("<order><quantity>12</quantity></order>".AsSpan());

var annotated = validator.ValidateTree(tree, cancellationToken);

var order = annotated.Document.Document.FirstChild;
var found = annotated.TryGetAnnotation(order, out var annotation);
```

Here `found` is `true`, `annotation.Validity` is `XsdValidity.Valid`, and the defaulted attribute `priority` is the first attribute of `order`, with the value `3` and `IsSpecified` `false`. `ValidateTree(tree, element)` validates the subtree that starts at one element. The tree path reads schema location hints like the streaming path, and it sees no document type declaration, because the document model keeps none (#731).

### Schema-aware XPath

`ToXPathSchemaProvider()` exposes the named simple types of the compiled schema as an `IXPathSchemaProvider`, so the user-defined atomic types of the XSD work in `cast as`, `castable as`, `instance of`, and as constructor functions, and its list and union types work in `cast as`, `castable as`, and `instance of` (a list reports its item type name, a union its member type names in declaration order; a list or union that has an anonymous item or member type is not in scope, and neither has a constructor function). The provider holds the schema set and the datatype assessor only, so it stays collectable with the validator, and every call for the same validator returns the same instance. Register it with `XPathStaticContext.Builder.WithSchemaProvider`. `XsdSchemaImporter` implements the `ISchematronSchemaImporter` of the XPath package on top of it, so a Schematron validator that registers it with `WithSchemaImporter` resolves the types of an `xsl:import-schema` declaration that has a `schema-location`: the importer compiles the schema document and hands out its named simple types. Limitation: the schema document is compiled alone, so an `xs:include` or `xs:import` inside it is not fetched, because the importer has no resolver of its own. `ISchematronSchemaImporter` lives in the `NetEvolve.Schemas.XPath` package, so this package does not reference the Schematron package. The registration sample is in the [Schematron README](https://github.com/dailydevops/schemas/blob/main/src/NetEvolve.Schemas.Schematron/README.md) (section "Importing schema types").

`ValidateAndQuery` validates a loaded tree and, when the instance is valid, evaluates an XPath 2.0 expression against the annotated tree with the provider registered. An invalid instance is not queried: `IsEvaluated` is `false` and `Value` is empty. The static context argument carries the namespace prefixes of the expression.

```csharp
var context = XPathStaticContext.Default.ToBuilder().WithNamespace("t", "urn:example:types").Build();

var outcome = validator.ValidateAndQuery(
    tree,
    "count(/t:root/t:share[. castable as t:SmallPercent])",
    context,
    cancellationToken
);
```

Limitations: only named simple types are in scope (the built-in types are resolved by the XPath engine), and `ValidateAndQuery` still evaluates against an untyped view (set the `XsdAnnotatedResult` as the typed document for typed evaluation, as shown below), and the provider exposes no element or attribute declarations yet.

`XsdAnnotatedResult` implements `IXPathTypedDocument`. Setting it as `XPathEvaluationContext.TypedDocument` makes `fn:data`, operators, and casts atomize with the typed values of the annotated tree, and makes `instance of` and `treat as` test the annotated type, including derived types:

```csharp
var typed = validator.ValidateTree(tree, cancellationToken);
var statics = XPathStaticContext
    .Default.ToBuilder()
    .WithNamespace("t", "urn:example:types")
    .WithSchemaProvider(validator.ToXPathSchemaProvider())
    .Build();

using var evaluation = new XPathEvaluationContext { TypedDocument = typed };
evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(typed.Document.Document)));
var value = XPathExpression.Compile("fn:data(/t:root/t:share) + 1", statics).Evaluate(evaluation);
```

Under XPath 4.0 the type annotation functions describe what the typed document holds: `fn:node-type-annotation` and `fn:atomic-type-annotation` report an anonymous atomic type without a `name` entry (its `base-type`, `primitive-type`, `matches`, and `constructor` work as for a named type), `fn:node-type-annotation` reports the anonymous or named complex type of an element (`variety`, `base-type`, and `simple-content-type`), and `fn:schema-type` finds the named complex types of the schema. The typed value of a node carries the user-defined atomic type of its item, the item type of a list, or the accepting member of a union, which `fn:type-of` reports by the nearest named type. Two anonymous types are never deep-equal, and an evaluation without the schema provider in its static context reports an anonymous type as its nearest named ancestor.

Without a typed document an evaluation behaves exactly as before. Limitations: the annotation of a user-defined type carries a handle only for atomic simple types, named or anonymous, that the schema provider resolves (register it, as above); a list or union type annotates as its built-in base type, and so does a complex type for `instance of`; `schema-element()` and `schema-attribute()` parse and match in the XPath engine, but the schema provider of a compiled XSD exposes no element or attribute declarations yet, so a name in these kind tests is not found through it.

`ToXPathDocumentValidator()` gets the validator as an `IXPathDocumentValidator`, which `XPathHostSlots.DocumentValidator` takes: a document that `fn:doc` loads with `xsd-validation` then carries the schema defaults and types, and one that is not valid raises FODC0014. `lax` also accepts a root element without a declaration and assesses what is declared below it. The resolver and `WithSchemaLocationHints` of the builder are not used on this path: hints are followed only with `use-xsi-schema-location`, through the resolver of the context and only under `trust-external`, and a hint that is refused or cannot be used raises FODC0014; a validator built without any schema validates against hints alone. Limitations: a type that only a hinted schema defines cannot be named in an expression; the two-argument `fn:doc` is XPath 4.0, which `XPathExpression.Compile` does not enable yet, and a Schematron run does not assign the validator yet (#3145).

### Compilers older than C# 14

`SchemaValidator.ForXsd()` is a C# 14 extension member. A compiler without extension member syntax calls the public static extension class directly, named `XsdSchemaValidatorExtensions` and declared in the namespace `NetEvolve.Schemas`. It returns the same builder:

```csharp
var builder = XsdSchemaValidatorExtensions.ForXsd();
```

### Schema location hints

An instance can name schema documents with `xsi:schemaLocation` and `xsi:noNamespaceSchemaLocation`. By default the hints are ignored and no location is accessed. `WithSchemaLocationHints(true)` loads the named documents through the resolver of the builder, which refuses everything unless another one is set. In the sample, `directory` holds the file `order.xsd`, a schema for an `order` element of type `xs:int`.

```csharp
var validator = await SchemaValidator
    .ForXsd()
    .WithSchemaLocationHints(true)
    .WithResolver(new SandboxedFileSystemResourceResolver(directory))
    .BuildAsync(cancellationToken);

var result = await validator.ValidateAsync(
    """
    <order xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
           xsi:noNamespaceSchemaLocation="order.xsd">seven</order>
    """.AsMemory(),
    new Uri(Path.Combine(directory, "order.xml")).AbsoluteUri,
    cancellationToken
);
```

Here the hinted schema is loaded from `directory`, and the result has one issue with the code `NES4616`. A hinted schema document may refer to components of the configured schema (import its namespace) but cannot redeclare them. Its identity constraints, ID, and entity checks run.

### Dependency injection

`AddXsdValidator` and `AddKeyedXsdValidator` (namespace `Microsoft.Extensions.DependencyInjection`, package `NetEvolve.Schemas.DependencyInjection`) register a lazily compiled singleton `IXsdValidator`. `AddKeyedXsdValidator` also accepts `KeyedService.AnyKey`: the schema and configure callbacks then run once for each requested key and receive that concrete key, and each key gets its own cached validator.

## Configuration

### Resolver defaults

A schema document with `include`, `import`, `redefine`, or `override` reads the documents it names through the `IResourceResolver` of the builder. The default is `DenyAllResourceResolver`: every request is refused with the code `NES0100`, so no schema document and no hint can reach the file system or the network unless the caller sets a resolver with `WithResolver`. The package `NetEvolve.Schemas` ships `SandboxedFileSystemResourceResolver`, which serves files below one root directory and refuses everything outside it. In the sample, `directory` holds `main.xsd`, which includes `types.xsd`.

```csharp
var path = Path.Combine(directory, "main.xsd");
var main = new ReadOnlyMemory<byte>(await File.ReadAllBytesAsync(path, cancellationToken));
var systemId = new Uri(path).AbsoluteUri;

string? deniedCode = null;
try
{
    _ = await SchemaValidator.ForXsd().AddSchema(main, systemId).BuildAsync(cancellationToken);
}
catch (SchemaCompilationException exception)
{
    deniedCode = exception.Issues[0].Code.ToString();
}

var validator = await SchemaValidator
    .ForXsd()
    .WithResolver(new SandboxedFileSystemResourceResolver(directory))
    .AddSchema(main, systemId)
    .BuildAsync(cancellationToken);
var result = validator.Validate("<order>7</order>", null, cancellationToken);
```

Here `deniedCode` is `NES0100`, and the validator that has the resolver is built and accepts the instance.

### Limits

`WithLimits` takes a `ValidationLimits`; every limit is finite and bounded by a ceiling. A run that exceeds a limit stops with a core code (`NES0001` to `NES0007`) instead of exhausting memory.

| Limit | Default |
| --- | --- |
| `MaxIssues` | 1,000 (a larger result is truncated, and `IsTruncated` is `true`) |
| `MaxInputSize` | 64 MiB (bytes for byte and stream input, characters for char input) |
| `MaxDepth` | 256 |
| `MaxAttributesPerElement` | 1,024 |
| `MaxEntityExpansion` | 10,000,000 characters |
| `MaxEntityDepth` | 16 |
| `MaxExternalResources` | 16 per validation or compilation |
| `MaxResourceSize` | 16 MiB per resolved resource and per schema document given to `AddSchema` |

```csharp
var validator = await SchemaValidator
    .ForXsd()
    .WithLimits(ValidationLimits.Default.WithMaxIssues(1).WithMaxDepth(32))
    .AddSchema(schema.AsMemory())
    .BuildAsync(cancellationToken);

var result = validator.Validate("<list><n>a</n><n>b</n></list>", null, cancellationToken);
```

Here the result has one issue, and `IsTruncated` is `true`.

A schema document over `MaxResourceSize` ends the build with a `SchemaCompilationException` whose issue has the code `NES0007`. Before the schema sources moved to the shared `SchemaSourceHolder`, the same condition was reported as `NES0001` against `MaxInputSize`; `MaxInputSize` now bounds instances only.

The documents that a schema names with `include`, `import`, `redefine`, or `override`, and the schema location hints of an instance, are loaded by the shared `ResourceLoader` of `NetEvolve.Schemas`, which counts every request against `MaxExternalResources` and caps each resource at `MaxResourceSize` with `NES0007`. A relative location without an absolute base URI is still passed to the resolver, with `ResolvedUri` set to `null`, so a custom resolver can serve it; the default resolver refuses it with `NES0100`.

### Document type declarations

A document type declaration in an instance ends the run with a reader error by default. `WithDtdProcessing(true)` reads the internal subset, so `ENTITY` and `ENTITIES` values are checked against its unparsed entity declarations. Only the internal subset is read; the entities of an external subset are not visible.

### XML 1.1 instances

An instance that declares `version="1.1"` ends the run with a reader error by default. `WithXml11Processing(true)` reads it by the rules of XML 1.1; instances that declare XML 1.0 are read as before.

## Requirements

- .NET 10.0 or higher, or any runtime that implements .NET Standard 2.0 (the tests also run the `netstandard2.0` build on .NET 9)
- The package targets `netstandard2.0`, `net10.0`, and `net11.0`
- Depends on `NetEvolve.Schemas`, `NetEvolve.Schemas.Xml`, `NetEvolve.Schemas.XPath`, and `NetEvolve.Arguments`; on `netstandard2.0` it also depends on `Microsoft.Bcl.AsyncInterfaces`, `System.Memory`, and `System.Threading.Tasks.Extensions`
- The call `SchemaValidator.ForXsd()` needs C# 14; older compilers use the named class (see [Compilers older than C# 14](#compilers-older-than-c-14))

## Related Packages

- [**NetEvolve.Schemas**](https://www.nuget.org/packages/NetEvolve.Schemas/) - The format-agnostic core: validator contract, result model, validation limits, and resource resolvers
- [**NetEvolve.Schemas.Xml**](https://www.nuget.org/packages/NetEvolve.Schemas.Xml/) - XML 1.0 reader, document tree, datatypes, and DTD validation
- [**NetEvolve.Schemas.XPath**](https://www.nuget.org/packages/NetEvolve.Schemas.XPath/) - The XPath engine behind identity constraints and assertions
- [**NetEvolve.Schemas.Schematron**](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron/) - ISO Schematron validation with SVRL output
- [**NetEvolve.Schemas.DependencyInjection**](https://www.nuget.org/packages/NetEvolve.Schemas.DependencyInjection/) - Registration of the validators with `Microsoft.Extensions.DependencyInjection`

## Documentation

For complete documentation, please visit the [official documentation](https://github.com/dailydevops/schemas/blob/main/README.md).

### XSD 1.1 status

XSD 1.1 is the default version, and every 1.1 construct is wired; the XSTS cases that still fail are listed under [Conformance](#conformance). Conditional inclusion (the `vc:` attributes `minVersion`, `maxVersion`, `typeAvailable`, `typeUnavailable`, `facetAvailable`, and `facetUnavailable`) is applied to every schema document while it is read, before the loader follows `xs:include`, `xs:import`, `xs:redefine`, and `xs:override`, and before the construct gate and the compile steps see it (#1422); strict `V10` does not apply the `vc:` attributes. Open content is wired: the builder compiles `xs:openContent` (modes `interleave`, `suffix`, and `none`) and the `xs:defaultOpenContent` of the schema document (with `appliesToEmpty`) into the complex type definitions, and the validator accepts the wildcard elements in the places that the mode allows; an extension that narrows or re-modes inherited open content, and a restriction that allows more open content than its base type, are located schema errors (`NES4063` and `NES4064` are no longer reported). Assertions on complex types (`xs:assert`), the assertion facet of simple types (`xs:assertion`), the `xs:explicitTimezone` facet of the date and time types, the override of schema components (`xs:override`), the negated wildcards (the `notNamespace` and `notQName` attributes of `xs:any` and `xs:anyAttribute`), and the type alternatives (`xs:alternative` with the `inheritable` attribute of attribute declarations) are wired. The `targetNamespace` attribute of local element and attribute declarations, the `ref` attribute of `xs:key`, `xs:unique`, and `xs:keyref`, and a list of several substitution group heads are wired too (#1429, #824): the builder compiles them and the validator accepts a member of several groups wherever any head is allowed. The builder compiles `xs:assert`, `xs:assertion` and `xs:explicitTimezone` and the validator evaluates them (at the end tag of the element for `xs:assert`, with the value of the element or attribute bound to `$value` for `xs:assertion`), with the limitations of the assertion listener and the facet evaluator (the `xpathDefaultNamespace` attribute is honored on `xs:assert`, `xs:assertion`, and the `xs:selector` and `xs:field` of identity constraints, with `xs:schema` as the default; on `xs:alternative` too; the assertions of the item type of a list are checked for every item, and a union accepts the first member that is valid including its own assertions, #949). The builder compiles the `xs:alternative` children of an element declaration into its type table, and the validator selects the type when the attributes of the element are complete, before `xsi:type` is applied: the first alternative whose `test` is true wins, then the alternative without a `test`, then the declared type. A `test` sees the attributes of the element, including the attributes that an ancestor declared `inheritable`, and nothing else (no child, no parent). A `test` that raises a dynamic error is false (Structures 1.1, section 3.12.4), a `test` that is not valid XPath and a type that is not derived from the declared type are located schema errors (`xpath-valid`, `ta-props-correct`), and `xsi:type` must be derived from the selected type. Limitations: the `test` is compiled with the full XPath 2.0 of the XPath package, not the subset that Structures 1.1 requires at least; the attributes that a default adds are not visible to a `test`. The `defaultAttributes` attribute of `xs:schema` and the `defaultAttributesApply` attribute of complex types are wired too (#1426): the builder adds the attribute group that the schema document names to every complex type that does not opt out, and intersects its wildcard with the one of the type. A schema document reads its own `defaultAttributes`, so an included document does not inherit it, and an unresolved reference is a located schema error. `xs:override` is a compile-time transformation of the schema documents, so nothing evaluates it, and an override that fails to compile is a located schema error (`NES4065` is no longer reported for it). The type `xs:error` is built in under the default version (#1431): its value space is empty, so an element or attribute of that type, a list of it, or an `xsi:type` that names it is invalid whenever a value is present, a union skips it as a member, and a type table can select it as an alternative to make an element invalid (`NES4077` is no longer reported; strict `V10` still has no such type, so a reference to it is an unresolved reference). The type `xs:precisionDecimal` is built in under the default version too (#64, #1431; `NES4076` is no longer reported; strict `V10` has no such type): the lexical space, the partial order, the scale, and the facets `totalDigits`, `maxScale`, and `minScale` follow the W3C note, so the not-yet-supported table is empty. The default builder is verified to build and run a schema that uses `xs:assert`, `xs:alternative`, and `xs:openContent`, and strict `V10` still rejects those constructs with the codes `NES4020` to `NES4037`. The conformance run observes the cases of XSD 1.1 of the test suite under the default version and reports their rate apart from the rate of XSD 1.0 (see [Conformance](#conformance)); the cases that still fail are listed one by one, with the reason and where an issue exists the issue, in the known-failures lists of XSD 1.1.

### Conformance

The conformance run executes the W3C XML Schema Test Suite (XSTS), pinned by checksum in `tests/conformance/suites/xsts.json`; no part of the suite is committed. It selects the accepted cases of XSD 1.0 and of XSD 1.1 and runs the schema tests through the schema compiler and the instance tests through the validator, the cases of XSD 1.0 in strict `V10` mode and the cases of XSD 1.1 under `V11`, the default. The rate is passed / (passed + known failures), truncated to one decimal, and it is reported per version as the Conformance workflow publishes it in its job summary on every target framework leg for the rows `NetEvolve.Schemas.Xsd XSTS 1.0 schema tests`, `NetEvolve.Schemas.Xsd XSTS 1.0 instance tests`, `NetEvolve.Schemas.Xsd XSTS 1.1 schema tests`, and `NetEvolve.Schemas.Xsd XSTS 1.1 instance tests`. The first table is XSD 1.0; the rate of XSD 1.0 in strict mode is not changed by the 1.1 runs.

<!-- conformance:xsd10:begin -->
| Part | Applicable | Passed | Known failures | Rate |
| --- | --- | --- | --- | --- |
| Schema tests | 14364 | 14341 | 23 | 99.8% |
| Instance tests | 25017 | 24988 | 29 | 99.8% |
| Both | 39381 | 39329 | 52 | 99.8% |
<!-- conformance:xsd10:end -->

The last row adds the two published rows; the job summary shows no row for the sum. The selection also leaves the excluded cases of XSD 1.0 out of these counts: cases whose status is not accepted, whose expected outcome is not definite, or that depend on a processor feature that the runner does not model. Every known failure is a case of the committed baseline in `tests/conformance/baselines/xsts/`, and it is listed with its reason and, where a bug issue exists, its issue in `tests/NetEvolve.Schemas.Xsd.Tests.Integration/SchemaTests/known-failures.txt` and `tests/NetEvolve.Schemas.Xsd.Tests.Integration/InstanceTests/known-failures.txt`.

XSD 1.1, under the default version:

<!-- conformance:xsd11:begin -->
| Part | Applicable | Passed | Known failures | Rate |
| --- | --- | --- | --- | --- |
| Schema tests | 15305 | 15300 | 5 | 99.9% |
| Instance tests | 26235 | 26231 | 4 | 99.9% |
| Both | 41540 | 41531 | 9 | 99.9% |
<!-- conformance:xsd11:end -->

The selection also leaves the excluded cases of XSD 1.1 out of these counts, for the same reasons as in XSD 1.0 and because the conformance run still excludes the cases of the `xs:precisionDecimal` datatype, although the datatype is implemented (#64). The known failures of XSD 1.1 are listed with their reasons in `tests/NetEvolve.Schemas.Xsd.Tests.Integration/SchemaTests/known-failures-11.txt` and `tests/NetEvolve.Schemas.Xsd.Tests.Integration/InstanceTests/known-failures-11.txt`; every entry is a documented deviation where this library follows XSD 1.1 and the suite expectation is inherited from XSD 1.0 or predates a resolution of the working group. For example, the schema case `particlesK006` of `msMeta-Particles_w3c` is in the schema list: the restriction is valid by content model subsumption (XSD 1.1 Part 1, 3.9.6 and 3.4.6), and the suite expectation is inherited from XSD 1.0 (see `docs/xsd/system-xml-schema-deviations.md`). Because the 1.1 lists are not empty, the cases of XSD 1.1 do not all pass; the rates above are the measured values. A regression and an unexpected pass fail the run. To reproduce the numbers, run the conformance tests of the integration project on one leg, with a file in `GITHUB_STEP_SUMMARY` to receive the rows:

```powershell
$env:GITHUB_STEP_SUMMARY = "$PWD/summary.md"
dotnet test --project tests/NetEvolve.Schemas.Xsd.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/*/*[Category=Conformance]"
```

The summary file then also holds the row `NetEvolve.Schemas.Xsd`, which counts the cases of XSD 1.0 and XSD 1.1 together. Both tables are generated from the conformance run and the committed baselines (see `tests/conformance/suites/README.md`); the tests `XsdReadmeConformanceTests` check only that the generated blocks are present.

### Known limitations

- XSD 1.1 is the default; no 1.1 feature is unsupported, and the known failures of the XSTS 1.1 cases are listed under [Conformance](#conformance). The assertions of complex types and the assertion facet and the explicitTimezone facet of simple types are wired (#318, #1191, #1430).
- Incomplete schemas are accepted in strict XSD 1.0 mode for the type and the substitution group head of an element declaration and for the item and member types of a list or union (#956): the schema compiles and only an element that uses the missing type is invalid (cvc-type.1). A missing base type, attribute, attribute group, or model group is still rejected, and so is every missing component under XSD 1.1.
- The enumeration facet of a restriction is evaluated for hexBinary and base64Binary by comparing the decoded octets, but not for QName and NOTATION, and not for a list of binary items or a binary member of a union (a union member of a binary type compares the lexical forms ordinally); the other facets of a user-defined simple type are evaluated. The enumeration of a union type compares in the value space of the member that accepts the value for members of the decimal, integer, float, double, duration, date and time, and boolean families; for every other member, including members that are lists or unions, it compares the lexical forms ordinally after whitespace handling.
- Substitution groups are wired: the validator accepts a member of the group wherever the head is allowed. Circular redefinitions of one component build with the redefinition of the outermost document. The XSTS 1.0 instance tests `schU4.i` and `schU5.i` of `msMeta-Schema_w3c` stay in the known-failures list as an accepted, documented deviation: the specification does not say what several redefinitions of one component in a circle mean, the working group marked the schema tests of these groups indeterminate (bugzilla 4136), and the verdict `valid` of this library is correct under every reading of the redefinitions, while the suite expects `invalid`. They are not bugs ([#1511](https://github.com/dailydevops/schemas/issues/1511)); the deviation is recorded in `docs/xsd/system-xml-schema-deviations.md`. A group (XSD 1.0) or attribute group that is redefined without a reference to itself is checked against the original. `xs:include`, `xs:import`, and `xs:redefine` otherwise work through the resolver.
- The datatype `xs:precisionDecimal` follows the W3C note "An XSD datatype for IEEE floating-point decimal" (XSD 1.1 only, #64, #1431): the lexical space, the partial order (NaN is incomparable with every value, `-0` equals `0`), the scale that keeps trailing zeros, and the facets `totalDigits`, `maxScale`, and `minScale`. A violation of `maxScale` or `minScale` in an instance is reported under `cvc-datatype-valid`, and an invalid restriction of the two facets under `st-restrict-facets`, because the catalog has no rule of their own; the type has no `XsdValue` form and is not part of the XPath casting.
- The model of the document tree holds no document type declaration, so a tree validation can differ from the streaming path for an instance that depends on one (#731); the XPath evaluator reads type annotations and typed values when the `XsdAnnotatedResult` is set as `XPathEvaluationContext.TypedDocument`.
- The synchronous `Validate(Stream)` buffers the input completely before the run; `ValidateAsync(Stream)` is incremental, see [Streaming and tree validation](#streaming-and-tree-validation).

The differences to `System.Xml.Schema` that the differential run finds over the XSTS cases of XSD 1.0 are listed in the [deviation list](https://github.com/dailydevops/schemas/blob/main/docs/xsd/system-xml-schema-deviations.md): each is classified as a place where this library follows the specification, an equivalent difference in issue positions, or a defect that a bug issue tracks.

`XsdValidatorBuilder.WithSystemXmlSchemaCompatibility` turns on the compatibility mode: a `[Flags]` value of the enum `XsdSystemXmlSchemaDeviations` selects, per switch, one documented deviation for which the validator then reproduces the behavior of `System.Xml.Schema` instead of following the specification. Every switch is off by default, a call replaces the earlier selection, and the property `SystemXmlSchemaDeviations` reads the current selection. A difference that the deviation list marks as a position difference or a defect has no switch. `UseDotNetPatternDialect` runs patterns on the backtracking .NET regular expression engine, bounded only by one second per match, so use it for trusted schemas only.

## Contributing

Contributions are welcome! Please read the [Contributing Guidelines](https://github.com/dailydevops/schemas/blob/main/CONTRIBUTING.md) before submitting a pull request.

## Support

- **Issues**: Report bugs or request features on [GitHub Issues](https://github.com/dailydevops/schemas/issues)
- **Documentation**: Read the full documentation at [https://github.com/dailydevops/schemas](https://github.com/dailydevops/schemas)

## Further reading

- [Alphabet Soup: The Format Buffet Nobody Ordered](https://daily-devops.net/posts/alphabet-soup-file-formats/): where common data formats break, and why validating them matters

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/dailydevops/schemas/blob/main/LICENSE) file for details.

---

> [!NOTE]
> **Made with ❤️ by the NetEvolve Team**
> Visit us at [https://www.daily-devops.net](https://www.daily-devops.net) for more information about our services and solutions.
