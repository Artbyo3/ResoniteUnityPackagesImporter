#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

public static class AvatarPhysBonePlanner
{
    public const string PhysBoneScriptGuid = "2a2c05204084d904aa4945ccff20d8e5";
    public const long PhysBoneScriptFileId = 1661641543;
    public const long PhysBoneColliderScriptFileId = -1631200402;
    public const string ModularAvatarBlockerScriptGuid = "a5bf908a199a4648845ebe2fd3b5a4bd";

    public static AvatarPhysBonePlan Compile(string yaml, long avatarRootId, CancellationToken token = default,
        AuthoredAppearanceHierarchy? authoredHierarchy = null)
    {
        token.ThrowIfCancellationRequested();
        var diagnostics = new List<InitialAppearanceDiagnostic>();
        void Report(string code, string message, long source = 0, InitialAppearanceSeverity severity = InitialAppearanceSeverity.Warning) =>
            diagnostics.Add(new(severity, "PHYSBONE_" + code, message, source));

        if (string.IsNullOrWhiteSpace(yaml))
        {
            return new AvatarPhysBonePlan { Diagnostics = diagnostics.AsReadOnly() };
        }

        var stream = new YamlStream();
        try
        {
            string normalized = Regex.Replace(AvatarPackageIndex.NormalizeDocumentHeaders(yaml), @"(?m)^(---[ \t]+)!u!(\d+)", "$1!<tag:unity3d.com,2011:$2>");
            stream.Load(new StringReader(normalized));
        }
        catch (Exception ex) when (ex is YamlException or InvalidDataException)
        {
            Report("YAML_PARSE", "Failed to parse YAML for PhysBone compilation: " + ex.Message);
            return new AvatarPhysBonePlan { Diagnostics = diagnostics.AsReadOnly(), HasUnsupportedContext = true };
        }

        token.ThrowIfCancellationRequested();

        var scope = new UnityTransformScope(stream.Documents, avatarRootId, authoredHierarchy);
        var components = new List<(long Id, int ClassId, YamlMappingNode Body)>();

        foreach (var doc in stream.Documents)
        {
            token.ThrowIfCancellationRequested();
            if (doc.RootNode is not YamlMappingNode rootNode || rootNode.Children.Count != 1) continue;
            var entry = rootNode.Children.First();
            if (entry.Value is not YamlMappingNode body) continue;
            string tag = rootNode.Tag.Value ?? "";
            long fileId = ParseHeaderId(rootNode);
            int classId = ParseClassId(tag, entry.Key);

            if (classId == 114)
            {
                components.Add((fileId, classId, body));
            }
        }

        var colliders = new List<AvatarPhysBoneColliderDefinition>();
        var colliderIds = new HashSet<long>();

        foreach (var (compFileId, _, body) in components)
        {
            token.ThrowIfCancellationRequested();
            var script = Get(body, "m_Script") as YamlMappingNode;
            string guid = Text(script, "guid");
            long scriptId = ParseLong(Text(script, "fileID"));

            bool isPhysBoneCollider = scriptId == PhysBoneColliderScriptFileId && guid.Equals(PhysBoneScriptGuid, StringComparison.OrdinalIgnoreCase);

            if (!isPhysBoneCollider) continue;

            long goId = ReferenceNode(Get(body, "m_GameObject"));
            long transId = scope.ResolveTransformId(goId);
            long rootTransId = ReferenceNode(Get(body, "rootTransform"));
            if (rootTransId == 0) rootTransId = transId;

            if (!scope.IsOwnedTarget(goId, rootTransId))
                continue;

            var numbers = new SourceNumberReader();
            int shapeType = numbers.Int(body, 0, "shapeType");
            float radius = numbers.Float(body, 0.05f, "radius");
            float height = numbers.Float(body, 0.1f, "height");
            var pos = numbers.Vector3(body, "position");
            var rot = numbers.Vector4(body, "rotation");
            bool insideBounds = numbers.Int(body, 0, "insideBounds") != 0;
            if (numbers.Malformed.Count > 0)
            {
                Report("MALFORMED_NUMBER", $"PhysBone collider has unreadable numeric fields ({string.Join(", ", numbers.Malformed)}); the collider was not converted.", compFileId, InitialAppearanceSeverity.Error);
                continue;
            }
            if (shapeType is < 0 or > 2)
            {
                Report("COLLIDER_SHAPE_TYPE", $"PhysBone collider shapeType {shapeType} is not a known VRChat collider shape; the collider was not converted.", compFileId, InitialAppearanceSeverity.Error);
                continue;
            }
            if (insideBounds)
            {
                Report("COLLIDER_INSIDE_BOUNDS_UNSUPPORTED", "PhysBone insideBounds collider has no inward Resonite DynamicBone equivalent and is skipped to prevent inverted repulsion.", compFileId, InitialAppearanceSeverity.Info);
            }
            else if (shapeType == 2)
            {
                Report("COLLIDER_PLANE_UNSUPPORTED", "PhysBone plane collider has no Resonite DynamicBone equivalent and is skipped.", compFileId, InitialAppearanceSeverity.Info);
            }
            else if (shapeType == 1 && height > radius * 2f)
            {
                Report("COLLIDER_CAPSULE_APPROXIMATED", "PhysBone capsule collider is approximated along its local Y axis using DynamicBoneSphereColliders.", compFileId, InitialAppearanceSeverity.Info);
            }

            var colDef = new AvatarPhysBoneColliderDefinition
            {
                ComponentId = compFileId,
                GameObjectId = goId,
                RootTransformId = rootTransId,
                ShapeType = shapeType,
                Radius = Math.Max(0.001f, radius),
                Height = Math.Max(0.001f, height),
                Position = pos,
                Rotation = rot,
                InsideBounds = insideBounds
            };

            colliders.Add(colDef);
            colliderIds.Add(compFileId);
        }


        var blockerTransforms = new List<long>();
        foreach (var (_, _, body) in components)
        {
            token.ThrowIfCancellationRequested();
            var script = Get(body, "m_Script") as YamlMappingNode;
            string guid = Text(script, "guid");

            if (guid.Equals(ModularAvatarBlockerScriptGuid, StringComparison.OrdinalIgnoreCase) &&
                ParseLong(Text(script, "fileID")) == AvatarPackageIndex.MonoScriptFileId)
            {
                long goId = ReferenceNode(Get(body, "m_GameObject"));
                long transId = scope.ResolveTransformId(goId);
                if (transId != 0 && scope.IsOwnedTarget(goId, transId))
                {
                    blockerTransforms.Add(transId);
                }
            }
        }


        var bones = new List<AvatarPhysBoneDefinition>();

        foreach (var (compFileId, _, body) in components)
        {
            token.ThrowIfCancellationRequested();
            var script = Get(body, "m_Script") as YamlMappingNode;
            string guid = Text(script, "guid");
            long scriptId = ParseLong(Text(script, "fileID"));

            bool isPhysBone = scriptId == PhysBoneScriptFileId && guid.Equals(PhysBoneScriptGuid, StringComparison.OrdinalIgnoreCase);

            if (!isPhysBone || colliderIds.Contains(compFileId)) continue;

            long goId = ReferenceNode(Get(body, "m_GameObject"));
            long transId = scope.ResolveTransformId(goId);
            long rootTransId = ReferenceNode(Get(body, "rootTransform"));
            if (rootTransId == 0) rootTransId = transId;

            if (!scope.IsOwnedTarget(goId, rootTransId))
                continue;

            var ignores = Sequence(body, "ignoreTransforms")
                .Select(ReferenceNode)
                .Where(id => id != 0)
                .ToList();

            foreach (var blockerTrans in blockerTransforms)
            {
                if (blockerTrans != rootTransId && scope.Descends(blockerTrans, rootTransId) && !ignores.Contains(blockerTrans))
                {
                    ignores.Add(blockerTrans);
                }
            }

            var numbers = new SourceNumberReader();
            var endpoint = numbers.Vector3(body, "endpointPosition");
            int multiChildType = numbers.Int(body, 0, "multiChildType");
            int integrationType = numbers.Int(body, 0, "integrationType");
            bool isAnimated = numbers.Int(body, 0, "isAnimated") != 0;
            int immobileType = numbers.Int(body, 0, "immobileType");
            float pull = Math.Clamp(numbers.Float(body, 0.2f, "pull"), 0f, 1f);
            float spring = Math.Clamp(numbers.Float(body, 0.2f, "spring"), 0f, 1f);
            float stiffness = Math.Clamp(numbers.Float(body, 0.2f, "stiffness"), 0f, 1f);
            float gravity = numbers.Float(body, 0f, "gravity");
            float gravityFalloff = Math.Clamp(numbers.Float(body, 0f, "gravityFalloff"), 0f, 1f);
            float immobile = Math.Clamp(numbers.Float(body, 0f, "immobile"), 0f, 1f);
            float radius = Math.Max(0f, numbers.Float(body, 0.02f, "radius"));
            bool allowCollision = numbers.Int(body, 1, "allowCollision") != 0;
            bool allowGrabbing = numbers.Int(body, 1, "allowGrabbing") != 0;
            bool allowPosing = numbers.Int(body, 1, "allowPosing") != 0;
            float maxStretch = numbers.Float(body, 0f, "maxStretch");
            int limitType = numbers.Int(body, 0, "limitType");
            float maxAngle = Math.Clamp(numbers.Float(body, 45f, "maxAngleX"), 0f, 180f);
            if (numbers.Malformed.Count > 0)
            {
                Report("MALFORMED_NUMBER", $"PhysBone has unreadable numeric fields ({string.Join(", ", numbers.Malformed)}); the chain was not converted.", compFileId, InitialAppearanceSeverity.Error);
                continue;
            }
            if (integrationType is < 0 or > 1)
            {
                Report("INTEGRATION_TYPE", $"PhysBone integrationType {integrationType} is not a known VRChat integration mode; the chain was not converted.", compFileId, InitialAppearanceSeverity.Error);
                continue;
            }
            if (limitType is < 0 or > 3)
            {
                Report("LIMIT_TYPE", $"PhysBone limitType {limitType} is not a known VRChat limit; the chain was not converted.", compFileId, InitialAppearanceSeverity.Error);
                continue;
            }
            if (limitType is 2 or 3)
                Report("LIMIT_APPROXIMATED", "PhysBone hinge/polar limit is applied as a cone of maxAngleX; Resonite chains have no per-axis limits.", compFileId, InitialAppearanceSeverity.Info);
            var curves = new[] { "pullCurve", "springCurve", "stiffnessCurve", "gravityCurve", "immobileCurve", "radiusCurve", "limitCurve" }
                .Where(name => Get(body, name) is YamlMappingNode curve && Get(curve, "m_Curve") is YamlSequenceNode keys && keys.Children.Count > 0)
                .ToArray();
            if (curves.Length > 0)
                Report("CURVES_IGNORED", "PhysBone per-bone curves (" + string.Join(", ", curves) + ") have no Resonite equivalent; the chain uses the base values.", compFileId, InitialAppearanceSeverity.Info);
            var approximated = new List<string>();
            if (maxStretch > 0.0001f) approximated.Add("maxStretch");
            if (isAnimated) approximated.Add("isAnimated");
            if (immobileType != 0) approximated.Add("immobileType");
            if (multiChildType != 0) approximated.Add("multiChildType");
            if (!allowPosing) approximated.Add("allowPosing=false");
            if (approximated.Count > 0)
                Report("PARAMETERS_APPROXIMATED", "PhysBone settings (" + string.Join(", ", approximated) + ") have no direct Resonite DynamicBone equivalent and are ignored.", compFileId, InitialAppearanceSeverity.Info);

            var referencedColliders = Sequence(body, "colliders")
                .Select(ReferenceNode)
                .Where(id => id != 0)
                .ToList();

            var boneDef = new AvatarPhysBoneDefinition
            {
                ComponentId = compFileId,
                GameObjectId = goId,
                RootTransformId = rootTransId,
                IgnoreTransformIds = ignores.AsReadOnly(),
                EndpointPosition = endpoint,
                MultiChildType = multiChildType,
                IntegrationType = integrationType,
                IsAnimated = isAnimated,
                ImmobileType = immobileType,
                Pull = pull,
                Spring = spring,
                Stiffness = stiffness,
                Gravity = gravity,
                GravityFalloff = gravityFalloff,
                Immobile = immobile,
                LimitType = limitType,
                MaxAngle = maxAngle,
                Radius = radius,
                AllowCollision = allowCollision,
                ColliderIds = referencedColliders.AsReadOnly(),
                AllowGrabbing = allowGrabbing,
                AllowPosing = allowPosing,
                MaxStretch = maxStretch
            };

            bones.Add(boneDef);
        }

        return new AvatarPhysBonePlan
        {
            Bones = bones.AsReadOnly(),
            Colliders = colliders.AsReadOnly(),
            Diagnostics = diagnostics.AsReadOnly(),
            HasUnsupportedContext = diagnostics.Any(d => d.Severity == InitialAppearanceSeverity.Error)
        };
    }

