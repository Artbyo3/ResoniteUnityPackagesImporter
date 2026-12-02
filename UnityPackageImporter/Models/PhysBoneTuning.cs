#nullable enable
using System;

namespace UnityPackageImporter.Models;

public sealed record DynamicBoneSettings(float Elasticity, float Damping, float Inertia, float Stiffness, float GravityAcceleration);

public static class PhysBoneTuning
{
    public const float ElasticityPerPull = 500f;
    public const float MinimumElasticity = 10f;
    public const float RigidDampingRatio = 0.9f;
    public const float BouncyDampingRatio = 0.1f;

    public static DynamicBoneSettings Map(AvatarPhysBoneDefinition bone, float averageBoneLength)
    {
        ArgumentNullException.ThrowIfNull(bone);
        if (!float.IsFinite(averageBoneLength) || averageBoneLength <= 0f)
            throw new ArgumentOutOfRangeException(nameof(averageBoneLength), "A PhysBone chain needs a measured positive bone length.");
        float elasticity = MathF.Max(Clamp01(bone.Pull) * ElasticityPerPull, MinimumElasticity);
        float ratio = RigidDampingRatio + (BouncyDampingRatio - RigidDampingRatio) * Clamp01(bone.Spring);
        float damping = 2f * ratio * MathF.Sqrt(elasticity);
        float limitStiffness = bone.LimitType == 0 ? 0f : 1f - MathF.Sin(Math.Clamp(bone.MaxAngle, 0f, 180f) * MathF.PI / 360f);
        float stiffness = bone.IntegrationType == 1 ? MathF.Max(Clamp01(bone.Stiffness), limitStiffness) : limitStiffness;
        float gravity = bone.Gravity * (1f - Clamp01(bone.GravityFalloff)) * elasticity * averageBoneLength;
        return new(elasticity, damping, Clamp01(bone.Immobile), Clamp01(stiffness), gravity);
    }

    public static bool HasNonZeroEndpoint(UnityPosition endpoint) =>
        float.IsFinite(endpoint.X) && float.IsFinite(endpoint.Y) && float.IsFinite(endpoint.Z) &&
        (endpoint.X * endpoint.X + endpoint.Y * endpoint.Y + endpoint.Z * endpoint.Z) > 1e-8f;

    public static float[] CapsuleSphereOffsets(float radius, float height)
    {
        float r = MathF.Max(radius, 0.001f);
        float halfSpan = MathF.Max(0f, height * 0.5f - r);
        if (!float.IsFinite(halfSpan) || halfSpan <= 0.0005f)
            return new[] { 0f };
        int count = Math.Clamp((int)MathF.Ceiling(halfSpan * 2f / MathF.Max(r, 0.01f)) + 1, 2, 5);
        var offsets = new float[count];
        for (int i = 0; i < count; i++)
            offsets[i] = -halfSpan + (2f * halfSpan * i / (count - 1));
        return offsets;
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
