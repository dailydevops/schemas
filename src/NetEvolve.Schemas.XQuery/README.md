# NetEvolve.Schemas.XQuery

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.XQuery.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XQuery/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.XQuery.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XQuery/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

An XQuery 1.0 engine for .NET that compiles a query once and evaluates it against documents of `NetEvolve.Schemas.Xml`. It is built on `NetEvolve.Schemas.XPath`, denies modules and external resources by default, and is the front end for the `xquery` query binding of `NetEvolve.Schemas.Schematron`.

## Installation

```bash
dotnet add package NetEvolve.Schemas.XQuery
```

## Status

| Feature | Status |
| --- | --- |
| XQuery 1.0 | Implemented, see [Conformance](#conformance) |
| XQuery 3.0 | Partial: the language level `XQueryVersion.V30` with the XPath 3.0 grammar and functions |
| XQuery 3.1 | Partial: the language level `XQueryVersion.V31` with the XPath 3.1 grammar and functions |
| XQuery 4.0 | Draft specification, partial: the language level `XQueryVersion.V40` with the XPath 4.0 grammar and functions. It follows the W3C QT4 Community Group draft at `qt4cg/qtspecs` commit `f0c99407` and may change with it |
| Public API | Provisional |
| Schematron `xquery` query binding | Implemented: every expression is a main module body without a prolog ([#2805](https://github.com/dailydevops/schemas/issues/2805)) |
| Schematron `xquery4` query binding | Draft, as the XQuery 4.0 level: every expression is a main module body without a prolog ([#3327](https://github.com/dailydevops/schemas/issues/3327)) |

## Quick Start

The samples need these namespaces:

```csharp
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
```

`XQueryExpression.Compile` throws `XQueryException` for a static error, `Evaluate` for a dynamic one. A compiled query is immutable and safe to share between threads; each evaluation needs its own `XQueryEvaluationContext`.

```csharp
var query = XQueryExpression.Compile("for $i in 1 to 3 return $i * 2");

using var context = new XQueryEvaluationContext();
var result = query.Evaluate(context);
```

Here `result` holds the integers 2, 4, and 6.

`TryCompile` and `TryEvaluate` report errors of the query or its input as a diagnostic instead of throwing. Null arguments, a disposed context, and cancellation still throw.

```csharp
var compiled = XQueryExpression.TryCompile("1 +");
```

Here `compiled.Success` is `false` and `compiled.Diagnostic.Code` is `XPST0003`. `XQueryException.Code` and `Diagnostic.Code` are the local name for a W3C code and `{namespace}local` for every other code. `XQueryException.ErrorObject` holds the third argument of `fn:error`.

### External variables

```csharp
var query = XQueryExpression.Compile("declare variable $limit external; (1 to 10)[. > $limit]");

using var context = new XQueryEvaluationContext();
context.Variables.Set(new XPathQName(string.Empty, "limit"), XdmItem.FromInteger(8));
var result = query.TryEvaluate(context);
```

Here `result.Value` holds the integers 9 and 10. `XQueryEvaluationContext.SetContextItem` sets the context item.

### Host functions

A host function derives from `XPathHostFunction` of `NetEvolve.Schemas.XPath` and is registered with `WithFunction` or `WithLibrary`. It wins over a function of the same name and arity that the query declares.

```csharp
internal sealed class AnswerFunction() : XPathHostFunction(new XPathQName("urn:example:app", "answer"), 0, 0)
{
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = XdmSequence.Create(XdmItem.FromInteger(42));
        return XPathEvaluationStatus.Ok;
    }
}
```

```csharp
var statics = XQueryStaticContext
    .Default.ToBuilder()
    .WithNamespace("app", "urn:example:app")
    .WithFunction(new AnswerFunction())
    .Build();
var query = XQueryExpression.Compile("app:answer()", statics);
```

### Modules

`import module` is resolved at compile time through an `IXQueryModuleResolver`, which returns the module text. The engine never reads a file or a network resource itself.

```csharp
internal sealed class InMemoryModules : IXQueryModuleResolver
{
    public bool TryResolve(
        string targetNamespace,
        string? locationHint,
        CancellationToken cancellationToken,
        out string? moduleSource
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        moduleSource =
            targetNamespace == "urn:example:math"
                ? "module namespace m = 'urn:example:math'; declare function m:twice($x) { 2 * $x };"
                : null;
        return moduleSource is not null;
    }
}
```

```csharp
var statics = XQueryStaticContext.Default.ToBuilder().WithModuleResolver(new InMemoryModules()).Build();
var query = XQueryExpression.Compile("import module namespace m = 'urn:example:math'; m:twice(21)", statics);
```

An import with several location hints asks once per hint. Under XQuery 1.0 the first hint that yields a module wins; from XQuery 3.0 on every hint is asked, the modules of all of them are imported, and the import fails with XQST0059 only when no hint yields a module. An import of a namespace sees every loaded module of that namespace, also one that another import brought in. A cycle of module imports is the static error XQST0093 under XQuery 1.0 only; from 3.0 on a cycle of variables is the dynamic error XQDY0054 when it is read. `fn:load-xquery-module` returns the public variables and functions only; a `context-item` option that does not match the declared type is FOQM0005. Equal text of one target namespace is one module. The base URI of a module is its location hint when that is an absolute URI, otherwise the base URI of the static context.

### Loading modules at run time

Under the XQuery 3.1 level, `fn:load-xquery-module` loads a library module while the query runs. It uses the same `IXQueryModuleResolver` as `import module`, the one of the static context that compiled the query, and no other source: the `location-hints` option is passed to that resolver and never read by the engine itself. A query compiled without a resolver cannot load a module at run time: the call reports `FOQM0006`, and nothing is requested. A resolver that was configured for `import module` therefore also serves the run-time loads of the queries compiled with it.

- The module is compiled once per evaluation and the result is the map of the specification: `variables` holds the value of each variable of the module, `functions` holds one map per function name from the arity to a function item. What the module imports is not part of the result. The function items keep working after the call returned, from a caller with variables of its own.
- The global variables of the module are all computed by the load, so a dynamic error of an initializer is the error of the call. The `variables` option supplies the external variables of the module and of the modules it imports; a value that does not match the declared type is `FOQM0005`, a missing one `XPDY0002`. The `context-item` option is the context item of the initializers.
- Error codes: `FOQM0001` for an empty module URI, `FOQM0002` when the resolver has no module of the namespace, `FOQM0003` for a static error in a module, `FOQM0005`, and `FOQM0006` when loading is denied or an `xquery-version` above 3.1 is requested. A wrong type of an option is `XPTY0004`.
- Under the XQuery 4.0 level a load is not trusted unless the `trusted` option says so. The code of such a module, and the function items that it creates, are denied external resources and external entities, files, collections, transformations, the document validator, and host functions; a further module comes only from the `content` option.
- The limits of `import module` apply to the whole evaluation: the library modules that all loads compile together stay within the module count of the static context, and loads that run inside loaded modules nest no deeper than the chain of imports (16). A breach is the engine error `XQ0001` or `XQ0002`, never an `FOQM` code.
- Not covered yet: `%private` declarations are not hidden from the result ([#3180](https://github.com/dailydevops/schemas/issues/3180)), and a declared context item and default values of external variables of a library module ([#3187](https://github.com/dailydevops/schemas/issues/3187)) are not read, so the type of the `context-item` option is not checked.

### Schema-validated input

The engine is schema-aware only for a host that opts in (see the schema-aware features under the limitations). Without it, a query can still read a source that the host validated against a schema. The host validates the source with the schema package of its choice, for example `NetEvolve.Schemas.Xsd`, and hands the annotated document to the evaluation context as `TypedDocument` (an `IXPathTypedDocument`). The default is `null`, which processes every node as untyped, so a query reads a typed source only when the host hands one in. The engine loads no schema and validates nothing itself.

```csharp
using var context = new XQueryEvaluationContext { TypedDocument = validatedDocument };
context.SetContextItem(XdmItem.FromNode(new XPathNode(validatedDocument.Document)));
```

With a typed document, `fn:data`, the operators, and `instance of` read the type annotations and typed values. With `declare construction preserve`, copying a node whose typed value is namespace-sensitive (`xs:QName`, `xs:NOTATION`, and the types that restrict, list, or unite them) is the error `XQTY0086` where the namespace bindings do not travel with the copy: for an attribute copied on its own, and for an element that is copied with `declare copy-namespaces no-preserve`. A copied element keeps its in-scope namespaces under `preserve`, so that copy is allowed. Under `declare construction preserve`, a copied element or attribute keeps the type annotation and typed value of its source, so the copy answers `instance of` with the type of its source; under `declare construction strip`, the default, copies are untyped.

## Security defaults

- A static context without a module resolver denies every import with `XQST0059`.
- An evaluation context without a resource resolver reaches no external resource, and external entities are off.
- There is **no default work budget** and no default time limit. For queries from untrusted sources, set `WorkBudget` and `CancellationToken` on the evaluation context, and pass a token to `Compile`.
- The construction of nodes is charged to the work budget but does not itself observe the cancellation token, so a query that mostly builds nodes can react late to cancellation.

## Limits

| Limit | Default | Set on | Error |
| --- | --- | --- | --- |
| Nesting of the query text | 100 (max 200) | static context | `XPST0003` |
| Depth of function calls and variable initialization | 200 (max 200) | evaluation context | `{urn:netevolve:schemas:xpath}XP0003` |
| Library modules per compilation | 16 | static context | `{urn:netevolve:schemas:xquery}XQ0001` |
| Chain of imports | 16, fixed | - | `{urn:netevolve:schemas:xquery}XQ0002` |
| Size of one module | 16 MiB, fixed | - | `{urn:netevolve:schemas:xquery}XQ0003` |
| Sequence size, range, string length | 10,000,000, fixed | - | `XP0004`, `XPDY0130`, `XP0006` |
| External resources | 16 | evaluation context | as XPath |
| Work budget | none | evaluation context | `{urn:netevolve:schemas:xpath}XP0010` |

## Supported features

XQuery 1.0: the prolog (version declaration, namespaces, setters, options, global and external variables, user-defined functions), library modules and `import module`, FLWOR expressions with `order by`, quantified, `typeswitch`, `ordered` and `unordered` expressions, pragmas, direct and computed constructors, and the expressions and functions of XPath 2.0.

`XQueryVersion.V10` is the default. `WithVersion(XQueryVersion.V30)` on the static context reads the query, its prolog, and its library modules with the XPath 3.0 grammar and function library, and accepts `xquery version "3.0"` and `xquery encoding "..."`. The other additions of XQuery 3.0 are not implemented yet. `WithVersion(XQueryVersion.V31)` does the same with the XPath 3.1 grammar and functions (maps, arrays, lookup, the arrow operator, the JSON functions), predeclares the prefixes `map`, `array`, and `math` (a declaration of the prefix wins), and accepts `xquery version "3.1"`. The other additions of XQuery 3.1 are not implemented yet. `WithVersion(XQueryVersion.V40)` selects the XQuery 4.0 level, a draft specification pinned to `qt4cg/qtspecs` commit `f0c99407`: the query, its prolog, and its library modules are read with the XPath 4.0 grammar and function library, the predeclared prefixes are those of 3.1 plus `err`, `xq`, and `output`, and `xquery version "4.0"` is accepted. A function can be declared and called in no namespace: an unprefixed name in a declaration is in no namespace while the default function namespace is the initial one (the function namespace), `declare default function namespace ""` is accepted, a call of an unprefixed name finds a function of the module in no namespace before the function of the default function namespace, and a function of a library module in no namespace has to be `%private` (a public one is `XQST0048`). Annotations take the literals of the draft (strings, numbers with a sign, `true()` and `false()`, QName literals, and an empty argument list); `fn:function-annotations` returns them, a partial application and a coerced function keep them, and the annotation assertions of a function test (`%public`, `%private`, and others) are matched. A declared variable is coerced to its type like a `let` clause, and the rules of `declare record` are those of the draft (see the pull request of [#3582](https://github.com/dailydevops/schemas/issues/3582)). Of the other additions, `declare fixed default element namespace` (an `xmlns` attribute of a direct constructor then names the constructed elements only) and decimal format properties of the form `marker:rendition`, with any non-empty string as the minus sign, are implemented. `declare context value` declares a context value that may be any sequence, coerced to the declared type; `declare context item` keeps requiring one item. The level is a draft; its behavior can change when the specification does.

Not supported:

- The XQuery Update Facility, Scripting, and Full Text.
- Schema-aware features: `validate` is rejected with `XQST0075`, `import schema` with `XQST0009`. A host opts in to `import schema` with `XQueryStaticContext.Builder.WithSchemaResolver`: each schema location hint of the declaration (or the namespace alone) is passed to the host's `IXQuerySchemaResolver`, a declaration that no hint resolves is `XQST0059`, and the engine reads no file or network resource itself. The opt-in covers main modules only. With the opt-in, the `validate` expression of a main module (`validate`, `validate lax`, `validate strict`, and `validate type T`) is evaluated through the validator of the host (`XQueryEvaluationContext.SchemaValidator`, for example `validator.ToXPathDocumentValidator()` of `NetEvolve.Schemas.Xsd`); the result is a typed copy, so `fn:id`, `fn:idref`, and `fn:element-with-id` read its ID and IDREF types, and the operand stays untyped. The validation loads no schema document and follows no `xsi:schemaLocation` hint, and the validator serves the expression only: `fn:doc` with `xsd-validation`, `fn:xsd-validator`, and `fn:json-to-xml` with `validate` do not see it. Without a validator of that kind the expression is `XQST0075` at run time, and the errors are `XQTY0030`, `XQDY0061`, `XQDY0027`, `XQDY0084`, and `XQST0104` (raised at run time, when the schema is known). When the query has `import schema` declarations, the validation uses the schema documents that the resolver returned for them, compiled by the host's validator on their own, so the imports replace the schema of the validator for the expression; a query without an import uses the schema of the validator. A document that includes or imports another one has that request denied, so it is compiled without the named document, and a document that is not a schema for its namespace, or cannot be compiled, is `XQST0059` at run time. A second opt-in, `XQueryStaticContext.Builder.WithSchemaTypeValidator` (for example with `validator.ToXPathDocumentValidator()`), lets sequence types and the context item type of a main module use the named atomic types of those documents (`instance of`, `treat as`, `typeswitch`, variable and function types, `declare context item as`, and the type of an `element` test): the host's validator compiles exactly the documents that the resolver returned, on their own and without a resolver, so nothing more is loaded, and `validate` uses that same schema when the validator of the evaluation context is the same object, so the nodes it returns match the types of the query. An imported document that is not a schema for its namespace, or cannot be compiled, is then `XQST0059` when the query is compiled. Named complex types in the type of an `element` test stay `XPST0008` (#3720), and a validated element does not yet match `element(*, T)` as a function parameter or result (#3725). List and union types are not usable as sequence types, as without the opt-in. Library modules stay rejected, and `validate` in them is `XQST0075` (#3521). A source that the host validated is read through `TypedDocument` (see [Schema-validated input](#schema-validated-input)).
- Static typing.
- Serialization. The options of the `output` namespace are ignored without a warning.
- `fn:collection` behaves as in `NetEvolve.Schemas.XPath`: only the collections the host registers on the evaluation context.

## Conformance

The engine is measured against the XQuery 1.0 selection of the W3C QT3 test suite.

<!-- conformance:xquery10:begin -->
**6,590 of 6,590 cases pass, a rate of 100.0%** on `net10.0`. The other 0 are known failures, and 533 skipped cases do not count. The 0 baseline entries are the files of `tests/conformance/baselines/qt3-xq10`, one file per test set that has a known failure (215 test sets), and the run fails on a regression and on a listed case that passes.
<!-- conformance:xquery10:end -->

## Package graph

```
NetEvolve.Schemas.Xml  <-  NetEvolve.Schemas.XPath  <-  NetEvolve.Schemas.XQuery  <-  NetEvolve.Schemas.Schematron
```

## Requirements

.NET Standard 2.0, .NET 10, or .NET 11.

## License

This project is licensed under the [MIT License](https://github.com/dailydevops/schemas/blob/main/LICENSE).
