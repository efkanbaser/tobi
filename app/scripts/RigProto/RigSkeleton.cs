using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>One bone: a rest pose (canvas pixels) and the current pose. Angles are absolute, in radians, clockwise on screen.</summary>
public sealed class RigBone
{
    public string Name;
    public Vector2 RestPos;
    public float RestAngle, Length;
    public Vector2 Pos;
    public float Angle, Cos = 1f, Sin;

    public void SetPose(Vector2 pos, float angle)
    {
        Pos = pos;
        Angle = angle;
        Cos = Mathf.Cos(angle);
        Sin = Mathf.Sin(angle);
    }

    public void ResetPose() => SetPose(RestPos, RestAngle);

    /// <summary>Where a point that sits at restPoint in the rest pose is now, when it is carried by this bone.</summary>
    public Vector2 Carry(Vector2 restPoint) => Pos + RigMath.Rotate(restPoint - RestPos, Angle - RestAngle);

    public Vector2 End => Pos + new Vector2(Cos, Sin) * Length;
}

/// <summary>A leg: three bones (upper, lower, paw) and what the IK needs to know about them.</summary>
public sealed class RigLegDef
{
    public string Name;
    public bool Front;
    /// <summary>Bone that carries the top of the leg (rump or chest).</summary>
    public int Parent;
    public int Upper, Lower, Paw;
    public Vector2 J0, J1, J2, Toe;
    public float L1, L2, PawLength, PawAngle;
    /// <summary>+1: the middle joint bends backward (front elbow), -1: forward (hind knee).</summary>
    public float BendSign;
    /// <summary>Rest distance from the top joint to the ankle (the wrist, or the hock).</summary>
    public float RestReach;
    public float Curl;
}

/// <summary>How a layer is bound to the bones.</summary>
public sealed class RigSkinSpec
{
    public string Name;
    /// <summary>Bones of the chain, root first. Joints has one more entry: the start of every bone and the end of the last.</summary>
    public int[] Bones;
    public Vector2[] Joints;
    /// <summary>Bone that carries the root of the chain (-1: none).</summary>
    public int Parent = -1;
    /// <summary>true: the part is fixed to the parent at the first joint (limb tops, ear, tail root); false: both bend there.</summary>
    public bool Pinned;
    public float Radius;
}

/// <summary>The bones of the cat, built from the joints of the art.</summary>
public sealed class RigSkeleton
{
    public const int Rump = 0, Chest = 1, Neck = 2, Head = 3, FarEar = 4, FirstLeg = 5;
    public const int NearHind = 0, NearFront = 1, FarHind = 2, FarFront = 3;

    public RigBone[] Bones;
    public readonly RigLegDef[] Legs = new RigLegDef[4];
    public int TailFirst, TailCount;
    /// <summary>Rest center of the body (between the rump and chest bones).</summary>
    public Vector2 Anchor, RestRump, RestChest, RestNeck, RestHeadPivot, RestEarBase;
    public float GroundY;

    public static int LegBone(int leg, int part) => FirstLeg + leg * 3 + part;

    public static RigSkeleton Build(RigData data, RigProtoSettings cfg)
    {
        var s = new RigSkeleton { GroundY = data.FeetLine };
        int tailCount = Math.Max(3, cfg.TailBones);
        s.TailFirst = FirstLeg + 12;
        s.TailCount = tailCount;
        s.Bones = new RigBone[s.TailFirst + tailCount];

        s.RestRump = (data.J("nearHip") + data.J("farHip")) * 0.5f;
        s.RestChest = (data.J("nearShoulder") + data.J("farShoulder")) * 0.5f;
        s.Anchor = (s.RestRump + s.RestChest) * 0.5f;
        s.RestNeck = data.J("neck");
        s.RestHeadPivot = data.J("headPivot");
        s.RestEarBase = data.J("earBase");

        s.Bones[Rump] = new RigBone { Name = "rump", RestPos = s.RestRump, Length = s.Anchor.DistanceTo(s.RestRump) };
        s.Bones[Chest] = new RigBone { Name = "chest", RestPos = s.RestChest, Length = s.Anchor.DistanceTo(s.RestChest) };
        s.Bones[Neck] = new RigBone { Name = "neck", RestPos = s.RestNeck, Length = s.RestNeck.DistanceTo(s.RestHeadPivot) };
        s.Bones[Head] = new RigBone { Name = "head", RestPos = s.RestHeadPivot, Length = 160f };
        s.Bones[FarEar] = new RigBone { Name = "farEar", RestPos = s.RestEarBase, RestAngle = -Mathf.Pi * 0.5f, Length = 110f };

        string[] sides = { "near", "near", "far", "far" };
        bool[] fronts = { false, true, false, true };
        string[] names = { "nearHind", "nearFront", "farHind", "farFront" };
        for (int leg = 0; leg < 4; leg++)
        {
            string side = sides[leg];
            bool front = fronts[leg];
            var def = new RigLegDef
            {
                Name = names[leg],
                Front = front,
                Parent = front ? Chest : Rump,
                Upper = LegBone(leg, 0),
                Lower = LegBone(leg, 1),
                Paw = LegBone(leg, 2),
                J0 = data.J(side + (front ? "Shoulder" : "Hip")),
                J1 = data.J(side + (front ? "Elbow" : "Knee")),
                J2 = data.J(side + (front ? "Wrist" : "Hock")),
                Toe = data.J(side + (front ? "FrontToe" : "HindToe")),
                BendSign = front ? 1f : -1f,
                Curl = (float)(front ? cfg.PawCurlFront : cfg.PawCurlHind),
            };
            def.L1 = def.J0.DistanceTo(def.J1);
            def.L2 = def.J1.DistanceTo(def.J2);
            Vector2 paw = def.Toe - def.J2;
            def.PawLength = paw.Length();
            def.PawAngle = RigMath.AngleOf(paw);
            def.RestReach = def.J0.DistanceTo(def.J2);
            s.Legs[leg] = def;

            s.Bones[def.Upper] = new RigBone { Name = names[leg] + "Upper", RestPos = def.J0, RestAngle = RigMath.AngleOf(def.J1 - def.J0), Length = def.L1 };
            s.Bones[def.Lower] = new RigBone { Name = names[leg] + "Lower", RestPos = def.J1, RestAngle = RigMath.AngleOf(def.J2 - def.J1), Length = def.L2 };
            s.Bones[def.Paw] = new RigBone { Name = names[leg] + "Paw", RestPos = def.J2, RestAngle = def.PawAngle, Length = def.PawLength };
        }

        Vector2[] tail = data.TailPoints(tailCount);
        for (int i = 0; i < tailCount; i++)
        {
            s.Bones[s.TailFirst + i] = new RigBone
            {
                Name = "tail" + i,
                RestPos = tail[i],
                RestAngle = RigMath.AngleOf(tail[i + 1] - tail[i]),
                Length = tail[i].DistanceTo(tail[i + 1]),
            };
        }
        s.TailPoints = tail;

        foreach (RigBone bone in s.Bones) bone.ResetPose();
        return s;
    }

