# EXPath File Module functions

The functions of the EXPath File Module 4.0 (`http://expath.org/ns/file`, baseline `qt4cg/qtspecs` commit
`f0c99407a0db5b0f23fe892f2c6a66602aaece49`, see #3360), on top of the function registry (`Functions/Binding`). One registration file
(`Registration.cs`) stages the group into the default catalog. This is the smaller, safer subset of the module: see "Not offered".

## Deny by default

**Without an opt-in of the host, every function of the module fails with `file:access-denied`** - the ones that read, write, or list, and
the ones that only reveal something (`file:temp-dir`, `file:base-dir`, `file:dir-separator`, `file:exists`, and the rest). Nothing about
the file system is probed before the check. The opt-in is the property `XPathEvaluationContext.FileAccess`, an immutable
`XPathFileAccess` that only the host can set:

```csharp
using var context = new XPathEvaluationContext
{
    FileAccess = new XPathFileAccess(
        readRoots: ["/srv/data/in"],
        writeRoots: ["/srv/data/out"],
        baseDirectory: "/srv/data/in",
        maxReadBytes: 1_048_576,
        maxWriteBytes: 1_048_576,
        maxEntries: 1_000,
        maxTotalWriteBytes: 16_777_216,
        maxCreatedEntries: 1_000),
};
```

An expression cannot set or widen the policy. `Reset` drops it. Everything that is evaluated on a context with a policy has the grant, an
XQuery query included. A context that a processor creates itself (Schematron, the globals of a dynamically loaded XQuery module) has none.

## What a policy allows

- **Roots.** A path is allowed when its canonical form is a root or below one, compared as whole segments (`/srv/data/in-evil` is not
  inside `/srv/data/in`). Reads and questions use the read roots; every write uses the write roots. A write root is not a read root.
- **Relative paths** resolve against `BaseDirectory` (the first root by default), never against the directory of the process.
  `file:base-dir()` and `file:current-dir()` return it.
- **Separate opt-in for writes.** Without write roots, every mutator (`write-*`, `append-*`, `create-dir`, `delete`) is denied.
- **No traversal.** A `..` segment is denied wherever the file system is touched, including one that would stay inside the root.
  `file:resolve-path` and `file:parent` work on the text, normalize `..`, and still deny a result outside the roots.
  A path with a control character, a colon (except a Windows drive letter), a backslash on Unix, a Windows UNC or device prefix, another
  URI scheme, a rooted path that is not fully qualified (`C:x`, `\x`), or a `file:` URI with an authority, a query, a fragment, or an escaped separator is denied.
- **No links.** A symbolic link, junction, or other reparse point below a root is never followed: a path through one is denied (also when
  it dangles, and also when its target is inside the root), and a listing leaves one out. `file:delete` therefore denies a link where the
  specification would remove it.
- **Same refusal everywhere.** A denial is `file:access-denied` whether the target exists or not, before any probe, and its message does
  not name the path. A root directory can be read and listed, but it can never be deleted or overwritten; a directory that is or contains a
  configured root, under whatever name, is not deleted.
- **Configured spelling.** What is checked and opened starts with the root as the host wrote it, not as the expression did.
- **Write-only roots tell nothing.** In a write root that is not a read root, a write that fails because of what is there is
  `file:access-denied` with one message, and `file:write-binary` takes no offset. Whether a write succeeds is still visible.
- **Limits.** `MaxReadBytes` bounds the octets of a read, counted while the file is read (not the length the file system reports);
  `MaxWriteBytes` bounds the size a file has after a write or an append (existing plus new octets; the resulting size of
  `file:write-binary` at an offset); `MaxEntries` bounds a listing. A breach is `file:limit-exceeded`. Reads and decodes also respect
  `MaxStringLength` and `MaxSequenceSize`, and every function is charged to the work budget. A check precedes every open, so a write
  that a limit refuses creates and truncates nothing.
- **Totals per context.** `MaxTotalWriteBytes` (16 MiB by default) bounds the octets of all writes, `MaxCreatedEntries` (1,000) the files
  and directories that are created, both until `Reset`. Deleting gives nothing back.

The two codes `file:access-denied` and `file:limit-exceeded` are implementation-defined; the others are those of the specification
(`not-found`, `io-error`, `exists`, `is-dir`, `no-dir`, `out-of-range`, `unknown-encoding`, `is-relative`).

## Functions

| File             | Functions                                                                                                                            |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| `FilePaths.cs`   | `dir-separator`, `path-separator`, `line-separator`, `base-dir`, `current-dir`, `name`, `parent`, `is-absolute`, `resolve-path`, `path-to-uri`, `path-to-native`, `exists`, `is-dir`, `is-file`, `size`, `last-modified`, `list`, `children` |
| `FileReading.cs` | `read-binary`, `read-text`, `read-text-lines`                                                                                        |
| `FileWriting.cs` | `write-text`, `write-text-lines`, `write-binary`, `append-text`, `append-text-lines`, `append-binary`, `create-dir`, `delete`         |

The functions are visible under `V40` only. The prefix `file` is not declared by default. Parameter names are registered for keyword calls.
The constant folding of the optimizer leaves function calls other than constructor functions alone, so every call reads or writes the file system again.

## Not offered

These are registered so that a call is a clear `file:access-denied` and not an unknown function; they are not implemented, also not with
a write policy: `file:write` and `file:append` (they need the serialization of items), `file:copy`, `file:move`, `file:descendants`,
`file:create-temp-dir`, `file:create-temp-file`, `file:temp-dir`, `file:list-roots`. The recursive forms (`recursive := true()`) of
`file:size`, `file:list`, and `file:delete` are denied as well. A map as `$options` of `file:read-text` and `file:read-text-lines` is
denied; the encoding name as a string is supported (supported encodings: those of `bin:decode-string`).

## Limitations

- The check of a path and its use are two steps. **No untrusted process may write below a root.** On Windows and Linux the opened file is
  verified (`HandlePath.cs`) to lie below the root before it is read, truncated, or written; an empty file can still have been created
  outside before the refusal. Listings, questions, `create-dir`, and `delete` have no such check, and other platforms have none at all.
- A hard link below a root is an ordinary name for its data. The roots themselves are trusted and not checked for links.
- A file that is not a regular file (a named pipe, for one) inside a root is the host's to keep out; opening it can block.
- `file:is-file` is true for everything that is neither a directory nor a device.
- Text is decoded and encoded strictly: a character that the encoding cannot represent, an octet sequence that it does not allow, and a
  character that XML does not allow are `file:io-error`. No byte order mark is written. `file:write-text-lines` uses
  `Environment.NewLine` as the line separator.
- The QT4 runner sets no `FileAccess`, so the cases of the `file-*` test sets that need a working file system keep failing, and only the
  cases that expect `XPTY0004` for a wrong argument type pass (the signatures are checked before the policy is read). The allowed
  behavior is covered by the unit tests of this module.
