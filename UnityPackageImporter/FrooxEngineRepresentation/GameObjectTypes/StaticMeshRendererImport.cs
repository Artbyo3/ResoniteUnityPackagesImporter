using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FrooxEngine;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes;

public partial class SkinnedMeshRenderer
{
    [YamlDotNet.Serialization.YamlIgnore]
    internal bool IsStaticMesh { get; set; }

    private async Task InstantiateStaticAsync(IUnityStructureImporter importer)
    {
        FrooxEngine.MeshRenderer template;
        Slot target;
        if (!string.IsNullOrEmpty(m_CorrespondingSourceObject?.guid))
        {
            if (m_PrefabInstance?.TryGetValue("fileID", out ulong instanceId) != true ||
                !importer.existingIUnityObjects.TryGetValue(instanceId, out var instance) || instance is not PrefabInstance prefab)
                throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} cannot resolve its source instance."),
                    ReportFailureReason.StaticRendererUnresolved);
            await prefab.InstanciateAsync(importer);
            await default(ToWorld);
            if (prefab.importask == null || !string.Equals(prefab.ResolvedFbxGuid, m_CorrespondingSourceObject.guid, StringComparison.OrdinalIgnoreCase))
                throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} cannot resolve its owning model identity."),
                    ReportFailureReason.StaticRendererUnresolved);
            if (prefab.importask.DecodeSkipped)
            {
                HasMissingMeshReference = true;
                UnityPackageImporter.Warn(ModelDecodeFallback.MissingMeshWarning(id, prefab.ResolvedFbxGuid));
                return;
            }
            template = prefab.importask.ResolveStaticRendererTemplate(m_CorrespondingSourceObject.fileID);
            target = template?.Slot;
        }
        else
        {
            if (m_GameObject == null || !m_GameObject.TryGetValue("fileID", out ulong ownerId) ||
                !importer.existingIUnityObjects.TryGetValue(ownerId, out var owner) || owner is not GameObject gameObject)
                throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} has no local GameObject."),
                    ReportFailureReason.StaticRendererUnresolved);
            var filter = AvatarConversionScope.Unique(importer.existingIUnityObjects.Values.OfType<MeshFilter>()
                .Where(candidate => candidate.m_GameObject?.TryGetValue("fileID", out ulong candidateOwner) == true && candidateOwner == ownerId));
            m_Mesh = filter?.m_Mesh;
            if (m_Mesh == null || string.IsNullOrEmpty(m_Mesh.guid))
                throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} has no unique MeshFilter with a mesh identity."),
                    ReportFailureReason.StaticRendererUnresolved);
            await default(ToWorld);
            if (importer.unityProjectImporter.SharedImportedFBXScenes.TryGetValue(m_Mesh.guid, out var model) && model.DecodeSkipped)
            {
                await gameObject.InstanciateAsync(importer);
                HasMissingMeshReference = true;
                UnityPackageImporter.Warn(ModelDecodeFallback.MissingMeshWarning(id, m_Mesh.guid));
                return;
            }
            template = importer.unityProjectImporter.SharedImportedFBXScenes.TryGetValue(m_Mesh.guid, out model)
                ? model.ResolveStaticMeshTemplate(m_Mesh.fileID)
                : await UnityMeshSourceImporter.ResolveAsync(importer.unityProjectImporter, m_Mesh);
            await gameObject.InstanciateAsync(importer);
            await default(ToWorld);
            target = gameObject.frooxEngineSlot;
        }
        importer.unityProjectImporter.Session?.Check();
        var resolution = MeshReferenceLookup.ClassifyStaticRenderer(template?.Mesh.Target != null, target != null && !target.IsDestroyed);
        if (resolution == StaticRendererResolution.MissingMesh)
        {
            HasMissingMeshReference = true;
            long meshFileId = m_Mesh?.fileID ?? m_CorrespondingSourceObject?.fileID ?? 0;
            string meshGuid = !string.IsNullOrEmpty(m_Mesh?.guid) ? m_Mesh.guid : m_CorrespondingSourceObject?.guid;
            UnityPackageImporter.Warn($"Missing mesh reference for renderer {id}: fileID {meshFileId}, model GUID {meshGuid}. Renderer skipped; owning object retained.");
            return;
        }
        if (resolution == StaticRendererResolution.MissingOwner)
            throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} cannot resolve its exact mesh or owner identity."),
                ReportFailureReason.StaticRendererUnresolved);
        var originalMaterials = template.Materials.ToArray();
        var previousRenderer = target.GetComponents<FrooxEngine.MeshRenderer>()
            .SingleOrDefault(renderer => MeshReferenceLookup.IsExactStaticRenderer(renderer.GetType(), typeof(FrooxEngine.MeshRenderer)));
        createdMeshRenderer = target.GetComponentOrAttach<FrooxEngine.SkinnedMeshRenderer>();
        createdMeshRenderer.Mesh.Target = template.Mesh.Target;
        createdMeshRenderer.Enabled = m_Enabled != 0;
        createdMeshRenderer.Bones.Clear();
        createdMeshRenderer.Materials.Clear();
        materials.Clear();
        foreach (var material in originalMaterials)
        {
            createdMeshRenderer.Materials.Add().Target = material;
            materials.Add(material == null ? new FileImportHelperTaskMaterial(importer.unityProjectImporter) :
                new FileImportHelperTaskMaterial(importer.unityProjectImporter, material));
        }
        await ImportMeshReadiness.WaitAsync(new[] { createdMeshRenderer }, importer.unityProjectImporter.Session?.Token ?? default);
        await default(ToWorld);
        if (createdMeshRenderer.Mesh.Asset.Data.Bones.Any())
            throw ReportFailureDetails.Tag(new InvalidDataException($"Static renderer {id} refers to a mesh requiring skin bindings."),
                ReportFailureReason.StaticRendererRequiresSkin);
        SkinnedBoundsPolicy.ApplyAfterBones(createdMeshRenderer, "Unity static renderer import");
        previousRenderer?.Destroy();
        await default(ToBackground);
    }
}
