# NetEvolve.Schemas.XQuery

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.XQuery.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XQuery/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.XQuery.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.XQuery/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

An XQuery engine for .NET, built on `NetEvolve.Schemas.XPath` and the data model of `NetEvolve.Schemas.Xml`. It is the planned front end for the `xquery` query binding of `NetEvolve.Schemas.Schematron`. This package is a skeleton: it contains no language feature yet.

## Status

| Feature | Status |
| --- | --- |
| XQuery 1.0 | Not implemented |
| XQuery 3.0 | Not implemented |
| XQuery 3.1 | Not implemented |
| Public API | Not implemented |

## Package graph

```
NetEvolve.Schemas.Xml  <-  NetEvolve.Schemas.XPath  <-  NetEvolve.Schemas.XQuery  <-  NetEvolve.Schemas.Schematron
```

XQuery references XPath and never the reverse. The package has no public API yet.

## License

This project is licensed under the [MIT License](https://github.com/dailydevops/schemas/blob/main/LICENSE).
