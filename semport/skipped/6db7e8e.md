# 6db7e8e — internal/parser: improve 4in6 roundtripping

- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-11-09T14:26:43-08:00 (authored 2026-11-05T11:28:16-08:00)
- **Subject:** internal/parser: improve 4in6 roundtripping

## Rationale

Upstream fixes a bug where an IPv4-mapped IPv6 ("4in6") `IPAddr` did not
round-trip. Go's `netip.Addr.String()` prints such addresses in dotted form
(`::ffff:192.0.2.128`), but Cedar's parser rejects that form. That made
`String()`, `MarshalCedar()` and `MarshalJSON()` produce text that could not be
parsed back. The fix changes `IPAddr.String()` to print 4in6 addresses as hex
groups (`::ffff:c000:280`), adding `/<bits>` only when the prefix is not full
width. `MarshalJSON` now always uses `i.String()`, where before it had a
separate full-prefix branch that called `Addr().String()`.

The C# port already behaves this way, so no code change is needed:

- `src/Cedar.Types/CedarIpAddress.cs` `FormatValue()` checks whether .NET's
  `IPAddress.ToString()` output for any IPv6 address contains a `.`. If it does,
  it prints the address as RFC 5952 hex groups with `FormatCanonicalIpv6`. This
  covers 4in6 (`::ffff:a.b.c.d`) and also the other dotted forms .NET can
  produce (IPv4-compatible `::a.b.c.d`, `::ffff:0:a.b.c.d`). It appends
  `/<prefix>` only when the prefix is not full width, which matches the new Go
  `String()`.
- `MarshalCedar()` uses `FormatValue()`, and
  `src/Cedar.Core/Internal/Json/CedarValueJsonConverter.cs` (the
  `case CedarIpAddress` branch) builds the JSON `ip` argument from
  `MarshalCedar()`. So JSON already uses the same formatting, as the upstream
  `MarshalJSON` change now does.
- Existing tests already check the hex output for 4in6, e.g.
  `test/Cedar.Tests/Types/CedarIpAddressTests.cs` `[InlineData("::ffff:c000:0280", "::ffff:c000:280")]`
  and the `/24` and `/120` variants.

The rest of the commit is Go test infrastructure only:
- The table-driven `TestIP` was restructured into parse/print/JSON round-trip
  checks with alias and pairwise-inequality checks. The cases are the same as,
  or extend, cases C# already covers.
- `FuzzPolicyJSONTextRoundtrip` now also compares evaluation results.
- New fuzz seed JSON files were added under
  `internal/parser/testdata/roundtrip-seeds/`.
cedar-dotnet has no Go-style fuzz harness, so none of this needs porting.

## Files touched upstream

- `types/ipaddr.go`
- `types/ipaddr_test.go`
- `internal/parser/policy_fuzz_test.go`
- `internal/parser/testdata/roundtrip-seeds/datetime-values.json`
- `internal/parser/testdata/roundtrip-seeds/decimal-values.json`
- `internal/parser/testdata/roundtrip-seeds/duration-values.json`
- `internal/parser/testdata/roundtrip-seeds/ipaddr-4in6-edges.json`
- `internal/parser/testdata/roundtrip-seeds/ipaddr-4in6-methods.json`
- `internal/parser/testdata/roundtrip-seeds/ipaddr-4in6.json`
- `internal/parser/testdata/roundtrip-seeds/ipaddr-v4-v6.json`
