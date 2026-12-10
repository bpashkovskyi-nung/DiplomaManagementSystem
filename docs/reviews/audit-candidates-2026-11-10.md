# Historical audit candidates — 2026-11-10

This report was first generated read-only by `scripts/AuditBackfill`. After review, the idempotent backfill was applied in one transaction.

## Summary

- Total candidates: **22**
- `HistoricalExact`: **20**
- `HistoricalDerived`: **2**
- `Unknown`: **0** generated candidates
- Source key is deterministic and ready for the later idempotent backfill migration.
- Inserted during backfill: **16**
- Skipped as already present: **6**
- Final `audit_logs` count after backfill: **22**
- Idempotency rerun: **0** inserted; repeated materialized source rows were skipped by `SourceKey`.

## Sources

- existing `audit_logs`;
- `DiplomaAdmissionStepAttempt`;
- `DiplomaDocument`;
- `DiplomaComment`;
- `DefenceDatePreference`;
- `DiplomaTopicVersion`;
- `DiplomaMilestoneProgress`.

## Confidence rules

- `HistoricalExact`: source row stores the actor and timestamp directly.
- `HistoricalDerived`: actor or action is inferred from a durable relation, such as topic submission actor inferred from `Diploma.StudentId`, or generic topic review fields.
- No event was attributed to an unknown actor or fabricated from `UpdatedAt`.

## Raw output

The complete candidate JSON was generated outside the repository at:

```text
C:\Users\bohdan.pashkovskyi\AppData\Local\Temp\audit-candidates-20261110.json
```

The provenance migration and idempotent insert have now been applied. No source table was modified.
