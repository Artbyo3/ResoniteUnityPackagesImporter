using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityPackageImporter.Models;

internal static class AvatarPhysBoneTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        string Describe(AvatarPhysBonePlan plan) => string.Join("; ", plan.Diagnostics.Select(item => item.Code + ": " + item.Message));

        string BaseScene() =>
            "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 101}\n" +
            "--- !u!4 &101\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children:\n  - {fileID: 102}\n  - {fileID: 103}\n" +
            "--- !u!1 &2\nGameObject:\n  m_Name: HairRoot\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 102}\n" +
            "--- !u!4 &102\nTransform:\n  m_GameObject: {fileID: 2}\n  m_Father: {fileID: 101}\n  m_Children:\n  - {fileID: 104}\n" +
            "--- !u!1 &3\nGameObject:\n  m_Name: HeadBone\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 103}\n" +
            "--- !u!4 &103\nTransform:\n  m_GameObject: {fileID: 3}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
            "--- !u!1 &4\nGameObject:\n  m_Name: HairTip\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 104}\n" +
            "--- !u!4 &104\nTransform:\n  m_GameObject: {fileID: 4}\n  m_Father: {fileID: 102}\n  m_Children: []\n";

        string PhysBone(long compId = 500, long goId = 2, long rootTransId = 102,
            float pull = 0.35f, float spring = 0.45f, float stiffness = 0.65f, float gravity = 0.5f,
            float radius = 0.04f, int allowGrabbing = 1, int allowCollision = 1,
            string extraIgnores = "", string extraColliders = "") =>
            "--- !u!114 &" + compId + "\nMonoBehaviour:\n  m_GameObject: {fileID: " + goId + "}\n" +
            "  m_Script: {fileID: 1661641543, guid: 2a2c05204084d904aa4945ccff20d8e5, type: 3}\n" +
            "  m_Name: \n  m_EditorClassIdentifier: \n" +
            "  rootTransform: {fileID: " + rootTransId + "}\n" +
            "  ignoreTransforms: [" + extraIgnores + "]\n" +
            "  endpointPosition: {x: 0, y: -0.1, z: 0}\n" +
            "  multiChildType: 0\n" +
            "  pull: " + pull.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  spring: " + spring.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  stiffness: " + stiffness.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  gravity: " + gravity.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  gravityFalloff: 0\n" +
            "  immobile: 0.1\n" +
            "  radius: " + radius.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  allowCollision: " + allowCollision + "\n" +
            "  colliders: [" + extraColliders + "]\n" +
            "  allowGrabbing: " + allowGrabbing + "\n" +
            "  allowPosing: 1\n";

        string PhysBoneCollider(long compId = 600, long goId = 3, long rootTransId = 103,
            int shapeType = 0, float radius = 0.12f, float height = 0.25f, float posX = 0.01f, float posY = 0.05f, float posZ = -0.02f) =>
            "--- !u!114 &" + compId + "\nMonoBehaviour:\n  m_GameObject: {fileID: " + goId + "}\n" +
            "  m_Script: {fileID: -1631200402, guid: 2a2c05204084d904aa4945ccff20d8e5, type: 3}\n" +
            "  m_Name: \n  m_EditorClassIdentifier: \n" +
            "  rootTransform: {fileID: " + rootTransId + "}\n" +
            "  shapeType: " + shapeType + "\n" +
            "  radius: " + radius.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  height: " + height.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
            "  position: {x: " + posX.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", y: " + posY.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", z: " + posZ.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}\n" +
            "  rotation: {x: 0, y: 0, z: 0, w: 1}\n" +
            "  insideBounds: 0\n";

        string ModularAvatarBlocker(long compId = 700, long goId = 4) =>
            "--- !u!114 &" + compId + "\nMonoBehaviour:\n  m_GameObject: {fileID: " + goId + "}\n" +
            "  m_Script: {fileID: 11500000, guid: a5bf908a199a4648845ebe2fd3b5a4bd, type: 3}\n" +
            "  m_Name: \n  m_EditorClassIdentifier: \n";

        test("VRCPhysBone compiler parses exact forces, endpoints, and collision settings", () =>
        {
            string yaml = BaseScene() + PhysBone();
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Bones.Count == 1, "Expected 1 bone chain, got: " + plan.Bones.Count);

            var bone = plan.Bones[0];
            check(bone.RootTransformId == 102, "Expected rootTransform 102, got: " + bone.RootTransformId);
            check(Math.Abs(bone.Pull - 0.35f) < 0.001f, "Expected pull 0.35, got: " + bone.Pull);
            check(Math.Abs(bone.Spring - 0.45f) < 0.001f, "Expected spring 0.45, got: " + bone.Spring);
            check(Math.Abs(bone.Stiffness - 0.65f) < 0.001f, "Expected stiffness 0.65, got: " + bone.Stiffness);
            check(Math.Abs(bone.Gravity - 0.5f) < 0.001f, "Expected gravity 0.5, got: " + bone.Gravity);
            check(Math.Abs(bone.Radius - 0.04f) < 0.001f, "Expected radius 0.04, got: " + bone.Radius);
            check(bone.AllowGrabbing, "Expected AllowGrabbing true");
            check(bone.AllowCollision, "Expected AllowCollision true");
        });

        test("VRCPhysBoneCollider compiler parses sphere and capsule dimensions with local offset", () =>
        {
            string yaml = BaseScene() + PhysBoneCollider();
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Colliders.Count == 1, "Expected 1 collider, got: " + plan.Colliders.Count);

            var col = plan.Colliders[0];
            check(col.RootTransformId == 103, "Expected rootTransform 103, got: " + col.RootTransformId);
            check(Math.Abs(col.Radius - 0.12f) < 0.001f, "Expected radius 0.12, got: " + col.Radius);
            check(Math.Abs(col.Height - 0.25f) < 0.001f, "Expected height 0.25, got: " + col.Height);
            check(Math.Abs(col.Position.X - 0.01f) < 0.001f, "Expected pos X 0.01, got: " + col.Position.X);
            check(Math.Abs(col.Position.Y - 0.05f) < 0.001f, "Expected pos Y 0.05, got: " + col.Position.Y);
        });

        test("VRCPhysBone resolves collider references to VRCPhysBoneCollider", () =>
        {
            string yaml = BaseScene() + PhysBone(extraColliders: "{fileID: 600}") + PhysBoneCollider(compId: 600);
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Bones.Count == 1 && plan.Colliders.Count == 1, "Expected 1 bone and 1 collider");
            check(plan.Bones[0].ColliderIds.Contains(600), "PhysBone must retain reference to collider 600");
        });

        test("ModularAvatarPBBlocker automatically excludes blocked branches from parent PhysBone", () =>
        {

            string yaml = BaseScene() + PhysBone(rootTransId: 102) + ModularAvatarBlocker(compId: 700, goId: 4);
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Bones.Count == 1, "Expected 1 bone chain");
            check(plan.Bones[0].IgnoreTransformIds.Contains(104),
                "ModularAvatarPBBlocker on GameObject 4 must add Transform 104 to IgnoreTransformIds");
        });

        test("A component named like a PB Blocker with another script identity does not block bones", () =>
        {
            string impostor = "--- !u!114 &701\nMonoBehaviour:\n  m_GameObject: {fileID: 4}\n" +
                "  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}\n" +
                "  m_Name: ModularAvatarPBBlocker\n  m_EditorClassIdentifier: nadena.dev.modular_avatar.core::ModularAvatarPBBlocker\n" +
                "--- !u!114 &702\nMonoBehaviour:\n  m_GameObject: {fileID: 4}\n" +
                "  m_Script: {fileID: 1, guid: a5bf908a199a4648845ebe2fd3b5a4bd, type: 3}\n" +
                "  m_Name: \n  m_EditorClassIdentifier: \n";
            var plan = AvatarPhysBonePlanner.Compile(BaseScene() + PhysBone(rootTransId: 102) + impostor, 1);
            check(plan.Bones.Count == 1, "Expected 1 bone chain");
            check(!plan.Bones[0].IgnoreTransformIds.Contains(104), "A misleading PB Blocker identity excluded bones.");
        });

        test("PhysBone unreadable float, int and vector fields reject the chain with a diagnostic", () =>
        {
            foreach (var (from, to, field) in new[]
            {
                ("  pull: 0.35\n", "  pull: 0,35\n", "pull"),
                ("  allowPosing: 1\n", "  allowPosing: yes\n", "allowPosing"),
                ("  endpointPosition: {x: 0, y: -0.1, z: 0}\n", "  endpointPosition: {x: 0, y: NaN, z: 0}\n", "endpointPosition.y")
            })
            {
                string yaml = BaseScene() + PhysBone().Replace(from, to);
                check(yaml.Contains(to), "Fixture did not contain " + from.Trim());
                var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
                check(plan.Bones.Count == 0 && !plan.CanBuild, "Malformed " + field + " was silently defaulted.");
                check(plan.Diagnostics.Any(item => item.Code == "PHYSBONE_MALFORMED_NUMBER" && item.SourceId == 500 && item.Message.Contains(field)), Describe(plan));
            }
        });

        test("PhysBone collider unreadable radius rejects the collider with a diagnostic", () =>
        {
            string yaml = BaseScene() + PhysBoneCollider().Replace("  radius: 0.12\n", "  radius: wide\n");
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.Colliders.Count == 0 && !plan.CanBuild, "Malformed collider radius was silently defaulted.");
            check(plan.Diagnostics.Any(item => item.Code == "PHYSBONE_MALFORMED_NUMBER" && item.SourceId == 600 && item.Message.Contains("radius")), Describe(plan));
        });

        test("PhysBone absent numeric fields keep their Unity defaults", () =>
        {
            string yaml = BaseScene() + PhysBone().Replace("  pull: 0.35\n", "").Replace("  allowPosing: 1\n", "");
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.CanBuild && plan.Bones.Count == 1, Describe(plan));
            check(Math.Abs(plan.Bones[0].Pull - 0.2f) < 0.001f && plan.Bones[0].AllowPosing, "Absent fields lost their defaults.");
        });

        test("PhysBone tuning keeps Immobile direction and anchors VRChat defaults to Resonite chain defaults", () =>
        {
            var defaults = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { Pull = 0.2f, Spring = 0.2f, Immobile = 0.867f }, 0.05f);
            check(Math.Abs(defaults.Elasticity - 100f) < 0.001f, "Pull 0.2 must map to Resonite's default elasticity 100, got " + defaults.Elasticity);
            check(Math.Abs(defaults.Damping - 2f * 0.74f * 10f) < 0.001f, "Spring 0.2 must map to damping ratio 0.74, got " + defaults.Damping);
            check(Math.Abs(defaults.Inertia - 0.867f) < 0.0001f, "Immobile must carry root motion (Inertia = Immobile), got " + defaults.Inertia);
            check(defaults.Stiffness == 0f && defaults.GravityAcceleration == 0f, "Unlimited, weightless chain gained stiffness or gravity.");
            var bouncy = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { Pull = 0.2f, Spring = 1f }, 0.05f);
            var rigid = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { Pull = 0.2f, Spring = 0f }, 0.05f);
            check(bouncy.Damping < defaults.Damping && defaults.Damping < rigid.Damping, "More spring must mean less damping.");
        });

        test("PhysBone tuning maps angle limits and gravity from measured bone length", () =>
        {
            var cone = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { LimitType = 1, MaxAngle = 60f }, 0.05f);
            check(Math.Abs(cone.Stiffness - 0.5f) < 0.0001f, "A 60 degree cone must allow 2L(1-S) = L of deviation, got " + cone.Stiffness);
            check(PhysBoneTuning.Map(new AvatarPhysBoneDefinition { LimitType = 1, MaxAngle = 0f }, 0.05f).Stiffness == 1f, "A zero-angle limit must be rigid.");
            var heavy = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { Pull = 0.2f, Gravity = 1f }, 0.05f);
            check(Math.Abs(heavy.GravityAcceleration - 5f) < 0.0001f, "Gravity 1 must balance pull at about one radian of sag, got " + heavy.GravityAcceleration);
            check(PhysBoneTuning.Map(new AvatarPhysBoneDefinition { Pull = 0.2f, Gravity = 1f, GravityFalloff = 1f }, 0.05f).GravityAcceleration == 0f,
                "Full gravity falloff must leave the rest pose unloaded.");
            bool rejected = false;
            try { PhysBoneTuning.Map(new AvatarPhysBoneDefinition(), 0f); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            check(rejected, "An unmeasured bone length was silently defaulted.");
        });

        test("PhysBone planner reads limits, reports approximations and rejects unknown limit types", () =>
        {
            string limited = PhysBone().Replace("  allowPosing: 1\n", "  allowPosing: 1\n  limitType: 3\n  maxAngleX: 40\n" +
                "  pullCurve:\n    serializedVersion: 2\n    m_Curve:\n    - {time: 0, value: 1}\n");
            var plan = AvatarPhysBonePlanner.Compile(BaseScene() + limited, 1);
            check(plan.CanBuild && plan.Bones.Single().LimitType == 3 && plan.Bones.Single().MaxAngle == 40f, Describe(plan));
            check(plan.Diagnostics.Any(item => item.Code == "PHYSBONE_LIMIT_APPROXIMATED") &&
                  plan.Diagnostics.Any(item => item.Code == "PHYSBONE_CURVES_IGNORED" && item.Message.Contains("pullCurve")), Describe(plan));
            var bad = AvatarPhysBonePlanner.Compile(BaseScene() + PhysBone().Replace("  allowPosing: 1\n", "  allowPosing: 1\n  limitType: 7\n"), 1);
            check(bad.Bones.Count == 0 && bad.Diagnostics.Any(item => item.Code == "PHYSBONE_LIMIT_TYPE"), Describe(bad));
        });

        test("PhysBone compiler scopes chains to avatar root, rejecting foreign bones", () =>
        {
            string outsideScene = BaseScene() +
                "--- !u!1 &50\nGameObject:\n  m_Name: OutsideAvatar\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 150}\n" +
                "--- !u!4 &150\nTransform:\n  m_GameObject: {fileID: 50}\n  m_Father: {fileID: 0}\n  m_Children: []\n" +
                PhysBone(compId: 800, goId: 50, rootTransId: 150);

            var plan = AvatarPhysBonePlanner.Compile(outsideScene, 1);
            check(plan.Bones.Count == 0, "Bones outside avatar hierarchy must be ignored");
        });

        test("Multi-chain PhysBone simulation compiles complex avatar with 4 chains and 3 colliders", () =>
        {
            string multiChainScene = BaseScene() +

                "--- !u!1 &5\nGameObject:\n  m_Name: Skirt\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 105}\n" +
                "--- !u!4 &105\nTransform:\n  m_GameObject: {fileID: 5}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
                "--- !u!1 &6\nGameObject:\n  m_Name: Ear\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 106}\n" +
                "--- !u!4 &106\nTransform:\n  m_GameObject: {fileID: 6}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
                "--- !u!1 &7\nGameObject:\n  m_Name: Tail\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 107}\n" +
                "--- !u!4 &107\nTransform:\n  m_GameObject: {fileID: 7}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
                PhysBone(compId: 501, goId: 2, rootTransId: 102) +
                PhysBone(compId: 502, goId: 5, rootTransId: 105) +
                PhysBone(compId: 503, goId: 6, rootTransId: 106) +
                PhysBone(compId: 504, goId: 7, rootTransId: 107) +
                PhysBoneCollider(compId: 601, goId: 3, rootTransId: 103) +
                PhysBoneCollider(compId: 602, goId: 5, rootTransId: 105) +
                PhysBoneCollider(compId: 603, goId: 6, rootTransId: 106);

            var plan = AvatarPhysBonePlanner.Compile(multiChainScene, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Bones.Count == 4, "Expected 4 bone chains, got: " + plan.Bones.Count);
            check(plan.Colliders.Count == 3, "Expected 3 colliders, got: " + plan.Colliders.Count);
        });
        test("VRCPhysBoneCollider is identified by script fileID and never planned as a bone chain", () =>
        {
            string collider = PhysBoneCollider(compId: 600, goId: 2, rootTransId: 102).Replace("m_EditorClassIdentifier: \n",
                "m_EditorClassIdentifier: VRC.SDK3.Dynamics.PhysBone.Components::VRCPhysBoneCollider\n");
            var plan = AvatarPhysBonePlanner.Compile(BaseScene() + collider, 1);
            check(plan.Bones.Count == 0, "A collider was planned as a bone chain: " + plan.Bones.Count);
            check(plan.Colliders.Count == 1 && plan.Colliders[0].ComponentId == 600, "The collider was not planned as a collider.");
        });
        test("PhysBone identity ignores name and editor class text without the exact script GUID and fileID", () =>
        {
            string Impostor(long compId, string scriptFileId, string scriptGuid, string name, string editorClass) =>
                "--- !u!114 &" + compId + "\nMonoBehaviour:\n  m_GameObject: {fileID: 2}\n" +
                "  m_Script: {fileID: " + scriptFileId + ", guid: " + scriptGuid + ", type: 3}\n" +
                "  m_Name: " + name + "\n  m_EditorClassIdentifier: " + editorClass + "\n" +
                "  rootTransform: {fileID: 102}\n  ignoreTransforms: []\n  colliders: []\n";
            string yaml = BaseScene() +
                Impostor(801, "11500000", "0123456789abcdef0123456789abcdef", "DynamicBone", "VRC.SDK3.Dynamics.PhysBone::VRCPhysBone") +
                Impostor(802, "11500000", "0123456789abcdef0123456789abcdef", "DynamicBoneCollider", "VRC.SDK3.Dynamics.PhysBone::VRCPhysBoneCollider") +
                Impostor(803, "11500000", AvatarPhysBonePlanner.PhysBoneScriptGuid, "VRCPhysBone", "VRCPhysBone");
            var plan = AvatarPhysBonePlanner.Compile(yaml, 1);
            check(plan.Bones.Count == 0, "A name-only impostor was planned as a PhysBone: " + plan.Bones.Count);
            check(plan.Colliders.Count == 0, "A name-only impostor was planned as a collider: " + plan.Colliders.Count);
            var real = AvatarPhysBonePlanner.Compile(yaml + PhysBone(compId: 500), 1);
            check(real.Bones.Count == 1 && real.Bones[0].ComponentId == 500, "The real PhysBone did not plan beside impostors.");
        });

        test("PhysBone and collider targeting stripped FBX transforms compile within avatar and nested prefab instances while rejecting siblings", () =>
        {
            string strippedScene =
                "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n  m_PrefabInstance: {fileID: 900}\n  stripped: 1\n" +
                "--- !u!1001 &900\nPrefabInstance:\n  m_Modification:\n    m_TransformParent: {fileID: 0}\n" +
                "--- !u!1 &10\nGameObject:\n  m_PrefabInstance: {fileID: 900}\n  stripped: 1\n" +
                "--- !u!4 &20\nTransform:\n  m_PrefabInstance: {fileID: 900}\n  stripped: 1\n" +
                "--- !u!4 &21\nTransform:\n  m_PrefabInstance: {fileID: 900}\n  stripped: 1\n" +
                "--- !u!1001 &950\nPrefabInstance:\n  m_Modification:\n    m_TransformParent: {fileID: 20}\n" +
                "--- !u!1 &30\nGameObject:\n  m_PrefabInstance: {fileID: 950}\n  stripped: 1\n" +
                "--- !u!4 &40\nTransform:\n  m_PrefabInstance: {fileID: 950}\n  stripped: 1\n" +
                "--- !u!1001 &999\nPrefabInstance:\n  m_Modification:\n    m_TransformParent: {fileID: 0}\n" +
                "--- !u!1 &50\nGameObject:\n  m_PrefabInstance: {fileID: 999}\n  stripped: 1\n" +
                "--- !u!4 &60\nTransform:\n  m_PrefabInstance: {fileID: 999}\n  stripped: 1\n" +
                PhysBone(compId: 501, goId: 10, rootTransId: 20) +
                PhysBone(compId: 502, goId: 30, rootTransId: 40) +
                PhysBone(compId: 503, goId: 50, rootTransId: 60) +
                PhysBoneCollider(compId: 601, goId: 10, rootTransId: 21);

            var plan = AvatarPhysBonePlanner.Compile(strippedScene, 1);
            check(plan.CanBuild, Describe(plan));
            check(plan.Bones.Count == 2, $"Expected 2 owned stripped PhysBone chains, got {plan.Bones.Count}.");
            check(plan.Bones.Any(b => b.ComponentId == 501) && plan.Bones.Any(b => b.ComponentId == 502),
                "Expected avatar and nested prefab stripped PhysBones to compile.");
            check(!plan.Bones.Any(b => b.ComponentId == 503), "Sibling prefab instance PhysBone must be excluded.");
            check(plan.Colliders.Count == 1 && plan.Colliders[0].ComponentId == 601, "Expected stripped collider to compile.");

            var authoredHierarchy = new AuthoredAppearanceHierarchy(
                new[]
                {
                    new AuthoredAppearanceObject(1, 0, "Avatar", true),
                    new AuthoredAppearanceObject(70, 1, "AuthoredHair", true)
                },
                new[]
                {
                    new KeyValuePair<long, long>(80, 70)
                });
            string authoredOnlyScene =
                "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n" +
                "--- !u!4 &2\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n" +
                PhysBone(compId: 504, goId: 70, rootTransId: 0);
            var authoredPlan = AvatarPhysBonePlanner.Compile(authoredOnlyScene, 1, default, authoredHierarchy);
            check(authoredPlan.CanBuild && authoredPlan.Bones.Count == 1 && authoredPlan.Bones[0].RootTransformId == 80,
                "Expected PhysBone targeting stripped transform via AuthoredAppearanceHierarchy to resolve Transform 80.");
        });

        test("PhysBone tuning honors Advanced stiffness while preserving Simplified defaults and capsule/endpoint helpers", () =>
        {
            var simplified = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { IntegrationType = 0, Stiffness = 0.75f, LimitType = 0 }, 0.05f);
            check(simplified.Stiffness == 0f, "Simplified integration with no angle limit must preserve zero stiffness, got " + simplified.Stiffness);
            var advanced = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { IntegrationType = 1, Stiffness = 0.75f, LimitType = 0 }, 0.05f);
            check(Math.Abs(advanced.Stiffness - 0.75f) < 0.0001f, "Advanced integration must apply authored stiffness, got " + advanced.Stiffness);
            var advancedWithLimit = PhysBoneTuning.Map(new AvatarPhysBoneDefinition { IntegrationType = 1, Stiffness = 0.25f, LimitType = 1, MaxAngle = 60f }, 0.05f);
            check(Math.Abs(advancedWithLimit.Stiffness - 0.5f) < 0.0001f, "Advanced integration must take Max(stiffness, limitStiffness), got " + advancedWithLimit.Stiffness);

            check(!PhysBoneTuning.HasNonZeroEndpoint(new UnityPosition(0f, 0f, 0f)), "Zero endpoint must not synthesize child bone.");
            check(PhysBoneTuning.HasNonZeroEndpoint(new UnityPosition(0f, -0.1f, 0f)), "Non-zero endpoint must synthesize child bone.");

            var shortCapsule = PhysBoneTuning.CapsuleSphereOffsets(0.1f, 0.2f);
            check(shortCapsule.Length == 1 && shortCapsule[0] == 0f, "Sphere-sized capsule must emit single centered offset.");
            var tallCapsule = PhysBoneTuning.CapsuleSphereOffsets(0.05f, 0.30f);
            check(tallCapsule.Length is >= 2 and <= 5 &&
                  Math.Abs(tallCapsule[0] + 0.1f) < 0.0001f &&
                  Math.Abs(tallCapsule[^1] - 0.1f) < 0.0001f,
                "Tall capsule must emit 2..5 symmetric offsets spanning [-halfSpan, +halfSpan].");
        });

        test("PhysBone planner validates integration/shape types and emits diagnostics for approximated settings", () =>
        {
            string advancedYaml = BaseScene() + PhysBone()
                .Replace("  multiChildType: 0\n", "  multiChildType: 2\n")
                .Replace("  allowPosing: 1\n", "  integrationType: 1\n  isAnimated: 1\n  immobileType: 1\n  maxStretch: 0.25\n  allowPosing: 0\n");
            var plan = AvatarPhysBonePlanner.Compile(advancedYaml, 1);
            check(plan.CanBuild && plan.Bones.Count == 1 && plan.Bones[0].IntegrationType == 1 &&
                  plan.Bones[0].IsAnimated && plan.Bones[0].ImmobileType == 1, Describe(plan));
            check(plan.Diagnostics.Any(d => d.Code == "PHYSBONE_PARAMETERS_APPROXIMATED" &&
                  d.Message.Contains("maxStretch") && d.Message.Contains("isAnimated") &&
                  d.Message.Contains("immobileType") && d.Message.Contains("multiChildType") && d.Message.Contains("allowPosing=false")),
                Describe(plan));

            var badIntegration = AvatarPhysBonePlanner.Compile(BaseScene() + PhysBone().Replace("  allowPosing: 1\n", "  integrationType: 4\n  allowPosing: 1\n"), 1);
            check(badIntegration.Bones.Count == 0 && badIntegration.Diagnostics.Any(d => d.Code == "PHYSBONE_INTEGRATION_TYPE"), Describe(badIntegration));

            var badCollider = AvatarPhysBonePlanner.Compile(BaseScene() + PhysBoneCollider(shapeType: 9), 1);
            check(badCollider.Colliders.Count == 0 && badCollider.Diagnostics.Any(d => d.Code == "PHYSBONE_COLLIDER_SHAPE_TYPE"), Describe(badCollider));

            string colliderModes = BaseScene() +
                PhysBoneCollider(compId: 601, shapeType: 1, radius: 0.05f, height: 0.25f) +
                PhysBoneCollider(compId: 602, shapeType: 2) +
                PhysBoneCollider(compId: 603, shapeType: 0).Replace("  insideBounds: 0\n", "  insideBounds: 1\n");
            var modePlan = AvatarPhysBonePlanner.Compile(colliderModes, 1);
            check(modePlan.CanBuild &&
                  modePlan.Diagnostics.Any(d => d.Code == "PHYSBONE_COLLIDER_CAPSULE_APPROXIMATED" && d.SourceId == 601) &&
                  modePlan.Diagnostics.Any(d => d.Code == "PHYSBONE_COLLIDER_PLANE_UNSUPPORTED" && d.SourceId == 602) &&
                  modePlan.Diagnostics.Any(d => d.Code == "PHYSBONE_COLLIDER_INSIDE_BOUNDS_UNSUPPORTED" && d.SourceId == 603),
                Describe(modePlan));
        });
    }
}
