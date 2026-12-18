# db4d4dc — Merge pull request #206 from strongdm/pevm/enforce-datetime-range

- **Upstream commit:** db4d4dcc3dd819149353333edaf53d4a7b2b34ae (merge of 341963f and 3117bc7)
- **Subject:** Merge pull request #206 from strongdm/pevm/enforce-datetime-range — "force all datetime paths to use range check"
- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-11-03T16:53:33-08:00

## Rationale

This is a GitHub merge commit with no semantic content of its own. The
combined diff (`git show db4d4dc --cc`) is empty, so the merge resolved no
conflicts. Its diff against the first parent (341963f) is exactly the
change from the merged branch commit:

- 3117bc7 "types: force all datetime paths to use range check". The ledger
  marks it `implemented`, ported in cedar-dotnet commit d36c93d. The C#
  date-only and full parse paths already range-check through
  `CreateFromParts`, so that port added only regression tests to
  `test/Cedar.Tests/Types/CedarDatetimeTests.cs`.

Both parents (341963f and 3117bc7) are already ported, so this merge needs
no further work.

## Touched upstream files (via the merged branch)

- `types/datetime.go`
- `types/datetime_test.go`
