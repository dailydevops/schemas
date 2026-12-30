# NetEvolve.Schemas

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.svg)](https://www.nuget.org/packages/NetEvolve.Schemas/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.svg)](https://www.nuget.org/packages/NetEvolve.Schemas/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

The format-agnostic core of the NetEvolve schema libraries: the validator contract, the result model, validation limits, and external resource resolvers. Format packages build on it to read and validate XML-based schema formats; it does not read any schema format by itself.

## Features

- Validator contract - `ISchemaValidator` validates a stream, a span, memory, or a sequence of bytes or characters, synchronously or asynchronously, see [Quick Start](#quick-start)
- Result model - an immutable `ValidationResult` of `ValidationIssue` entries with stable diagnostic codes and one-based document locations, see [Result model](#result-model)
- Bounded validation - `ValidationLimits` with finite defaults and ceilings, see [Configuration](#configuration)
- Deny-by-default resources - external resources are refused unless an `IResourceResolver` is set, and `SandboxedFileSystemResourceResolver` serves `file` URIs below one root directory, see [External resources](#external-resources)
- Building blocks for format packages - `SchemaValidatorBuilder<TBuilder, TValidator>`, `SchemaValidatorBase`, `DocumentSource`, `ValidationIssueCollector`, `SchemaSourceHolder`, and `ResourceLoader`, see [Writing a format package](#writing-a-format-package)
- Diagnostic code ranges - `DiagnosticCode` (printed as `NES` and four digits) and the `DiagnosticRanges` of each package, see [Diagnostic codes](#diagnostic-codes)

## Installation

### NuGet Package Manager

```powershell
Install-Package NetEvolve.Schemas
```

### .NET CLI

```bash
dotnet add package NetEvolve.Schemas
```

### PackageReference

```xml
<PackageReference Include="NetEvolve.Schemas" Version="x.y.z" />
```

`x.y.z` stands for a released version; the available versions are listed on the [package page on nuget.org](https://www.nuget.org/packages/NetEvolve.Schemas).

## Quick Start

`SchemaValidator` is the anchor for the format entry points. A format package adds a `For<Format>()` method to it as a C# 14 extension member, which returns a fluent builder:

- `WithLimits` sets the `ValidationLimits`.
- `WithResolver` sets the `IResourceResolver` for external resources.
- `Build` and `BuildAsync` create an immutable, thread-safe `ISchemaValidator`.

`ISchemaValidator` validates a `Stream`, `ReadOnlySpan<byte>`, `ReadOnlySpan<char>` (a `string` binds to it), `ReadOnlySequence<byte>`, or `ReadOnlySequence<char>` synchronously, and a `Stream`, `ReadOnlyMemory<byte>`, `ReadOnlyMemory<char>`, `ReadOnlySequence<byte>`, or `ReadOnlySequence<char>` asynchronously. The optional `systemId` is the base URI of the document and appears in the locations of the issues.

The samples in this readme use `ForFake()`, a placeholder for the entry point of a real format. They need these namespaces:

```
using System;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.FileSystem;
```

```csharp
var limits = ValidationLimits.Default.WithMaxDepth(64).WithMaxIssues(100);
var validator = await SchemaValidator
    .ForFake()
    .WithLimits(limits)
    .WithResolver(new SandboxedFileSystemResourceResolver("schemas"))
    .BuildAsync(cancellationToken);

await validator.ValidateAsync("<root/>".AsMemory(), "file:///documents/root.xml", cancellationToken);
```

## Usage

### Result model

A validation returns a `ValidationResult`. It is immutable and thread-safe.

| Member | Meaning |
| --- | --- |
| `IsValid` | `true` when there is no error and no dropped error. |
| `Issues` | The `ValidationIssue` list, at most `MaxIssues` entries. |
| `IsTruncated` | `true` when the issue list is not exhaustive. |
| `HasDroppedErrors` | `true` when at least one dropped issue had severity `Error`. |

A `ValidationIssue` carries a stable `DiagnosticCode` (printed as `NES` and four digits), an `IssueSeverity`, a message, a `DocumentLocation` (one-based line and column, zero meaning unknown), and the constraint identifier of the specification when there is one. A schema that cannot be compiled throws a `SchemaCompilationException` that carries the compilation issues.

The following builds a result by hand to show the model:

```csharp
var issue = new ValidationIssue(
    CoreDiagnosticCodes.DepthLimitExceeded,
    IssueSeverity.Error,
    "The element depth exceeds the limit of 64.",
    new DocumentLocation("file:///documents/root.xml", 3, 14)
);
var result = new ValidationResult([issue]);

var isValid = result.IsValid;
var first = result.Issues[0].ToString();
```

Here `isValid` is `false` and `first` is `NES0002 Error file:///documents/root.xml(3,14): The element depth exceeds the limit of 64.`.

### External resources

External resources are deny by default. Unless a resolver is configured, every request for an external resource is refused: the builder uses `DenyAllResourceResolver`, which never opens anything, and the refusal is reported with the diagnostic code `NES0100`.

To allow resources, pass an `IResourceResolver` to `WithResolver`. The package ships `SandboxedFileSystemResourceResolver`, which serves `file` URIs below one root directory and refuses everything else. Any other resolver implements `IResourceResolver`, which must be thread-safe when the validator is shared and must report a refusal through its result instead of throwing. `ResourceRequest.ResolvedUri` is the authoritative absolute identifier when it is set, so a resolver uses it as is, while `Reference` and `BaseUri` are informational; `ResourceResult.SystemId` is the final URI after redirects. `HttpResourceResolver` fetches `http` and `https` resources and is deny by default: the scheme and host allow lists of `HttpResourceResolverOptions` are empty, private, loopback, and link-local addresses are refused, redirects are followed by the resolver and checked against the allow lists again, and the response size and the time of one resolution are limited (`NES0007` for an oversize body). It blocks the calling thread and is the only code in the package that uses `System.Net.Http`. A resolver that performs I/O implements `IAsyncResourceResolver` (`ResolveAsync` returns a `ValueTask<ResourceResult>`; cancellation surfaces as a canceled task). The synchronous core never awaits it; `ToAsyncResolver()` lifts an `IResourceResolver` to the async contract. A resolver that can also list collections (for `fn:collection` and `fn:uri-collection` in the XPath package) implements `ICollectionResourceResolver`. `SandboxedFileSystemResourceResolver` does so only when constructed with `allowDirectoryEnumeration: true`; it then lists the direct files of a directory below the root, ordinal-sorted, and skips links that leave the root.

```csharp
var resolver = SchemaValidator.ForFake().Resolver;
var request = new ResourceRequest(
    ResourceKind.SchemaDocument,
    "types.xsd",
    "file:///schemas/main.xsd",
    "file:///schemas/types.xsd"
);

using var resolved = resolver.Resolve(in request, cancellationToken);
```

Here `resolved.Status` is `ResourceStatus.Denied`.

### Writing a format package

A format package derives its builder from `SchemaValidatorBuilder<TBuilder, TValidator>` and its validator from `SchemaValidatorBase`. The base class funnels every `Validate` and `ValidateAsync` overload into one `ValidateCore` method that receives a `DocumentSource`: a `ref struct` that exposes the input as bytes or characters, as a span or a sequence, with its `Kind`, `Length`, and `SystemId`. A `ValidationIssueCollector` implements the drop policy of `MaxIssues` once, so no format handles it itself: it keeps at most `MaxIssues` issues, records a drop in `IsTruncated` and `HasDroppedErrors`, and `Stop` appends a final error issue and ignores the rest.

A builder that holds a schema document keeps it in a `SchemaSourceHolder`. `FromBytes` and `FromChars` copy a span or a sequence, so the caller may reuse its buffer afterwards; `FromStream` keeps the stream unread and never disposes it. `GetBytes`, `GetChars`, and `PrefetchAsync` (which reads with `ReadAsync` and observes the token at every read) enforce `MaxResourceSize` and throw a `SchemaCompilationException` with `NES0007` above it. The bytes of a stream that was read are kept, so a second build does not read it again, even if it cannot seek.

A format that loads further resources (an include, an import) uses a `ResourceLoader`. It resolves the reference against its base, calls the `IResourceResolver`, caps the size at `MaxResourceSize`, and counts every request against `MaxExternalResources`, refused and missing ones included (`RequestCount`). `Load` returns a `ResourceLoadResult` with a `ResourceLoadStatus` (`Loaded`, `Failed` for a recoverable problem, `LimitExceeded`), the `Content`, the `SystemId` after redirects, and the `Code` and `Message` of a failure: `NES0100` denied, `NES0101` base missing, `NES0102` not found, `NES0103` invalid reference, `NES0006` too many resources, `NES0007` resource too large. The loader returns data only, so each format turns it into its own issue type.

### Diagnostic codes

`DiagnosticCode` wraps a number and prints it as `NES` and four digits. `DiagnosticRanges` assigns each package a range, and `CoreDiagnosticCodes` holds the codes of this package.

| Range | Owner |
| --- | --- |
| 1-999 | `NetEvolve.Schemas` (`DiagnosticRanges.Core`) |
| 1000-1999 | `NetEvolve.Schemas.Xml` |
| 2000-2999 | `NetEvolve.Schemas.XPath` |
| 3000-3999 | `NetEvolve.Schemas.Schematron` |
| 4000-4999 | `NetEvolve.Schemas.Xsd` |
| 5000-5999 | `NetEvolve.Schemas.DependencyInjection` |
| 6000-8999 | Reserved |
| 9000-9999 | Consumers (`DiagnosticRanges.Consumer`) |

## Configuration

The limits of a validation are `ValidationLimits`, which is immutable. Every limit is finite, and the limits that have a ceiling reject larger values. `ValidationLimits.Default` applies unless a builder gets other limits through `WithLimits`. A `With...` method returns a copy.

| Limit | Default | Ceiling |
| --- | --- | --- |
| `MaxIssues` | 1,000 | none |
| `MaxInputSize` | 64 MiB | 1 TiB (1,099,511,627,776) |
| `MaxDepth` | 256 | 10,000 |
| `MaxAttributesPerElement` | 1,024 | none |
| `MaxEntityExpansion` | 10,000,000 | none |
| `MaxEntityDepth` | 16 | 1,000 |
| `MaxExternalResources` | 16 | none |
| `MaxResourceSize` | 16 MiB | 2,000,000,000 |
| `MaxPatternLength` | 4,096 | 16,384 |
| `MaxArchiveCompressionRatio` | 100 | none |
| `MaxArchiveEntries` | 10,000 | none |

`MaxInputSize` counts bytes for byte and stream input and characters for character input. `MaxEntityExpansion` counts characters. `MaxPatternLength` counts UTF-16 code units of one `pattern` facet value (XSD); a longer pattern is a schema error, and a value above the ceiling of 16,384 (four times the default) is rejected by `WithMaxPatternLength`. `MaxResourceSize` counts bytes of one resolved resource, and `MaxExternalResources` counts the resources of one validation or compilation. `MaxArchiveCompressionRatio` is the highest ratio of inflated to compressed size of one archive entry above 1 MiB, and `MaxArchiveEntries` counts the entries of one archive (XSLT packages in ZIP archives). The defaults are provisional until they are benchmarked.

## Limitations

- **Compilers older than C# 14.** `SchemaValidator.For<Format>()` is a C# 14 extension member. A compiler without extension member syntax calls the public static extension class of the format package directly, named `<Format>SchemaValidatorExtensions` and declared in the namespace `NetEvolve.Schemas`:

  ```csharp
  var builder = FakeSchemaValidatorExtensions.ForFake();
  ```

- **Provisional limit defaults.** The defaults of `ValidationLimits` are provisional until they are benchmarked.
- **Sandboxed file system resolver.** The file system can change between the check and the open (time of check to time of use). Case sensitivity follows the host. A name with a colon is refused on every platform. A symbolic link or junction is served only when its final target is below the root, and a link whose target cannot be determined is refused. The root directory itself is trusted and never checked for links.
- **Placeholder samples.** The samples use a placeholder format because they exercise the core package only.

## Requirements

- .NET Standard 2.0, .NET 10, or .NET 11 (the package targets `netstandard2.0`, `net10.0`, and `net11.0`; the tests run on `net9.0`, `net10.0`, and `net11.0`, and `net9.0` runs the `netstandard2.0` build)
- `NetEvolve.Arguments` as a dependency; on `netstandard2.0` also `Microsoft.Bcl.AsyncInterfaces`, `System.Memory`, and `System.Threading.Tasks.Extensions`

## Related Packages

- [**NetEvolve.Schemas.Xml**](https://www.nuget.org/packages/NetEvolve.Schemas.Xml/) - XML 1.0 reader and document tree with a line and column on every node
- [**NetEvolve.Schemas.XPath**](https://www.nuget.org/packages/NetEvolve.Schemas.XPath/) - XPath engine that evaluates compiled expressions against the document tree
- [**NetEvolve.Schemas.Xsd**](https://www.nuget.org/packages/NetEvolve.Schemas.Xsd/) - XML Schema validation
- [**NetEvolve.Schemas.Schematron**](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron/) - ISO Schematron validation
- [**NetEvolve.Schemas.DependencyInjection**](https://www.nuget.org/packages/NetEvolve.Schemas.DependencyInjection/) - registers validators with `Microsoft.Extensions.DependencyInjection`

## Documentation

For complete documentation, please visit the [official documentation](https://github.com/dailydevops/schemas/blob/main/README.md).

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
