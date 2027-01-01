# EXPath File Module functions

The functions of the EXPath File Module 4.0 (`http://expath.org/ns/file`, baseline `qt4cg/qtspecs` commit
`f0c99407a0db5b0f23fe892f2c6a66602aaece49`, see #3360), on top of the function registry (`Functions/Binding`). One registration file
(`Registration.cs`) stages the group into the default catalog. The functions that go beyond reading, listing, and plain writes need a second opt-in: see "Extended functions".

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

An expression cannot set or widen the policy, and the extended functions need a second opt-in (below). `Reset` drops it. Everything that is evaluated on a context with a policy has the grant, an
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
(`not-found`, `io-error`, `exists`, `is-dir`, `no-dir`, `out-of-range`, `unknown-encoding`, `is-relative`, `cyclic`).

## Functions

| File             | Functions                                                                                                                            |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| `FilePaths.cs`   | `dir-separator`, `path-separator`, `line-separator`, `base-dir`, `current-dir`, `name`, `parent`, `is-absolute`, `resolve-path`, `path-to-uri`, `path-to-native`, `exists`, `is-dir`, `is-file`, `size`, `last-modified`, `list`, `children` |
| `FileReading.cs` | `read-binary`, `read-text`, `read-text-lines`                                                                                        |
| `FileWriting.cs` | `write-text`, `write-text-lines`, `write-binary`, `append-text`, `append-text-lines`, `append-binary`, `create-dir`, `delete`         |
| `FileTrees.cs`   | `write`, `append`, `copy`, `move`, `descendants`, `create-temp-file`, `create-temp-dir`, `temp-dir`, `list-roots`, and the recursive forms of `size`, `list`, `delete` (second opt-in) |

The functions are visible under `V40` only. The prefix `file` is not declared by default. Parameter names are registered for keyword calls.
The constant folding of the optimizer leaves function calls other than constructor functions alone, so every call reads or writes the file system again.

## Extended functions: a second opt-in

`file:write`, `file:append`, `file:copy`, `file:move`, `file:descendants`, `file:create-temp-file`, `file:create-temp-dir`, `file:temp-dir`,
`file:list-roots`, and the recursive forms (`recursive := true()`) of `file:size`, `file:list`, and `file:delete` are available only when the host
sets `XPathFileAccess.AllowExtendedFunctions`, which is `false` by default, also for a policy that has write roots (`policy.WithExtendedFunctions()`
returns a policy with the same roots and limits). Without it each call is `file:access-denied`, before the arguments are looked at, so a host
that upgrades keeps exactly the access that it granted. With it, an expression can delete a tree below a write root, move a tree, create files and
directories, and walk a tree; the rules of the policy still hold:

- **Roots.** The source of `file:copy` needs a read root and its target a write root; the source of `file:move` needs a read root and a write root, the
  target a write root. A root, or a directory that contains a root, is never moved or deleted. Parents of a target are created inside the write root.
- **No links.** A link is never followed, copied, listed, or named; a recursive delete removes a link itself and never its target; a `file:move`
  renames what is there, a link included.
- **Limits during the walk.** `file:descendants` and the recursive forms count every entry that they meet against `MaxEntries` (and the sequence limit)
  while walking, so a deep or wide tree stops early; a recursive delete walks, and is bounded, before the first entry is removed. `file:copy` counts
  the octets and the created files and directories against `MaxWriteBytes`, `MaxTotalWriteBytes`, and `MaxCreatedEntries` before it creates anything,
  and counts the octets again while it copies. `file:move` is a rename, so it creates only missing parents (and fails with `file:io-error` where the platform cannot rename).
- **Copy and move rules.** A file replaces a file; a file goes into an existing directory under its own name; a directory goes to a new path or into an existing
  directory under its own name. `file:copy` merges into a directory that is already there (its files are overwritten, the others are kept); `file:move` refuses it
  (`file:exists`), and neither puts a directory on a file (`file:exists`). Copying or moving a directory into itself is `file:cyclic`; a copy or move onto the same
  path changes nothing. Every destination of a copy is checked before the first entry is created, so a name or a link that the guard refuses stops the copy as a whole.
- **The `recurse` callback.** It is code of the expression and can change the tree while a walk is running, so the way to a directory is checked for links again after the callback has said yes.
- **`file:write` and `file:append`** serialize the items with the rules and parameters of `fn:serialize` (Serialization 4.0), encode them, and apply the limits of
  the write functions before the file is opened. `byte-order-mark` writes the mark when the file is new or empty, not again on an append.
- **`file:descendants($dir, $options)`** returns the absolute paths of all files and directories below the directory (a directory with a trailing separator), ordered by name
  within each directory. `depth` (non-negative integer, empty for none) limits the levels below the directory (`0` is the children only), `filter`
  (`fn($path) as xs:boolean?`) selects what is returned, and `recurse` (`fn($dir) as xs:boolean?`) decides whether a directory is entered; the empty sequence counts as false.
- **`file:create-temp-file` and `file:create-temp-dir`** create a new, empty entry whose name is the prefix, 16 random hexadecimal digits, and the suffix, with `CreateNew` semantics, in
  the given directory or in the first write root. Prefix and suffix are names: no separator, colon, or control character. The entry counts as a created entry.
- **`file:temp-dir`** is the first write root, and **`file:list-roots`** the read roots, as configured: the temporary directory of the process and the drives of the machine are never revealed,
  and a root that can only be written is not listed.

## Not offered

`$options` of `file:read-text` and `file:read-text-lines` is an encoding name or an options map (supported encodings: those of `bin:decode-string`). The map has `encoding` (empty infers it), `fallback` (default `false`: an octet sequence that the encoding does not allow, or a character that XML does not allow, is `file:io-error`; `true` replaces each with U+FFFD), and `normalize-newlines` (default `true`; `file:read-text-lines` always splits at every newline). Other keys are ignored, a value of the wrong type is XPTY0004. The options only change how a file that the policy allows is decoded.

`file:append-text` with `UTF-16` writes a big-endian byte order mark when the file is empty or new, and keeps the order of a file that starts with a little-endian mark; in a root that is only written, nothing is read and no mark is written. `file:name` resolves the escapes of the last segment of a `file:` URI (text only; a bad escape stays as written). `fn:system-properties()?#supports-file-library` is `true` exactly when the host has set `FileAccess`.
`file:write('.', ...)` is refused as a write to a root (`file:access-denied`), not reported as `file:is-dir`.
