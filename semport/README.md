# Semport Commit Ledger Instructions

Commit ledger of the github.com/cedar-policy/cedar-go upstream for this C# semport.

Check and update inspiration/cedar-go (a git repo). You can copy or clone it if it's not there:

```
cp -r /path/to/cedar-go inspiration/cedar-go
# or
git clone https://github.com/cedar-policy/cedar-go.git inspiration/cedar-go
```

## Tracking Start Date

Tracking began on **January 6, 2026** with commit `69d8817` (cedar-go HEAD at time of project setup). All commits from this date forward are tracked in `ledger.tsv`. The semport workflow will port the cedar-go codebase into C# incrementally, processing each upstream commit in chronological order.

## Workflow

The semport workflow (see `semport/semport.dot`) processes commits **one at a time in chronological order**:

1. **Fetch** - Find the earliest commit with disposition "new" in the ledger (or fetch new commits from upstream if none exist)
2. **Analyze** - Examine this single commit's semantic changes (not just syntax)
3. **Decide** - Determine if the change needs to be ported to our C# codebase
4. **Plan** - Create concrete port tasks with file:line references (if porting)
5. **Implement** - Port the semantic changes using C# idioms (or skip if acknowledging)
6. **Validate** - Test that ported changes work correctly (`dotnet build && dotnet test`)
7. **Update Ledger** - Mark this commit as "implemented" (if ported) or "acknowledged" (if skipped)
8. **Loop** - Return to step 1 to process the next commit

Processing one commit at a time ensures semantic dependencies are preserved and allows incremental validation.

Run `attractor --validate semport/semport.dot` to check the graph. Run the
pipeline from a dedicated checkout with a clean working tree and index and a
configured push upstream. The pipeline pushes each completed disposition before
moving to the next upstream commit. Each run processes up to ten dispositions,
leaving any remaining entries in the ledger for the next run. When using
Attractor's signed-in providers, run
`attractor semport/semport.dot --auto-approve`.

The validation stage builds the solution and runs the four unit-test suites.
If a repair still fails validation, the pipeline discards the port edits,
checks that the restored solution builds, and records the failed attempt under
`semport/wedged/`. A failed scope check or tool error stops the run. Attractor
keeps the tool logs under `.ai/attractor-logs/` by default.

## Commit Disposition

- **new**: we have not yet analyzed this commit for porting
- **implemented**: we analyzed this commit and made corresponding changes to our C# codebase
- **acknowledged**: we recorded a deliberate skip or deferred the port after a failed repair