    /// <summary>Points of the tail chain (tailCount + 1), root to tip.</summary>
    public Vector2[] TailPoints;

    /// <summary>How every layer is bound to the bones.</summary>
    public Dictionary<string, RigSkinSpec> BuildSpecs(RigData data, RigProtoSettings cfg)
    {
        float falloff = (float)cfg.FalloffPx;
        var specs = new Dictionary<string, RigSkinSpec>();

        void Limb(string prefix, int leg)
        {
            RigLegDef d = Legs[leg];
            string upperName = prefix + (d.Front ? "_front_upper" : "_hind_thigh");
            string lowerName = prefix + (d.Front ? "_front_lower" : "_hind_foot");
            specs[upperName] = new RigSkinSpec
            {
                Name = upperName,
                Bones = new[] { d.Upper, d.Lower, d.Paw },
                Joints = new[] { d.J0, d.J1, d.J2, d.Toe },
                Parent = d.Parent,
                Pinned = true,
                Radius = falloff,
            };
            specs[lowerName] = d.Front
                ? new RigSkinSpec
                {
                    Name = lowerName,
                    Bones = new[] { d.Lower, d.Paw },
                    Joints = new[] { d.J1, d.J2, d.Toe },
                    Parent = d.Upper,
                    Radius = falloff,
                }
                : new RigSkinSpec
                {
                    Name = lowerName,
                    Bones = new[] { d.Paw },
                    Joints = new[] { d.J2, d.Toe },
                    Parent = d.Lower,
                    Radius = falloff,
                };
        }

        Limb("far", FarHind);
        Limb("far", FarFront);
        Limb("near", NearHind);
        Limb("near", NearFront);

        var tailBones = new int[TailCount];
        for (int i = 0; i < TailCount; i++) tailBones[i] = TailFirst + i;
        specs["tail"] = new RigSkinSpec { Name = "tail", Bones = tailBones, Joints = TailPoints, Parent = Rump, Pinned = true, Radius = falloff };
        specs["body"] = new RigSkinSpec
        {
            Name = "body",
            Bones = new[] { Rump, Chest },
            Joints = new[] { RestRump, Anchor, RestChest },
            Radius = (float)cfg.BodyBlendPx,
        };
        specs["far_ear"] = new RigSkinSpec
        {
            Name = "far_ear",
            Bones = new[] { FarEar },
            Joints = new[] { RestEarBase, RestEarBase + new Vector2(0, -120)},
            Parent = Head,
            Pinned = true,
            Radius = falloff,
        };
        specs["head"] = new RigSkinSpec
        {
            Name = "head",
            Bones = new[] { Neck, Head },
            Joints = new[] { RestNeck, RestHeadPivot, RestHeadPivot + new Vector2(120, 0) },
            Parent = Chest,
            Pinned = true,
            Radius = falloff * 1.2f,
        };
        specs["eye_closed"] = new RigSkinSpec
        {
            Name = "eye_closed",
            Bones = new[] { Head },
            Joints = new[] { RestHeadPivot, RestHeadPivot + new Vector2(120, 0) },
            Radius = falloff,
        };
        return specs;
    }
}
