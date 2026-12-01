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

public static class AvatarConstraintPlanner
{
    public const int UnityRotationConstraintClassId = 1083451514;
    public const int UnityPositionConstraintClassId = 2083052904;
    public const int UnityParentConstraintClassId = 1773428102;
    public const int UnityLookAtConstraintClassId = 1953259897;
    public const int UnityAimConstraintClassId = 1183024368;
    public const int UnityScaleConstraintClassId = 894565638;

    public const string VrcConstraintScriptGuid = "e7401dbab6930064d96a7d0e140d7c71";
    public const long VrcParentConstraintScriptFileId = 575728033;
    public const long VrcPositionConstraintScriptFileId = 1116338486;
    public const long VrcRotationConstraintScriptFileId = 1788371120;
    public const long VrcScaleConstraintScriptFileId = 41250163;
    public const long VrcAimConstraintScriptFileId = -926596935;
    public const long VrcLookAtConstraintScriptFileId = -372946275;

    private static readonly Dictionary<long, AvatarConstraintType> VrcConstraintTypes = new()
    {
        [VrcParentConstraintScriptFileId] = AvatarConstraintType.Parent,
        [VrcPositionConstraintScriptFileId] = AvatarConstraintType.Position,
        [VrcRotationConstraintScriptFileId] = AvatarConstraintType.Rotation,
        [VrcScaleConstraintScriptFileId] = AvatarConstraintType.Scale,
        [VrcAimConstraintScriptFileId] = AvatarConstraintType.Aim,
        [VrcLookAtConstraintScriptFileId] = AvatarConstraintType.LookAt
    };

    private static readonly Dictionary<int, AvatarConstraintType> UnityConstraintTypes = new()
    {
        [UnityRotationConstraintClassId] = AvatarConstraintType.Rotation,
        [UnityPositionConstraintClassId] = AvatarConstraintType.Position,
        [UnityParentConstraintClassId] = AvatarConstraintType.Parent,
        [UnityLookAtConstraintClassId] = AvatarConstraintType.LookAt,
        [UnityAimConstraintClassId] = AvatarConstraintType.Aim,
        [UnityScaleConstraintClassId] = AvatarConstraintType.Scale
    };

