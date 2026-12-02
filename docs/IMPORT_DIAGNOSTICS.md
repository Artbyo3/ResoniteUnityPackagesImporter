# Import diagnostics and fault attribution

## Observability contract

`ReportFailureDetails` attaches fixed typed reasons to original exceptions without
changing their types or local messages. Hierarchy resolution, unsupported prefab
expansion, missing indexed model sources, unavailable templates, and included
serialized skin sources have separate categories. Untagged exceptions retain
type-based classification; raw error text is never used to guess causes.

`ImportReportContext` counts all source failures by safe object type and reason,
independently of the 32-detail sample limit. `ImportFailureReport` renders those
aggregates. `ImportReportService` logs a local report/import-token correlation
summary after saving. Session tokens and precise event times remain excluded
from shareable reports.

At snapshot capture, a local-only item summary records the selected display name,
report token, structure readiness, native readiness, and issue codes. Names are
flattened to one line, unavailable snapshots remain unknown, and no item name is
added to exported report text when `IncludeNamesInReports` is off.

`FileImportTaskScene` wraps the public `ModelImportSettings.MaterialMapper`
delegate with one `ModelImportFailureState` per model. Normal results return
unchanged. The first non-cancellation callback error is retained and rethrown
with its original type and stack for subsequent interruption reporting at the
`Materials` phase. Unexplained interruptions stay explicitly unexplained; no
dummy material, texture substitution, import retry, or internal reflection is
added.

## Verification

- `Tests/AnonymousReportDiagnosticsTests.cs` covers reason privacy, aggregate
  counts after sample saturation, concurrent updates, isolated snapshots,
  local-only correlation, original native error preservation, cancellation, and
  per-model isolation.
- `Tests/PrefabObjectLookupTests.cs` exercises unresolved-target tagging.
- See [action-gate diagnostics](IMPORT_ACTION_DIAGNOSTICS.md) for local gate
  evidence and exact-input replay, [scene composition](SCENE_PREFAB_COMPOSITION.md)
  for shared scene/prefab reconstruction, and [serialized meshes](UNITY_SERIALIZED_MESHES.md)
  for serialized skin decoding.
- The single consolidated live acceptance checklist lives in
  [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
