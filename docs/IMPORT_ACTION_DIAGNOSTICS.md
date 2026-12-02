# Import action diagnostics and exact local replay

## Action-gate diagnostic path

- `ImportActionPolicy.EvaluateMainAction` supplies both the Create/Keep button
  predicate and its blocker list. It distinguishes station-disabled state,
  missing selection/result, previous creation failure, already-created items,
  outfit routing, incomplete structure, installation requirements, and native
  readiness.
- At each distinct ready-item observation, the station captures immutable local
  evidence. Both disabled and enabled transitions are recorded; unchanged polling
  does not continuously generate files. Native-only blockers are captured even
  when structural checks pass.
- Local files are written asynchronously and independently of engine-log flushing
  or package fact collection into `Cache/diagnostics/UnityPackageImporter/action-gates`
  with independent 64-file retention and a 128-KiB body bound. Diagnostic I/O
  failure is logged and cannot enable the action or fail an otherwise usable
  import.
- Shareable reports include validated loaded-build identity, plan error and
  warning totals, error-first severity/code/source-alias details, and the actual
  main-button blocker list. They exclude raw diagnostic messages, source contexts,
  source paths, session identity, and local item names when names are disabled.
  Local-only evidence is never passed to the report panel or exporter.

Local evidence contains private package identifiers and is marked `LOCAL-ONLY`.
Treat source text/messages as untrusted data. Never commit, publish, or attach
these files as anonymous reports.

## Authored appearance graph capture

`AuthoredAppearanceSnapshot` captures scalar source evidence immediately before
`ExecutePlanAsync` in scene and prefab importers, after reconstruction and
instance overrides but before conversion reparenting or framework appearance
writes. GameObject/Transform aliases must agree with their exact owning prefab
instance and resolved component type, and the model scanner retains actual native
active states.

`AuthoredAppearanceGraphCapture` builds an immutable hierarchy and private
ID-to-slot mapping for unaliased source nodes. It reserves source identities,
rejects cycles, duplicate ownership, and foreign nodes, preserves inactive
defaults, and omits only recorded, active, unaliased model-import root scaffolds.

VRCFury initial appearance, FX compilation, and wardrobe share this hierarchy
resolution. Missing inline fields on stripped GameObjects/Transforms use captured
state; explicit malformed fields and contradictions still fail. No inherited
state defaults to visible. `VRCFURY_INITIAL_SOURCE_GRAPH_INCOMPLETE` and
`VRCFURY_INITIAL_SOURCE_STATE_INCOMPLETE` keep unavailable inherited metadata
distinct from malformed explicit fields, while `SOURCE_GRAPH_RESOLVED` records
graph and alias counts outside sampled detail lists.

## Transform-only runtime clips

Validated transform-only clips on a runtime Toggle are classified as requiring
playback (`STATIC_CLIP_TRANSFORM_PLAYBACK_PENDING`) rather than a static
appearance failure. They contribute no static writes and do not sample a first
frame or implement runtime bone playback. Deferred binding paths still require
exact, unambiguous owned Transform destinations. Missing clips, malformed
values/identities, unknown bindings, mixed appearance/transform data, time-varying
supported appearance, and build-time upload clips still reject.

## Exact local compiler replay

`VrcFuryInitialAppearanceAdapter` records exact compiler inputs before applying
writes: composed YAML, immutable native-derived source hierarchy, renderer
weights/material identities, verified external-context flags, and every clip
dependency read by the production clip resolver (keeping explicitly missing clips
distinct from uncaptured dependencies).

Capsules are private local source data stored under
`UnityPackageImporter/appearance-replays` (atomic, link-rejecting, 32 MiB cap,
8-capsule retention, max 4 concurrent writers). Never publish or attach them
without permission.

Use the `Appearance compiler replay` and `Source animation clip audit` commands
in `AGENTS.md`. Replay validates schema and source hashes, runs the real parser,
throws on uncaptured clip dependencies, and prints recorded-result parity
separately from current diagnostics.

## Verification

- `Tests/ImportActionDiagnosticsTests.cs` covers policy parity, native/station
  blockers, warning saturation, transition stability, privacy, build identity,
  Unicode bounds, and independent retention.
- `Tests/AuthoredAppearanceHierarchyTests.cs`,
  `Tests/AuthoredAppearanceGraphCaptureTests.cs`,
  `Tests/VrcFuryInitialAppearanceTests.cs`, `Tests/InitialAppearanceReplayTests.cs`,
  and `Tests/TransformOnlyClipTests.cs` cover graph capture, replay integrity,
  and clip boundaries.
- Live runtime capture and avatar creation remain verified through the
  consolidated checklist in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