    public static AvatarConstraintPlan Compile(string yaml, long avatarRootId, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var diagnostics = new List<InitialAppearanceDiagnostic>();
        void Report(string code, string message, long source = 0, InitialAppearanceSeverity severity = InitialAppearanceSeverity.Warning) =>
            diagnostics.Add(new(severity, "CONSTRAINT_" + code, message, source));

        if (string.IsNullOrWhiteSpace(yaml))
        {
            return new AvatarConstraintPlan { Diagnostics = diagnostics.AsReadOnly() };
        }

        var stream = new YamlStream();
        try
        {
            string normalized = Regex.Replace(AvatarPackageIndex.NormalizeDocumentHeaders(yaml), @"(?m)^(---[ \t]+)!u!(\d+)", "$1!<tag:unity3d.com,2011:$2>");
            stream.Load(new StringReader(normalized));
        }
        catch (Exception ex) when (ex is YamlException or InvalidDataException)
        {
            Report("YAML_PARSE", "Failed to parse YAML for constraint compilation: " + ex.Message, 0, InitialAppearanceSeverity.Error);
            return new AvatarConstraintPlan { Diagnostics = diagnostics.AsReadOnly(), HasUnsupportedContext = true };
        }

        token.ThrowIfCancellationRequested();


        var gameObjectToTransform = new Dictionary<long, long>();
        var transformToGameObject = new Dictionary<long, long>();
        var transformParents = new Dictionary<long, long>();
        var rawComponents = new List<(long FileId, int ClassId, YamlMappingNode Body)>();

        foreach (var doc in stream.Documents)
        {
            token.ThrowIfCancellationRequested();
            if (doc.RootNode is not YamlMappingNode rootNode || rootNode.Children.Count != 1) continue;
            var entry = rootNode.Children.First();
            if (entry.Value is not YamlMappingNode body) continue;

            long fileId = ParseHeaderId(rootNode);
            string tag = rootNode.Tag.Value ?? "";
            int classId = ParseClassId(tag);

            if (classId == 1)
            {

            }
            else if (classId == 4)
            {
                long goId = ReferenceNode(Get(body, "m_GameObject"));
                transformToGameObject[fileId] = goId;
                if (goId != 0) gameObjectToTransform[goId] = fileId;

                long father = ReferenceNode(Get(body, "m_Father"));
                if (father != 0) transformParents[fileId] = father;
            }
            else
            {
                rawComponents.Add((fileId, classId, body));
            }
        }

        bool Descends(long childTrans, long ancestorTrans)
        {
            if (childTrans == 0 || ancestorTrans == 0) return false;
            long cur = childTrans;
            while (cur != 0)
            {
                if (cur == ancestorTrans) return true;
                cur = transformParents.GetValueOrDefault(cur);
            }
            return false;
        }

        long avatarRootTransform = gameObjectToTransform.GetValueOrDefault(avatarRootId);

        var constraints = new List<AvatarConstraintDefinition>();
        var targetToSources = new Dictionary<long, List<long>>();

        foreach (var (fileId, classId, body) in rawComponents)
        {
            token.ThrowIfCancellationRequested();
            AvatarConstraintType? constraintType = null;

            if (UnityConstraintTypes.TryGetValue(classId, out var unityType))
                constraintType = unityType;
            else if (classId == 114)
            {
                var script = Get(body, "m_Script") as YamlMappingNode;
                if (Text(script, "guid").Equals(VrcConstraintScriptGuid, StringComparison.OrdinalIgnoreCase))
                {
                    string scriptFileId = Text(script, "fileID");
                    if (!long.TryParse(scriptFileId, NumberStyles.Integer, CultureInfo.InvariantCulture, out long scriptId))
                        Report("MALFORMED_SCRIPT", $"VRChat constraint script reference has an unreadable fileID '{scriptFileId}'.", fileId, InitialAppearanceSeverity.Error);
                    else if (VrcConstraintTypes.TryGetValue(scriptId, out var vrcType))
                        constraintType = vrcType;
                    else
                        Report("UNKNOWN_SCRIPT", $"VRChat constraint assembly script fileID {scriptId} is not a known constraint type.", fileId);
                }
            }

            if (!constraintType.HasValue) continue;

            long goId = ReferenceNode(Get(body, "m_GameObject"));
            long targetTransId = gameObjectToTransform.GetValueOrDefault(goId);


            if (avatarRootTransform != 0 && targetTransId != 0 && !Descends(targetTransId, avatarRootTransform))
                continue;


            var numbers = new SourceNumberReader();
            var sources = new List<AvatarConstraintSource>();
            var sourcesSeq = Sequence(body, "m_Sources").Concat(Sequence(body, "Sources"));
            foreach (var item in sourcesSeq)
            {
                if (item is not YamlMappingNode srcMap) continue;
                long srcTrans = ReferenceNode(Get(srcMap, "sourceTransform")) | ReferenceNode(Get(srcMap, "SourceTransform"));
                float srcWeight = numbers.Float(srcMap, 1.0f, "weight", "Weight");
                if (srcTrans != 0)
                {

                    if (avatarRootTransform != 0 && !Descends(srcTrans, avatarRootTransform))
                    {
                        Report("EXTERNAL_SOURCE", $"Constraint source transform {srcTrans} is outside avatar hierarchy and was skipped.", fileId);
                        continue;
                    }
                    sources.Add(new AvatarConstraintSource(srcTrans, srcWeight));
                }
            }

            if (sources.Count == 0)
            {
                Report("NO_SOURCES", $"Constraint on GameObject {goId} has no valid sources within avatar scope.", fileId);
                continue;
            }


            if (sources.Any(s => s.SourceTransformId == targetTransId))
            {
                Report("SELF_REFERENCE", $"Constraint on Transform {targetTransId} references itself as a source.", fileId, InitialAppearanceSeverity.Error);
                continue;
            }

            bool isActive = numbers.Int(body, 1, "m_IsContraintActive", "IsActive") != 0;
            float weight = Math.Clamp(numbers.Float(body, 1.0f, "m_Weight", "Weight"), 0f, 1f);

            var posOffset = numbers.Vector3(body, "m_TranslationOffsets", "PositionOffset");
            var rotOffset = numbers.Vector4(body, "m_RotationOffsets", "RotationOffset");

            bool affX = numbers.Int(body, 1, "m_AffectTranslationX", "AffectTranslationX") != 0;
            bool affY = numbers.Int(body, 1, "m_AffectTranslationY", "AffectTranslationY") != 0;
            bool affZ = numbers.Int(body, 1, "m_AffectTranslationZ", "AffectTranslationZ") != 0;

            bool rotX = numbers.Int(body, 1, "m_AffectRotationX", "AffectRotationX") != 0;
            bool rotY = numbers.Int(body, 1, "m_AffectRotationY", "AffectRotationY") != 0;
            bool rotZ = numbers.Int(body, 1, "m_AffectRotationZ", "AffectRotationZ") != 0;

            if (numbers.Malformed.Count > 0)
            {
                Report("MALFORMED_NUMBER", $"Constraint has unreadable numeric fields ({string.Join(", ", numbers.Malformed)}); it was not converted.", fileId, InitialAppearanceSeverity.Error);
                continue;
            }

            var def = new AvatarConstraintDefinition
            {
                ComponentId = fileId,
                GameObjectId = goId,
                TargetTransformId = targetTransId,
                Type = constraintType.Value,
                IsActive = isActive,
                Weight = weight,
                Sources = sources.AsReadOnly(),
                PositionOffset = posOffset,
                RotationOffset = rotOffset,
                AffectTranslation = (affX, affY, affZ),
                AffectRotation = (rotX, rotY, rotZ)
            };

            constraints.Add(def);

            if (!targetToSources.TryGetValue(targetTransId, out var srcList))
            {
                srcList = new List<long>();
                targetToSources[targetTransId] = srcList;
            }
            srcList.AddRange(sources.Select(s => s.SourceTransformId));
        }


        foreach (var (target, srcs) in targetToSources)
        {
            foreach (var src in srcs)
            {
                if (targetToSources.TryGetValue(src, out var reverseSrcs) && reverseSrcs.Contains(target))
                {
                    Report("CYCLE_DETECTED", $"Cyclic constraint dependency detected between transforms {target} and {src}.", 0, InitialAppearanceSeverity.Error);
                }
            }
        }

        return new AvatarConstraintPlan
        {
            Constraints = constraints.AsReadOnly(),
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

    private static long ParseHeaderId(YamlMappingNode rootNode)
    {
        if (!string.IsNullOrEmpty(rootNode.Anchor.Value) &&
            long.TryParse(rootNode.Anchor.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
            return id;
        return 0;
    }

    private static int ParseClassId(string tag)
    {
        if (tag.StartsWith("tag:unity3d.com,2011:", StringComparison.Ordinal) &&
            int.TryParse(tag["tag:unity3d.com,2011:".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int classId))
            return classId;
        return 0;
    }
}
