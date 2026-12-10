# Audit log baseline — 2026-11-10

## Scope

Read-only inspection of the current `audit_logs` table, durable source tables and production mutation paths. No code or database data was changed during this baseline.

## Current audit table

- Total records: **6**
- Entity types: **1** (`Diploma`)
- Actions: **4**
  - `AssignReviewer`: 2
  - `Admit`: 2
  - `OverrideSupervisor`: 1
  - `AdminRollbackSupervisorConfirmation`: 1
- Actors: **1**
- Sessions linked: **1**
- First record: `2026-06-23 20:07:02` Europe/Kyiv
- Last record: `2026-11-10 11:37:16` Europe/Kyiv

The existing records are all diploma actions performed by the same administrator. There is no audit read service or Admin Activity Log page yet.

## Durable historical sources

| Source | Rows | Historical value |
|---|---:|---|
| `audit_logs` | 6 | exact for already-recorded actions |
| `diploma_admission_step_attempts` | 0 | no rows available in current database |
| `diploma_documents` | 0 | no rows available in current database |
| `diploma_comments` | 14 | author/time/comment evidence |
| `defence_date_preferences` | 0 | no rows available in current database |
| `diploma_topic_versions` | 1 | topic/status timestamps and stored review actors where populated |
| `diploma_milestone_progress` | 0 | no rows available in current database |

## Existing live audit coverage

Currently written:

- secretary reviewer assignment;
- secretary admit;
- secretary defence-date confirmation;
- secretary supervisor override;
- secretary comments and admission-step override;
- defence-session archive;
- the recent administrator rollback of Kostrets Vitalii.

Not currently written:

- student supervisor selection, topic submission and readiness;
- supervisor confirmation/rejection, topic review and checkpoint actions;
- automatic workload-limit rejection;
- department-head topic decisions;
- normal admission checkpoint completion;
- student file/date actions;
- admin CRUD/imports, roles, groups, limits and session setup.

## Historical reconstruction limits

Exact actor and event time cannot be reconstructed for most old lifecycle transitions. `Diploma.UpdatedAt` only identifies the latest update and does not identify the actor or changed property.

Backfill candidates with meaningful evidence are currently limited mainly to:

- existing audit rows;
- comments and their authors/timestamps;
- topic version fields;
- any future source rows created after the corresponding features are used.

No historical event should be attributed to the bootstrap administrator merely because the actor is unknown. Unknown and inferred events must remain explicitly marked.

## Baseline conclusion

The first implementation priority is the read-only Admin Activity Log and complete live auditing. Historical candidate generation must run separately and must not insert records until its provenance and confidence report has been reviewed.