    private static YamlNode? Get(YamlMappingNode? node, string key) =>
        node != null && node.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;

    private static string Text(YamlNode? node, string key) =>
        node is YamlMappingNode mapping && Get(mapping, key) is YamlScalarNode scalar ? (scalar.Value ?? "") : "";

    private static IEnumerable<YamlNode> Sequence(YamlMappingNode? node, string key) =>
        node != null && Get(node, key) is YamlSequenceNode sequence ? sequence.Children : Enumerable.Empty<YamlNode>();

    private static long ReferenceNode(YamlNode? node) =>
        node is YamlMappingNode mapping && Get(mapping, "fileID") is YamlScalarNode scalar &&
        long.TryParse(scalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;

    private static long ParseLong(string value, long fallback = 0) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result) ? result : fallback;

    private static long ParseHeaderId(YamlMappingNode rootNode)
    {
        if (!string.IsNullOrEmpty(rootNode.Anchor.Value) &&
            long.TryParse(rootNode.Anchor.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
            return id;
        return 0;
    }

    private static int ParseClassId(string tag, YamlNode key)
    {
        if (tag.StartsWith("tag:unity3d.com,2011:", StringComparison.Ordinal) &&
            int.TryParse(tag["tag:unity3d.com,2011:".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int classId))
            return classId;
        return 0;
    }
}
