using UnityPackageImporter.Models;

internal static class ImportResultTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        ImportResult Result(AvatarBuildPlan? plan = null, int unsupported = 0, int materials = 0,
            int failures = 0, bool outfit = false, NativeAvatarReadiness native = NativeAvatarReadiness.Ready,
            Func<AvatarBuildOperation, ImportOwnership>? scope = null, bool unresolved = false, bool available = true,
            IEnumerable<string>? materialWarnings = null) =>
            ImportResult.Evaluate(available, outfit, native, materials, unsupported, failures, plan, scope, unresolved,
                materialWarnings: materialWarnings);
        void Blocked(ImportResult result)
        {
            foreach (var action in Enum.GetValues<ImportOutputAction>())
            {
                check(!result.CanPerform(action), "Invalid structure must not allow " + action);
                bool rejected = false;
                try { result.Require(action); } catch (InvalidOperationException) { rejected = true; }
                check(rejected, "Action boundary must reject invalid output.");
            }
        }
        test("Import result permits complete ordinary avatar", () =>
        {
            var r = Result();
            check(r.CanPerform(ImportOutputAction.CreateAvatar) && !r.IsPartial, "Complete avatar should be ready.");
        });
        test("Import result does not block optional unsupported behavior or missing materials", () =>
        {
            var r = Result(unsupported: 2, materials: 1);
            check(r.CanPerform(ImportOutputAction.CreateAvatar), "Optional behavior cannot disable valid structure.");
            check(r.IsPartial && r.UnsupportedFeatureCount == 2 && r.MissingMaterialAssets == 1, "Independent warning dimensions are retained.");
        });
        test("Import result surfaces material limitations without blocking structure", () =>
        {
            var r = Result(materialWarnings: new[] { "Dynamic emission scrolling is not supported", "MatCap unmasked only" });
            check(r.StructureReady, "Material limitations must not invalidate structural readiness.");
            check(r.CanPerform(ImportOutputAction.CreateAvatar), "Material limitations must not block avatar creation.");
            check(r.IsPartial, "Material limitations must mark the result partial.");
            check(r.Issues.Contains(ImportResultIssue.MaterialEffectsLimited), "MaterialEffectsLimited issue must be recorded.");
            check(r.MaterialWarnings.Count == 2 && r.MaterialWarningCount == 2, "Material warnings count mismatch.");
            check(r.MaterialWarnings[0] == "Dynamic emission scrolling is not supported", "First warning preserved.");
        });
        test("Import result deduplicates material warnings", () =>
        {
            var r = Result(materialWarnings: new[] { "Duplicate warning", "Duplicate warning", "Another warning" });
            check(r.MaterialWarnings.Count == 2, "Duplicate material warnings should be deduplicated.");
        });
        test("Import result reads recovery instead of retaining stale material status", () =>
        {
            var before = Result(materials: 1);
            var after = Result();
            check(before.IsPartial && !after.IsPartial, "Snapshots must not share mutable issues.");
        });
        test("World-visible material warnings redact paths before output and installed receipts", () =>
        {
            foreach (var path in new[] { @"C:\Users\PrivateUser\Cache\mask.png", "C:/Users/PrivateUser/Cache/mask.png",
                @"\\private-host\PrivateUser\mask.png", "/home/PrivateUser/mask.png", "file:///C:/Users/PrivateUser/mask.png" })
            {
                var warnings = new List<string> { $"Shirt.mat: Emission composition failed: Could not read '{path}'." };
                var source = Result(outfit: true, materialWarnings: warnings);
                warnings[0] = "Changed after snapshot";
                var installed = source.ForInstalledCopy();
                foreach (var result in new[] { source, installed })
                {
                    check(result.MaterialWarnings.Single() == "Shirt.mat: Emission composition failed: Could not read '<local path>'.",
                        "Receipts must preserve the useful failure without local paths or mutable source text.");
                    check(result.IsPartial && result.StructureReady, "Redaction must retain the material limitation status.");
                }
            }
        });
        test("Material warnings deduplicate after redaction", () =>
        {
            var result = Result(materialWarnings: new[] { @"Cannot read 'C:\Users\FirstPrivateUser\mask.png'.",
                @"Cannot read 'C:\Users\SecondPrivateUser\mask.png'." });
            check(result.MaterialWarningCount == 1, "Private paths must not create distinct world-visible warnings.");
        });
        test("Import result blocks missing source and failed reconstruction", () =>
        {
            Blocked(Result(available: false));
            Blocked(Result(failures: 1));
            Blocked(Result(unresolved: true));
        });
        foreach (var readiness in new[] { NativeAvatarReadiness.MissingRig, NativeAvatarReadiness.MultipleRigs,
            NativeAvatarReadiness.MissingIk, NativeAvatarReadiness.MissingViewpoint, NativeAvatarReadiness.AlreadyCreated })
            test("Import result separates structure from native readiness: " + readiness, () =>
            {
                var r = Result(native: readiness);
                check(r.StructureReady && !r.CanPerform(ImportOutputAction.CreateAvatar), "Native prerequisites must gate creation.");
                check(r.CanPerform(ImportOutputAction.KeepObject), "Native rig checks do not block ordinary scene publication.");
            });
        test("Import result never interprets an unexecuted valid plan as successful", () =>
        {
            var p = Plan();
            Blocked(Result(p));
            AvatarPlanExecution.ExecuteAsync(p, (_, _) => Task.CompletedTask).GetAwaiter().GetResult();
            var r = Result(p);
            check(r.CanPerform(ImportOutputAction.CreateAvatar) && r.CompletedOperationCount == 1, "Successful execution should establish completion.");
        });
        test("Import result carries diagnostic failure and unexecuted dependent work", () =>
        {
            var p = Plan(2);
            AvatarPlanExecution.ExecuteAsync(p, (op, _) =>
            {
                op.AddDiagnostic(AvatarOperationSeverity.Error, "Missing required target", "TARGET_NOT_FOUND");
                return Task.CompletedTask;
            }).GetAwaiter().GetResult();
            check(p.Operations[0].ExecutionState == AvatarOperationExecutionState.Failed, "Failed operation must be recorded.");
            check(p.Operations[1].ExecutionState == AvatarOperationExecutionState.Pending, "Subsequent operation was not executed.");
            Blocked(Result(p));
        });
        test("Import result records thrown execution failures", () =>
        {
            var p = Plan();
            AvatarPlanExecution.ExecuteAsync(p, (_, _) => throw new InvalidOperationException("Synthetic failure")).GetAwaiter().GetResult();
            Blocked(Result(p));
        });
        test("Import result execution cannot replay a mutated source or relabel it deferred", () =>
        {
            var p = Plan();
            int mutations = 0;
            Task Apply(AvatarBuildOperation _, CancellationToken __) { mutations++; return Task.CompletedTask; }
            AvatarPlanExecution.ExecuteAsync(p, Apply).GetAwaiter().GetResult();
            bool rejected = false;
            try { AvatarPlanExecution.ExecuteAsync(p, Apply).GetAwaiter().GetResult(); } catch (InvalidOperationException) { rejected = true; }
            check(rejected && mutations == 1, "Repeated execution must not mutate the staged source twice.");
            rejected = false;
            try { AvatarPlanExecution.DeferSupportedInstallation(p); } catch (InvalidOperationException) { rejected = true; }
            check(rejected, "Completed work cannot be relabeled as awaiting installation.");
        });
        test("A ready native rig cannot bypass unresolved scene reconstruction", () =>
        {
            var blocked = Result(native: NativeAvatarReadiness.Ready, unresolved: true, unsupported: 110);
            check(blocked.NativeReadiness == NativeAvatarReadiness.Ready && !blocked.StructureReady &&
                blocked.Issues.Contains(ImportResultIssue.OwnershipUnresolved), "Unresolved structure was incorrectly diagnosed as a missing rig or accepted.");
            Blocked(blocked);
            var resolved = Result(native: NativeAvatarReadiness.Ready, unsupported: 110);
            check(resolved.CanPerform(ImportOutputAction.CreateAvatar) && resolved.IsPartial && resolved.UnsupportedFeatureCount == 110,
                "After faithful reconstruction, optional unsupported features should remain visible without independently blocking creation.");
        });
        test("Import result rejects completed operations with unresolved ownership", () =>
        {
            var p = Plan();
            AvatarPlanExecution.ExecuteAsync(p, (_, _) => Task.CompletedTask).GetAwaiter().GetResult();
            Blocked(Result(p, scope: _ => ImportOwnership.Unknown));
        });
        test("Import result preserves cancellation as cancellation", () =>
        {
            var p = Plan();
            bool cancelled = false;
            try { AvatarPlanExecution.ExecuteAsync(p, (_, _) => throw new OperationCanceledException()).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { cancelled = true; }
            check(cancelled && p.Operations[0].ExecutionState == AvatarOperationExecutionState.Cancelled, "Cancellation cannot become success.");
            Blocked(Result(p));
        });
        test("Import result isolates a completed avatar from a known failed sibling", () =>
        {
            var p = Plan(2);
            AvatarPlanExecution.ExecuteAsync(p, (op, _) =>
            {
                if (op == p.Operations[1]) throw new InvalidOperationException("Sibling failed");
                return Task.CompletedTask;
            }).GetAwaiter().GetResult();
            var r = Result(p, scope: op => op == p.Operations[0] ? ImportOwnership.Owned : ImportOwnership.Other);
            check(r.CanPerform(ImportOutputAction.CreateAvatar) && r.OperationCount == 1, "Known sibling failures must remain scoped.");
        });
        test("Import result blocks an avatar skipped after a sibling failure", () =>
        {
            var p = Plan(2);
            AvatarPlanExecution.ExecuteAsync(p, (_, _) => throw new InvalidOperationException("First failed")).GetAwaiter().GetResult();
            Blocked(Result(p, scope: op => op == p.Operations[1] ? ImportOwnership.Owned : ImportOwnership.Other));
        });
        test("Import result retains unattributed plan failures", () =>
        {
            var p = Plan(0);
            p.AddDiagnostic(AvatarOperationSeverity.Error, "Invalid dependency graph");
            Blocked(Result(p));
        });
        test("Import result reports supported outfit work as awaiting a target", () =>
        {
            var p = Plan();
            AvatarPlanExecution.DeferSupportedInstallation(p);
            var r = Result(p, outfit: true, native: NativeAvatarReadiness.NotApplicable);
            check(r.CanPerform(ImportOutputAction.InstallOutfit), "MA work can wait for the target avatar.");
            check(!r.CanPerform(ImportOutputAction.KeepObject) && r.CompletedOperationCount == 0, "Deferred is not converted.");
            Blocked(Result(p));
        });
        test("Import result does not defer structural features absent from the outfit installer", () =>
        {
            var p = new AvatarBuildPlan();
            p.Operations.Add(new BoneAttachmentOperation { Source = new() { Framework = "VRCFury" } });
            AvatarPlanExecution.DeferSupportedInstallation(p);
            Blocked(Result(p, outfit: true));
        });
        test("Import result records installation on the output copy without mutating its source", () =>
        {
            var p = Plan();
            AvatarPlanExecution.DeferSupportedInstallation(p);
            var source = Result(p, outfit: true, native: NativeAvatarReadiness.NotApplicable, materials: 1);
            var installed = source.ForInstalledCopy();
            check(installed.CompletedOperationCount == 1 && !installed.RequiresInstallation, "Installed copy should record completed work.");
            check(source.CompletedOperationCount == 0 && source.RequiresInstallation, "Reusable source must still await each target installation.");
            check(installed.MissingMaterialAssets == 1, "Successful attachment cannot erase material warnings.");
            var withMenuFailure = source.ForInstalledCopy(optionalControlsFailed: true);
            check(withMenuFailure.StructureReady && withMenuFailure.Issues.Contains(ImportResultIssue.OptionalControlsFailed),
                "Optional controls must be reported without misrepresenting a completed installation as failed.");
            var withMaterialLimitations = Result(p, outfit: true, native: NativeAvatarReadiness.NotApplicable,
                materialWarnings: new[] { "Clothes.mat: Second emission is not converted by the SDK-compatible path." }).ForInstalledCopy();
            check(withMaterialLimitations.MaterialWarnings.Count == 1, "Installed copy must retain material warnings.");
            check(withMaterialLimitations.Issues.Contains(ImportResultIssue.MaterialEffectsLimited), "Installed copy must retain MaterialEffectsLimited issue.");
        });
        test("Import result cannot hide failed conversion behind optional-feature warnings", () =>
        {
            var p = Plan();
            p.Operations[0].AddDiagnostic(AvatarOperationSeverity.Error, "Structural failure");
            Blocked(Result(p, unsupported: 3));
        });
        test("Import result scope checks source path before colliding signed IDs", () =>
        {
            var op = new BoneAttachmentOperation { Source = new() { SourcePath = "other.prefab", GameObjectFileId = -9 } };
            int lookups = 0;
            var scope = ImportResultScope.Operation(op, "scene.unity", _ => { lookups++; return ImportOwnership.Owned; });
            check(scope == ImportOwnership.Unknown && lookups == 0, "Foreign IDs must never resolve in a scene.");
        });
        test("Import result scope includes effects targeting the selected avatar", () =>
        {
            var op = new BoneAttachmentOperation { Source = new() { SourcePath = "scene.unity", GameObjectFileId = -9 }, SourceObjectFileId = -9, TargetObjectFileId = -10 };
            var scope = ImportResultScope.Operation(op, "scene.unity", id => id == -10 ? ImportOwnership.Owned : ImportOwnership.Other);
            check(scope == ImportOwnership.Owned, "Target-side effects also belong to the selected item.");
        });
        test("Import result scope distinguishes proven siblings from unresolved implicit targets", () =>
        {
            var explicitOp = new BoneAttachmentOperation { Source = new() { SourcePath = "scene.unity", GameObjectFileId = 1 }, SourceObjectFileId = 1, TargetObjectFileId = 2 };
            var implicitOp = new BoneAttachmentOperation { Source = explicitOp.Source, SourceObjectFileId = 1, TargetHumanoidBone = 0 };
            check(ImportResultScope.Operation(explicitOp, "scene.unity", _ => ImportOwnership.Other) == ImportOwnership.Other, "Known external effects may be excluded.");
            check(ImportResultScope.Operation(implicitOp, "scene.unity", _ => ImportOwnership.Other) == ImportOwnership.Unknown, "Unrecorded scene-wide target must not be guessed.");
            check(ImportResultScope.Operation(implicitOp, "scene.unity", _ => ImportOwnership.Other, _ => true) == ImportOwnership.Other,
                "Implicit operation proven to live inside a sibling avatar root must be excluded as Other.");
            check(ImportResultScope.Operation(implicitOp, "scene.unity", _ => ImportOwnership.Other, _ => false) == ImportOwnership.Unknown,
                "Unscoped implicit operation must remain Unknown.");
        });
        test("Multi-avatar scene scoping excludes sibling implicit operations using unscoped avatar roots", () =>
        {
            var scopedAvatars = new[] { 100L };
            var unscopedAvatars = new[] { 100L, 200L };
            var siblingMembership = new Dictionary<long, long> { [101] = 100L, [201] = 200L, [301] = 0L };
            bool WithinSibling(long id, long[] avatarRoots) =>
                siblingMembership.TryGetValue(id, out long owner) && owner != 0 && owner != 100L && avatarRoots.Contains(owner);

            var siblingOp = new ArmatureMergeOperation { Source = new() { SourcePath = "scene.unity", GameObjectFileId = 201 }, SourceArmatureRootFileId = 201 };
            var orphanOp = new ArmatureMergeOperation { Source = new() { SourcePath = "scene.unity", GameObjectFileId = 301 }, SourceArmatureRootFileId = 301 };

            check(ImportResultScope.Operation(siblingOp, "scene.unity", _ => ImportOwnership.Other, id => WithinSibling(id, scopedAvatars)) == ImportOwnership.Unknown,
                "Scoped avatar list hides sibling avatars and causes OwnershipUnresolved.");
            check(ImportResultScope.Operation(siblingOp, "scene.unity", _ => ImportOwnership.Other, id => WithinSibling(id, unscopedAvatars)) == ImportOwnership.Other,
                "Unscoped scene avatar list must exclude sibling implicit operations as Other.");
            check(ImportResultScope.Operation(orphanOp, "scene.unity", _ => ImportOwnership.Other, id => WithinSibling(id, unscopedAvatars)) == ImportOwnership.Unknown,
                "Operations outside every scene avatar must stay Unknown.");
        });
        test("Import measurements retain interrupted stages without double counting disposal", () =>
        {
            var metrics = new ImportMeasurements();
            var lease = metrics.Measure(ImportStage.ModelAssets, 3);
            try { using (lease) throw new OperationCanceledException(); } catch (OperationCanceledException) { }
            lease.Dispose();
            var snapshot = metrics.Snapshot();
            using (metrics.Measure(ImportStage.SourceReconstruction, 2)) { }
            check(snapshot.Count == 1 && metrics.Snapshot().Count == 2, "Snapshots must be stable and disposal idempotent.");
            check(snapshot[0].ScheduledItems == 3 && snapshot[0].Elapsed >= TimeSpan.Zero, "Stage timing must describe scheduled work.");
        });
        test("Standalone avatar addon prefab defers host-target attachment without failing keep-in-world readiness", () =>
        {
            var addonManifest = new AvatarPackageManifest
            {
                ModularAvatarComponents = new[]
                {
                    new ModularAvatarComponentDefinition { Kind = ModularAvatarComponentKind.BoneProxy, BoneReference = 10, BoneProxySubPath = "HeadProxy" }
                }
            };
            var addonPlan = new AvatarBuildPlan();
            addonPlan.AddOperation(new BoneAttachmentOperation
            {
                Source = new() { Framework = "ModularAvatar", ComponentFileId = 10 },
                SourceObjectFileId = 1,
                TargetHumanoidBone = 10
            });
            addonPlan.AddOperation(new ArmatureMergeOperation
            {
                Source = new() { Framework = "VRCFury", ComponentFileId = 11 },
                SourceArmatureRootFileId = 2,
                TargetHumanoidBone = 10
            });

            check(AvatarPlanExecution.IsStandaloneAvatarAddon(addonManifest, addonPlan, hasHumanoidModel: false),
                "Standalone BoneProxy / VRCFury humanoid-target prefab must classify as standalone avatar addon.");
            check(!AvatarPlanExecution.IsStandaloneAvatarAddon(addonManifest, addonPlan, hasHumanoidModel: true),
                "Prefab with an imported humanoid model must not skip host attachment.");
            check(!AvatarPlanExecution.IsStandaloneAvatarAddon(
                new AvatarPackageManifest { Avatars = new[] { new VrcAvatarDefinition() } }, addonPlan, hasHumanoidModel: false),
                "Avatar prefab must not skip attachment.");
            check(!AvatarPlanExecution.IsStandaloneAvatarAddon(
                new AvatarPackageManifest { Animators = new[] { new UnityAnimatorDefinition() } }, addonPlan, hasHumanoidModel: false),
                "Prefab with an Animator must not be treated as a hostless addon.");

            AvatarPlanExecution.DeferStandaloneAddon(addonPlan);
            check(addonPlan.Operations.All(op => op.ExecutionState == AvatarOperationExecutionState.RequiresHostAvatar),
                "Standalone addon operations must be deferred with RequiresHostAvatar.");
            var result = Result(addonPlan, native: NativeAvatarReadiness.NotApplicable);
            check(result.StructureReady && result.CanPerform(ImportOutputAction.KeepObject) &&
                !result.Issues.Contains(ImportResultIssue.ConversionFailed) &&
                !result.Issues.Contains(ImportResultIssue.ConversionNotCompleted),
                "Deferred standalone addon must stay keep-in-world ready without blocking ConversionFailed/ConversionNotCompleted.");
        });
        test("Scoped execution isolates invalid sibling avatar from healthy avatar", () =>
        {
            var plan = new AvatarBuildPlan();
            var bad = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 1, GameObjectFileId = 10 }, SourceObjectFileId = 10, TargetHumanoidBone = 0 };
            bad.AddDiagnostic(AvatarOperationSeverity.Error, "Invalid target", "TARGET_UNRESOLVED");
            var afterBad = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 2, GameObjectFileId = 11 }, SourceObjectFileId = 11, TargetHumanoidBone = 0 };
            var good1 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 3, GameObjectFileId = 20 }, SourceObjectFileId = 20, TargetHumanoidBone = 0 };
            plan.AddOperation(bad);
            plan.AddOperation(afterBad);
            plan.AddOperation(good1);
            var good2 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 4, GameObjectFileId = 21 }, SourceObjectFileId = 21, TargetHumanoidBone = 0 };
            good2.DependsOnOperationIds.Add(good1.OperationId);
            plan.AddOperation(good2);

            AvatarPlanExecution.ExecuteAsync(plan, (_, _) => Task.CompletedTask,
                scopeOf: op => op.Source.GameObjectFileId < 20 ? "AvatarA" : "AvatarB").GetAwaiter().GetResult();

            check(bad.ExecutionState == AvatarOperationExecutionState.Failed, "Invalid op must be Failed.");
            check(afterBad.ExecutionState == AvatarOperationExecutionState.Pending, "Sibling op in failed scope must remain Pending.");
            check(good1.ExecutionState == AvatarOperationExecutionState.Succeeded && good2.ExecutionState == AvatarOperationExecutionState.Succeeded,
                "Healthy avatar operations must execute despite invalid sibling avatar.");

            var healthy = Result(plan, scope: op => op.Source.GameObjectFileId >= 20 ? ImportOwnership.Owned : ImportOwnership.Other);
            check(healthy.CanPerform(ImportOutputAction.CreateAvatar) && healthy.OperationCount == 2 && healthy.CompletedOperationCount == 2,
                "Healthy avatar must stay ready.");
            var broken = Result(plan, scope: op => op.Source.GameObjectFileId < 20 ? ImportOwnership.Owned : ImportOwnership.Other);
            check(!broken.StructureReady && broken.Issues.Contains(ImportResultIssue.ConversionFailed) && broken.Issues.Contains(ImportResultIssue.ConversionNotCompleted),
                "Broken avatar must remain blocked.");
        });
        test("Scoped execution isolates runtime throw in one avatar and blocks cross-scope dependent", () =>
        {
            var plan = new AvatarBuildPlan();
            var opA1 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 1, GameObjectFileId = 10 }, SourceObjectFileId = 10, TargetHumanoidBone = 0 };
            var opA2 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 2, GameObjectFileId = 11 }, SourceObjectFileId = 11, TargetHumanoidBone = 0 };
            var opB1 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 3, GameObjectFileId = 20 }, SourceObjectFileId = 20, TargetHumanoidBone = 0 };
            var opB2 = new BoneAttachmentOperation { Source = new() { Framework = "ModularAvatar", ComponentFileId = 4, GameObjectFileId = 21 }, SourceObjectFileId = 21, TargetHumanoidBone = 0 };
            plan.AddOperation(opA1);
            plan.AddOperation(opA2);
            plan.AddOperation(opB1);
            opB2.DependsOnOperationIds.Add(opA1.OperationId);
            plan.AddOperation(opB2);

            AvatarPlanExecution.ExecuteAsync(plan, (op, _) =>
            {
                if (op == opA1) throw new InvalidOperationException("Boom");
                return Task.CompletedTask;
            }, scopeOf: op => op.Source.GameObjectFileId < 20 ? "A" : "B").GetAwaiter().GetResult();

            check(opA1.ExecutionState == AvatarOperationExecutionState.Failed, "Throwing op must be Failed.");
            check(opA2.ExecutionState == AvatarOperationExecutionState.Pending, "Remaining op in failed scope must remain Pending.");
            check(opB1.ExecutionState == AvatarOperationExecutionState.Succeeded, "Independent healthy avatar op must succeed.");
            check(opB2.ExecutionState == AvatarOperationExecutionState.Pending, "Cross-scope dependent on failed op must stay blocked.");
        });
        test("Scoped execution isolates stray unowned scene operation from single owned avatar", () =>
        {
            var plan = new AvatarBuildPlan();
            var strayBad = new BoneAttachmentOperation { Source = new() { Framework = "VRCFury", ComponentFileId = 1, GameObjectFileId = 10 }, SourceObjectFileId = 10, TargetHumanoidBone = 0 };
            strayBad.AddDiagnostic(AvatarOperationSeverity.Error, "Invalid stray target", "TARGET_UNRESOLVED");
            var strayThrow = new BoneAttachmentOperation { Source = new() { Framework = "VRCFury", ComponentFileId = 2, GameObjectFileId = 11 }, SourceObjectFileId = 11, TargetHumanoidBone = 0 };
            var owned1 = new BoneAttachmentOperation { Source = new() { Framework = "VRCFury", ComponentFileId = 3, GameObjectFileId = 20 }, SourceObjectFileId = 20, TargetHumanoidBone = 0 };
            var owned2 = new BoneAttachmentOperation { Source = new() { Framework = "VRCFury", ComponentFileId = 4, GameObjectFileId = 21 }, SourceObjectFileId = 21, TargetHumanoidBone = 0 };
            plan.AddOperation(strayBad);
            plan.AddOperation(strayThrow);
            plan.AddOperation(owned1);
            plan.AddOperation(owned2);

            AvatarPlanExecution.ExecuteAsync(plan, (op, _) =>
            {
                if (op == strayThrow) throw new InvalidOperationException("Stray threw");
                return Task.CompletedTask;
            }, scopeOf: op => op.Source.GameObjectFileId >= 20 ? "AvatarA" : null).GetAwaiter().GetResult();

            check(strayBad.ExecutionState == AvatarOperationExecutionState.Failed && strayThrow.ExecutionState == AvatarOperationExecutionState.Failed,
                "Stray unowned ops must fail independently.");
            check(owned1.ExecutionState == AvatarOperationExecutionState.Succeeded && owned2.ExecutionState == AvatarOperationExecutionState.Succeeded,
                "Owned avatar ops must execute despite stray unowned scene failures.");
            var ownedResult = Result(plan, scope: op => op.Source.GameObjectFileId >= 20 ? ImportOwnership.Owned : ImportOwnership.Other);
            check(ownedResult.CanPerform(ImportOutputAction.CreateAvatar), "Owned avatar must remain creatable.");
        });
    }

    private static AvatarBuildPlan Plan(int count = 1)
    {
        var p = new AvatarBuildPlan();
        for (int i = 0; i < count; i++) p.AddOperation(new BoneAttachmentOperation
        {
            Source = new() { Framework = "ModularAvatar", ComponentFileId = i + 1 },
            SourceObjectFileId = i + 10, TargetHumanoidBone = 0
        });
        return p;
    }
}
