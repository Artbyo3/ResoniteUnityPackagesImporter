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
        float stiffness = bone.LimitType == 0 ? 0f : 1f - MathF.Sin(Math.Clamp(bone.MaxAngle, 0f, 180f) * MathF.PI / 360f);
        float gravity = bone.Gravity * (1f - Clamp01(bone.GravityFalloff)) * elasticity * averageBoneLength;
        return new(elasticity, damping, Clamp01(bone.Immobile), Clamp01(stiffness), gravity);
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
