using System.Numerics;
using UnityPackageImporter.Models;

internal static class VrcFuryArmatureSemanticsTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("VRCFury forced unit-world scale sets ForceOneWorldScale without blocking attachment", () =>
        {
            var plan = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nalignScale: 0\nforceOneWorldScale: 1"));
            check(!plan.HasErrors && plan.Operations.Single() is BoneAttachmentOperation { ForceOneWorldScale: true },
                "Forced world scale must record its unit-scale policy cleanly.");
            var original = (Position: new Vector3(1, 2, 3), Rotation: Quaternion.Identity, Scale: new Vector3(2, 3, 4));
            var target = (Position: new Vector3(4, 5, 6), Rotation: Quaternion.Identity, Scale: new Vector3(5, 6, 7));
            var selected = VrcFuryArmatureSemantics.SelectWorldTransform(original, target, false, false, false, true, Vector3.One);
            check(selected.Scale == Vector3.One, "ForceOneWorldScale must override scale to unit even when alignScale is false.");
        });
        foreach (int mode in Enumerable.Range(0, 5))
        {
            test($"VRCFury legacy mode {mode} follows upstream enum values", () =>
            {
                var normalized = Normalize(("version", "6"), ("linkMode", mode.ToString()), ("keepBoneOffsets2", "1"));
                check(normalized.LinkMode == mode, "Serialized mode changed");
                if (mode == 4)
                    check(normalized.Diagnostics.Any(diagnostic => diagnostic.Code == "VRCFURY_AUTO_REQUIRES_SKIN_ANALYSIS" && diagnostic.IsError), "Auto must require skin-reference analysis");
                else
                    check(normalized.Recursive == (mode != 3) && !normalized.Diagnostics.Any(diagnostic => diagnostic.IsError), "Legacy recursion does not match upstream migration");
                check(!normalized.AlignPosition && !normalized.AlignRotation && !normalized.AlignScale, "Keep-offsets Yes must retain every world axis");
            });
        }
        test("VRCFury modern defaults are nonrecursive and unaligned", () =>
        {
            var link = Parse("version: 7").AllVrcFuryArmatureLinks.Single();
            check(link.SerializedVersion == 7 && link.LinkMode == 4 && !link.Recursive, "Modern mode or recursive defaults changed");
            check(!link.AlignPosition && !link.AlignRotation && !link.AlignScale && link.AutoScaleFactor, "Modern alignment defaults changed");
            check(link.LinkToTargets.Single().UseBone && link.LinkToTargets.Single().Bone == 0, "Upstream default target is Hips");
            check(!AvatarBuildPlanner.CreatePlan(Parse("version: 7")).HasErrors, "Modern Auto is obsolete and must not require legacy skin analysis");
        });
        test("VRCFury feature-version scoping also supports flow-mapped data", () =>
        {
            var manifest = Parse("version: 7\nrecursive: 0\nlinkTo: [{bone: 10}]");
            var link = manifest.AllVrcFuryArmatureLinks.Single();
            check(link.SerializedVersion == 7 && !link.Recursive && link.LinkToTargets.Single().Bone == 10, "Feature version leaked from references envelope");
            string flow = "--- !u!114 &200\nMonoBehaviour:\n  m_GameObject: {fileID: 100}\n  m_Script: {fileID: 11500000, guid: " + AvatarPackageIndex.VrcFuryFullScriptGuid + ", type: 3}\n  content: {rid: 300}\n  references:\n    version: 2\n    RefIds:\n    - rid: 300\n      type: {class: ArmatureLink, ns: VF.Model.Feature, asm: VRCFury}\n      data: {version: 7, linkTo: [{bone: 10}]}";
            var flowed = AvatarPackageIndex.ParseText(flow, "flow.prefab").AllVrcFuryArmatureLinks.Single();
            check(flowed.SerializedVersion == 7 && !flowed.Recursive && flowed.LinkToTargets.Single().Bone == 10, "Flow data was silently mistaken for v0");
        });
        test("VRCFury malformed target booleans cannot invent avatar-root attachments", () =>
        {
            var plan = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nlinkTo: [{useBone: garbage}, {useBone: false, useObj: []}]"));
            check(plan.HasErrors && plan.Operations.Single().Diagnostics.Any(diagnostic => diagnostic.Code == "TARGET_UNRESOLVED"), "Malformed booleans became an explicit root target");
        });
        foreach (int keepOffsets in Enumerable.Range(0, 3))
        {
            test($"VRCFury keepBoneOffsets2 tri-state {keepOffsets}", () =>
            {
                var recursive = Normalize(("version", "6"), ("linkMode", "0"), ("keepBoneOffsets2", keepOffsets.ToString()));
                var root = Normalize(("version", "6"), ("linkMode", "3"), ("keepBoneOffsets2", keepOffsets.ToString()));
                check(recursive.AlignPosition == (keepOffsets != 1) && recursive.AlignRotation == recursive.AlignPosition && recursive.AlignScale == recursive.AlignPosition, "Recursive tri-state normalization changed");
                check(root.AlignPosition == (keepOffsets == 2) && root.AlignRotation == root.AlignPosition && root.AlignScale == root.AlignPosition, "ReparentRoot No must align, not preserve offsets");
            });
        }
        test("VRCFury missing feature version migrates v0 despite references version", () =>
        {
            var link = Parse("linkMode: 3\nrecursive: 0\nlinkTo: []\nboneOnAvatar: 10\nfallbackBones: [11, 12]").AllVrcFuryArmatureLinks.Single();
            check(link.SerializedVersion == 0 && link.LinkMode == 1 && link.Recursive, "Missing feature version must run v0 useBoneMerging migration");
            check(link.AlignPosition && link.AlignRotation && link.AlignScale && link.AutoScaleFactor, "v0 keepBoneOffsets false migration changed");
            check(link.LinkToTargets.Select(target => target.Bone).SequenceEqual(new[] { 10, 11, 12 }), "v0 must replace stale linkTo with ordered legacy targets");
            check(link.UseAutomaticRootScaleRatio && !link.QuantizeAutomaticScaleToPowersOfTen && !link.SemanticDiagnostics.Any(diagnostic => diagnostic.IsError), "v0 migrated auto-scaling must use non-quantized automatic root scale without error.");
            var merging = Parse("useBoneMerging: 1\nkeepBoneOffsets: 1").AllVrcFuryArmatureLinks.Single();
            check(merging.LinkMode == 0 && merging.Recursive && !merging.AlignPosition && !merging.AutoScaleFactor, "v0 bone-merging and boolean offset migrations changed");
        });
        test("VRCFury pre-v6 legacy path replaces bone and fallback fields", () =>
        {
            var link = Parse("version: 5\nlinkMode: 3\nkeepBoneOffsets2: 1\nboneOnAvatar: 10\nfallbackBones: [11]\nbonePathOnAvatar: Armature/Socket\nlinkTo: [{bone: 0}]").AllVrcFuryArmatureLinks.Single();
            check(link.LinkToTargets.Count == 1 && !link.LinkToTargets[0].UseBone && link.LinkToTargets[0].Offset == "Armature/Socket", "Legacy path must resolve from avatar root, not from boneOnAvatar");
        });
        foreach (string fields in new[] { "version: 8", "version: -1", "version: invalid", "version: 6\nlinkMode: 99", "version: 6\nkeepBoneOffsets2: 9", "version: 7\nrecursive: invalid" })
            test("VRCFury rejects unknown serialized semantics: " + fields.Replace('\n', ' '), () =>
                check(AvatarBuildPlanner.CreatePlan(Parse(fields)).HasErrors, "Unknown semantics must never mutate the world"));
        foreach (string options in new[] { "autoScaleFactor: 0\nskinRewriteScalingFactor: 2", "autoScaleFactor: 1\nscalingFactorPowersOf10Only: 1", "autoScaleFactor: 1\nscalingFactorPowersOf10Only: 0" })
            test("VRCFury validates active scaling policy: " + options.Replace('\n', ' '), () =>
            {
                var plan = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nrecursive: 1\nalignScale: 1\n" + options));
                if (options == "autoScaleFactor: 0\nskinRewriteScalingFactor: 2")
                    check(!plan.HasErrors && plan.Operations.Single() is ArmatureMergeOperation { UseAutomaticRootScaleRatio: false, ExplicitScaleFactor: 2f },
                        "Explicit skinRewriteScalingFactor must be preserved without error.");
                else if (options == "autoScaleFactor: 1\nscalingFactorPowersOf10Only: 1")
                    check(!plan.HasErrors && plan.Operations.Single() is ArmatureMergeOperation { UseAutomaticRootScaleRatio: true, QuantizeAutomaticScaleToPowersOfTen: true },
                        "Power-of-10 quantized automatic scaling must record QuantizeAutomaticScaleToPowersOfTen.");
                else
                    check(!plan.HasErrors && plan.Operations.Single() is ArmatureMergeOperation { UseAutomaticRootScaleRatio: true, QuantizeAutomaticScaleToPowersOfTen: false },
                        "Non-quantized automatic scaling must retain its explicit runtime scale policy, not silently use factor one.");
            });
        test("VRCFury rejects nonpositive explicit skinRewriteScalingFactor when active", () =>
        {
            foreach (string bad in new[] { "0", "-2" })
                check(AvatarBuildPlanner.CreatePlan(Parse($"version: 7\nrecursive: 1\nalignScale: 1\nautoScaleFactor: 0\nskinRewriteScalingFactor: {bad}")).HasErrors,
                    "Nonpositive explicit scaling factor must reject.");
        });
        test("VRCFury quantized powers-of-ten root scale rounds log10 cleanly and rejects invalid inputs", () =>
        {
            check(VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(3f, 2f, true, out float p1) && p1 == 1f, "1.5 should quantize to 1.");
            check(VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(30f, 1f, true, out float p10) && p10 == 10f, "30 should quantize to 10.");
            check(VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(0.03f, 1f, true, out float pm) && MathF.Abs(pm - 0.01f) < 1e-6f, "0.03 should quantize to 0.01.");
            check(!VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(0f, 1f, true, out _), "Zero scale must reject.");
            check(!VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(float.NaN, 1f, true, out _), "NaN scale must reject.");
        });
        test("VRCFury automatic root scale preserves the authored non-quantized ratio across all mapped bones", () =>
        {
            var link = Parse("version: 7\nrecursive: 1\nalignScale: 1\nautoScaleFactor: 1\nscalingFactorPowersOf10Only: 0").AllVrcFuryArmatureLinks.Single();
            check(link.UseAutomaticRootScaleRatio && !link.SemanticDiagnostics.Any(diagnostic => diagnostic.IsError), "Parsed link lost its supported scale policy.");
            check(VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(3, 2, out float ratio) && ratio == 1.5f, "Automatic ratio was rounded or discarded.");
            var rootTarget = new Vector3(2, 4, -8);
            var childTarget = new Vector3(4, 6, 8);
            check(rootTarget * ratio == new Vector3(3, 6, -12) && childTarget * ratio == new Vector3(6, 9, 12),
                "Every target must use the one root-derived multiplier, preserving nonuniform target proportions and mirror signs.");
        });
        foreach (var scales in new[] { (3f, 2f), (-3f, 2f), (3f, -2f), (-3f, -2f), (0.03f, 2f) })
            test($"VRCFury automatic root scale uses absolute X-axis ratio {scales}", () =>
                check(VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(scales.Item1, scales.Item2, out float ratio) &&
                    ratio == MathF.Abs(scales.Item1) / MathF.Abs(scales.Item2), "Root scale ratio differs from authored semantics."));
        foreach (var scales in new[] { (0f, 1f), (1f, 0f), (float.NaN, 1f), (1f, float.NaN),
            (float.PositiveInfinity, 1f), (1f, float.NegativeInfinity), (float.MaxValue, float.Epsilon), (float.Epsilon, float.MaxValue) })
            test($"VRCFury automatic root scale rejects singular nonfinite or unrepresentable ratio {scales}", () =>
                check(!VrcFuryArmatureSemantics.TryAutomaticRootScaleRatio(scales.Item1, scales.Item2, out float ratio) && ratio == 0,
                    "Invalid automatic scaling must reject before native hierarchy changes."));
        test("VRCFury legacy and forced-unit scale policies select expected flags without error", () =>
        {
            var legacy = AvatarBuildPlanner.CreatePlan(Parse("version: 6\nlinkMode: 0\nkeepBoneOffsets2: 2\nskinRewriteScalingFactor: 0\nscalingFactorPowersOf10Only: 0"));
            check(!legacy.HasErrors && legacy.Operations.Single() is ArmatureMergeOperation { UseAutomaticRootScaleRatio: true, QuantizeAutomaticScaleToPowersOfTen: false },
                "Legacy v6 merge with auto scaling must use automatic root scale.");
            var forced = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nrecursive: 1\nalignScale: 1\nautoScaleFactor: 1\nscalingFactorPowersOf10Only: 0\nforceOneWorldScale: 1"));
            check(!forced.HasErrors && forced.Operations.Single() is ArmatureMergeOperation { ForceOneWorldScale: true, UseAutomaticRootScaleRatio: false },
                "forceOneWorldScale must override automatic scaling cleanly.");
        });
        test("VRCFury legacy Auto mode resolves recursion from descendant skin bone bindings", () =>
        {
            string header =
                "--- !u!1 &100\nGameObject:\n  m_Name: Outfit\n" +
                "--- !u!4 &101\nTransform:\n  m_GameObject: {fileID: 100}\n  m_Father: {fileID: 0}\n  m_Children:\n  - {fileID: 102}\n" +
                "--- !u!1 &103\nGameObject:\n  m_Name: ChildBone\n" +
                "--- !u!4 &102\nTransform:\n  m_GameObject: {fileID: 103}\n  m_Father: {fileID: 101}\n  m_Children: []\n";
            string vfComp =
                "--- !u!114 &200\nMonoBehaviour:\n  m_GameObject: {fileID: 100}\n  m_Script: {fileID: 11500000, guid: " + AvatarPackageIndex.VrcFuryFullScriptGuid + ", type: 3}\n" +
                "  content: {rid: 300}\n  references:\n    version: 2\n    RefIds:\n    - rid: 300\n      type: {class: ArmatureLink, ns: VF.Model.Feature, asm: VRCFury}\n" +
                "      data:\n        version: 6\n        linkMode: 4\n        keepBoneOffsets2: 1\n        propBone: {fileID: 100}\n";
            string skinWithChild = "--- !u!137 &400\nSkinnedMeshRenderer:\n  m_Bones:\n  - {fileID: 102}\n";
            var recursiveManifest = AvatarPackageIndex.ParseText(header + vfComp + skinWithChild, "auto-merge.prefab");
            var recursiveLink = recursiveManifest.AllVrcFuryArmatureLinks.Single();
            check(recursiveLink.Recursive && !recursiveLink.SemanticDiagnostics.Any(d => d.IsError), "Descendant skin bone must make legacy Auto recursive without error.");
            var attachManifest = AvatarPackageIndex.ParseText(header + vfComp, "auto-attach.prefab");
            var attachLink = attachManifest.AllVrcFuryArmatureLinks.Single();
            check(!attachLink.Recursive && !attachLink.SemanticDiagnostics.Any(d => d.IsError), "No descendant skin bone must make legacy Auto non-recursive without error.");
        });
        test("VRCFury inactive scale options remain diagnostic without blocking attachment", () =>
        {
            var plan = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nskinRewriteScalingFactor: 2\nscalingFactorPowersOf10Only: 0"));
            check(!plan.HasErrors && plan.Operations.Single().Diagnostics.Any(diagnostic => diagnostic.Code == "VRCFURY_UNSUPPORTED_SCALE_OPTIONS"), "Inactive options must remain visible");
        });
        foreach (bool merge in new[] { false, true })
        {
            test($"VRCFury {(merge ? "merge" : "attachment")} ordered targets skip unresolved and invalid first candidates", () =>
            {
                var plan = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nrecursive: " + (merge ? "1" : "0") + "\nlinkTo: [{useBone: 1, bone: 999}, {useBone: 0, useObj: 1, obj: {fileID: 404}}, {useBone: 1, bone: 0, offset: Missing}, {useBone: 1, bone: 10}]"));
                var operation = plan.Operations.Single();
                check(!plan.HasErrors && operation.GetTargetCandidates().Count == 4, "Invalid primary candidate blocked a declared fallback");
                var lookups = new List<int>();
                string? target = AvatarTargetResolution.Resolve(operation, "root", _ => null,
                    bone => { lookups.Add(bone); return bone == 0 ? "Hips" : "Head"; }, (_, _) => null);
                check(target == "Head" && operation.IsValid && lookups.SequenceEqual(new[] { 0, 10 }), "Candidates were reordered, invalid bone was queried, or missing offset prevented fallback");
            });
            test($"VRCFury {(merge ? "merge" : "attachment")} scope-invalid candidates do not block later fallback", () =>
            {
                var operation = AvatarBuildPlanner.CreatePlan(Parse("version: 7\nrecursive: " + (merge ? "1" : "0") + "\nlinkTo: [{useBone: 0, useObj: 1, obj: {fileID: 999}}, {useBone: 1, bone: 0}]" )).Operations.Single();
                string? result = AvatarTargetResolution.Resolve(operation, "root", _ => "outside", _ => "Hips", (root, _) => root, target => target != "outside");
                check(result == "Hips" && operation.IsValid, "Resolved target scope was not checked before accepting a candidate");
            });
        }
        test("VRCFury ordered candidate dependencies are deterministic and skip self candidates", () =>
        {
            var manifest = Parse("version: 7\nlinkTo: [{useBone: 0, useObj: 1, obj: {fileID: 100}}, {useBone: 0, useObj: 1, obj: {fileID: 200}}, {useBone: 0, useObj: 1, obj: {fileID: 300}}]");
            var plan = AvatarBuildPlanner.CreatePlan(manifest);
            plan.Operations.Add(new BoneAttachmentOperation { OperationId = "second", SourceObjectFileId = 200, TargetHumanoidBone = 0 });
            plan.Operations.Add(new BoneAttachmentOperation { OperationId = "third", SourceObjectFileId = 300, TargetHumanoidBone = 0 });
            AvatarBuildPlanner.ValidatePlan(plan);
            AvatarBuildPlanner.ValidatePlan(plan);
            check(!plan.HasErrors && plan.Operations[0].DependsOnOperationIds.SequenceEqual(new[] { "second", "third" }), "Candidate dependencies were omitted, duplicated, or included self");
        });
        test("VRCFury differing fallback order is a target conflict", () =>
        {
            var first = Parse("version: 7\nlinkTo: [{bone: 0}, {bone: 10}]").VrcFuryComponents.Single();
            var second = Parse("version: 7\nlinkTo: [{bone: 0}, {bone: 11}]").VrcFuryComponents.Single();
            var plan = AvatarBuildPlanner.CreatePlan(new AvatarPackageManifest { VrcFuryComponents = new[] { first, second } });
            check(plan.HasErrors && plan.Operations[1].Diagnostics.Any(diagnostic => diagnostic.Code == "CONFLICTING_TARGETS"), "Only primary target was compared");
        });
        test("VRCFury mutually exclusive fallback dependency cycles are explicitly conservative", () =>
        {
            var first = new BoneAttachmentOperation { OperationId = "first", SourceObjectFileId = 100,
                TargetCandidates = new (int, long?, string, string)[] { (-1, 200, "", ""), (0, null, "", "") } };
            var second = new BoneAttachmentOperation { OperationId = "second", SourceObjectFileId = 200,
                TargetCandidates = new (int, long?, string, string)[] { (-1, 100, "", ""), (10, null, "", "") } };
            var plan = new AvatarBuildPlan { Operations = new() { first, second } };
            AvatarBuildPlanner.ValidatePlan(plan);
            check(plan.HasErrors && plan.Diagnostics.Any(diagnostic => diagnostic.Code == "CYCLE_DETECTED"), "Conservative cycle must not be silently executed");
            check(first.Diagnostics.Any(diagnostic => diagnostic.Code == "CONDITIONAL_TARGET_DEPENDENCIES") && second.Diagnostics.Any(diagnostic => diagnostic.Code == "CONDITIONAL_TARGET_DEPENDENCIES"), "Conditional-dependency limitation must be visible");
            check(AvatarTargetResolution.Resolve(first, "root", _ => (string?)null, _ => "Hips", (root, _) => root) == "Hips", "Fixture must retain a viable fallback despite its conservative plan cycle");
        });
        foreach (int mask in Enumerable.Range(0, 8))
            test($"VRCFury per-axis world transform preservation mask {mask}", () =>
            {
                var original = (Position: new Vector3(7, -3, 5), Rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.8f), Scale: new Vector3(2, 3, 4));
                var target = (Position: new Vector3(-9, 4, 2), Rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.4f), Scale: new Vector3(0.5f, 2, 1));
                var desired = VrcFuryArmatureSemantics.SelectWorldTransform(original, target, (mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0);
                check(desired.Position == ((mask & 1) != 0 ? target.Position : original.Position) && desired.Rotation == ((mask & 2) != 0 ? target.Rotation : original.Rotation) && desired.Scale == ((mask & 4) != 0 ? target.Scale : original.Scale), "Unaligned world axis was lost");
                var parent = Matrix4x4.CreateScale(3) * Matrix4x4.CreateFromQuaternion(target.Rotation) * Matrix4x4.CreateTranslation(target.Position);
                check(Matrix4x4.Invert(parent, out var inverse), "Fixture parent must be invertible");
                var world = Matrix4x4.CreateScale(desired.Scale) * Matrix4x4.CreateFromQuaternion(desired.Rotation) * Matrix4x4.CreateTranslation(desired.Position);
                var local = world * inverse;
                foreach (var point in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
                    check(Vector3.Distance(Vector3.Transform(point, local * parent), Vector3.Transform(point, world)) < 0.0001f, "Reparenting changed a world-space basis point");
            });
    }

    private static VrcFuryArmatureSemantics.Normalized Normalize(params (string Key, string Value)[] fields) =>
        VrcFuryArmatureSemantics.Normalize(fields.ToDictionary(field => field.Key, field => field.Value));

    private static AvatarPackageManifest Parse(string fields) => AvatarPackageIndex.ParseText(
        "--- !u!1 &100\nGameObject:\n  m_Name: Costume\n--- !u!114 &200\nMonoBehaviour:\n  m_GameObject: {fileID: 100}\n  m_Script: {fileID: 11500000, guid: " + AvatarPackageIndex.VrcFuryFullScriptGuid + ", type: 3}\n  content: {rid: 300}\n  references:\n    version: 2\n    RefIds:\n    - rid: 300\n      type: {class: ArmatureLink, ns: VF.Model.Feature, asm: VRCFury}\n      data:\n" +
        string.Join("\n", fields.Split('\n').Select(line => "        " + line)), "semantics.prefab");
}
