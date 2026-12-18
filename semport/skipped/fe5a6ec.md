# fe5a6ec — internal/rust: accept U+FFFD in string literals

- **Upstream commit:** fe5a6ecaa4bb74cac327b78ae392a31a1aa14f1d
- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-10-28T15:48:34-07:00 (committed 2026-10-29T14:13:44-07:00)

## Upstream change

`internal/rust.nextRune` used `utf8.DecodeRune` and treated any
`utf8.RuneError` result as an invalid byte sequence. But Go's `DecodeRune`
returns `RuneError` (U+FFFD) in two cases: invalid input (`size <= 1`), and a
real, correctly encoded U+FFFD character (`EF BF BD`, `size == 3`). So
cedar-go rejected literal U+FFFD characters in string literals with
"bad unicode rune". That broke round trips: text that contained U+FFFD could
be written out but not parsed back. The fix adds a `size <= 1` check to the
error condition. The new tests cover a literal U+FFFD, the `\u{fffd}` escape,
and a backslash followed by U+FFFD, which is still rejected as
"bad char escape".

## Why no C# port is needed

The C# code already accepts U+FFFD. It never relied on the Go
`RuneError` sentinel, which was the source of the bug:

- `src/Cedar.Core/Internal/Rust/RustStringHelper.cs` unescapes an
  already-decoded UTF-16 `string`/`ReadOnlySpan<char>`. It does not decode
  runes, and it copies any non-backslash char through unchanged, so a literal
  U+FFFD is kept.
- `\u{fffd}` goes through `ParseUnicodeEscape`. 0xFFFD is not a surrogate,
  and `Rune.IsValid(0xFFFD)` is true, so the escape is accepted.
- A backslash followed by U+FFFD reaches the `default` branch of the escape
  switch and throws "Invalid escape sequence". This matches upstream's
  "bad char escape" rejection.
- `src/Cedar.Core/Internal/Parser/CedarTokenizer.cs` (`ConsumeRune`) uses
  `Rune.DecodeFromUtf8`. That returns `OperationStatus.Done` for the
  well-formed sequence `EF BF BD` and `InvalidData` only for malformed bytes,
  so the tokenizer already makes the distinction that upstream just added.
- `src/Cedar.Schema/Internal/SchemaStringHelper.cs` works on .NET strings in
  the same way and has the same behavior.

Existing tests already round-trip U+FFFD through JSON/text
(`test/Cedar.Tests/Parser/PolicyJsonTextRoundTripTests.cs`,
`test/Cedar.Tests/Json/ValueJsonTests.cs`). Explicit `RustStringTests` cases
for literal and escaped U+FFFD could be added later as optional hardening,
but behavior is already the same as upstream.

## Touched upstream files

- `internal/rust/rust.go`
- `internal/rust/rust_test.go`
