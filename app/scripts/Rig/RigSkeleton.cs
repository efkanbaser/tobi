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
    /// <summary>How long the bone looks: shorter while it points toward the viewer (the tail) or away from him (a tucked paw).</summary>
    public float Size = 1f;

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

    public Vector2 End => Pos + new Vector2(Cos, Sin) * (Length * Size);
}

/// <summary>A leg: four bones (upper, lower, paw from ankle to ball, toes) and what the IK needs to know about them.</summary>
public sealed class RigLegDef
{
    public string Name;
    public bool Front;
    /// <summary>Bone that carries the top of the leg (rump or chest).</summary>
    public int Parent;
    public int Upper, Lower, Paw, Toes;
    /// <summary>Joints in the art: shoulder / hip, elbow / knee, wrist / hock, ball of the paw, tip of the toes.</summary>
    public Vector2 J0, J1, J2, Ball, Toe;
    public float L1, L2, PawLength, PawAngle, ToeLength, ToeAngle;
    /// <summary>+1: the middle joint bends backward (front elbow), -1: forward (hind knee).</summary>
    public float BendSign;
    /// <summary>The top of the leg is used here instead of at J0 (the art shows the far legs too far back).</summary>
    public float TopX;
    /// <summary>Where the ball and the tip of the paw are while he stands.</summary>
    public float StandBallX;
    public Vector2 StandToe;
}

/// <summary>How a layer is bound to the bones.</summary>
public sealed class RigSkinSpec
{
    public string Name;
    /// <summary>Bones of the chain, root first. Joints has one more entry: the start of every bone and the end of the last.</summary>
    public int[] Bones;
    public Vector2[] Joints;
    /// <summary>Half length of the soft bend at every inner joint (Bones.Length - 1 entries).</summary>
    public float[] Bends;
    /// <summary>Bone that carries the root of the chain (-1: none).</summary>
    public int Parent = -1;
    /// <summary>With a parent: true = it alone carries everything above FixedFrom and nothing below FixedTo (canvas y; limbs);
    /// false = the parent fades out along the first bone, over ParentBend.</summary>
    public bool ByHeight;
    public float FixedFrom, FixedTo, ParentBend;
    /// <summary>Position along the chain in bones (0 = root) of a canvas point, for a chain that curls (the tail). Null: joints are used.</summary>
    public Func<Vector2, float> Along;
    /// <summary>A bone that takes over the middle of the layer, most at the belly (-1: none), and half the length it reaches.</summary>
    public int Soft = -1;
    public float SoftHalf;
    /// <summary>Places where another bone takes over a part of what From carries (the throat, the root of the tail).</summary>
    public RigPull[] Pulls = Array.Empty<RigPull>();
    /// <summary>With Along: how wide the chain is at its root (1 = as painted), and over how many bones it reaches its full width.</summary>
    public float RootWidth = 1f, RootReach = 1f;
}

/// <summary>Around At (reach X and Y) the bone To gets up to Share of the weight of the bone From.</summary>
public sealed class RigPull
{
    public int From, To;
    public Vector2 At, Reach;
    public float Share;
}

/// <summary>The bones of the cat, built from the joints of the art.</summary>
public sealed class RigSkeleton
{
    public const int Rump = 0, Chest = 1, Neck = 2, Head = 3, FarEar = 4, FirstLeg = 5;
    public const int NearHind = 0, NearFront = 1, FarHind = 2, FarFront = 3;

    public RigBone[] Bones;
    public readonly RigLegDef[] Legs = new RigLegDef[4];
    public int TailFirst, TailCount;
    /// <summary>Where the tip of the tail is now.</summary>
    /// <summary>How thick the tail is compared with the drawing.</summary>
    public float TailThick = 1f;
    public Vector2 TailEnd;
    /// <summary>The soft middle of the body, between rump and chest.</summary>
    public int Middle;
    /// <summary>The throat and the front of the chest: they give way when the head goes down.</summary>
    public int Bib;
    public int Tongue;
    /// <summary>Rest center of the body (between the rump and chest bones).</summary>
    public Vector2 Anchor, RestRump, RestChest, RestNeck, RestHeadPivot, RestEarBase;
    public float GroundY;

    /// <summary>The angle of a piece of the tail, counted through: 0 is forward along the ground, half a turn is straight back,
    /// a full turn is up and forward over the back.</summary>
    public static float Through(float angle) => angle < Mathf.Pi * 0.6f ? angle + Mathf.Tau : angle;

    public static int LegBone(int leg, int part) => FirstLeg + leg * 4 + part;

    public static RigSkeleton Build(RigData data, RigProtoSettings cfg)
    {
        var s = new RigSkeleton { GroundY = data.FeetLine };
        int tailCount = Math.Max(3, cfg.TailBones);
        s.TailFirst = FirstLeg + 16;
        s.TailCount = tailCount;
        s.Middle = s.TailFirst + tailCount;
        s.Bib = s.Middle + 1;
        s.Tongue = s.Bib + 1;
        s.Bones = new RigBone[s.Tongue + 1];
        s.Bones[s.Tongue] = new RigBone { Name = "tongue", RestPos = data.Mouth + new Vector2((float)cfg.TongueX, (float)cfg.TongueY), RestAngle = (float)(cfg.TongueDeg * Math.PI / 180.0), Length = 40f };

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
                Toes = LegBone(leg, 3),
                J0 = data.J(side + (front ? "Shoulder" : "Hip")),
                J1 = data.J(side + (front ? "Elbow" : "Knee")),
                J2 = data.J(side + (front ? "Wrist" : "Hock")),
                Ball = data.J(side + (front ? "FrontBall" : "HindBall")),
                Toe = data.J(side + (front ? "FrontToe" : "HindToe")),
                BendSign = front ? 1f : -1f,
            };
            def.L1 = def.J0.DistanceTo(def.J1);
            def.L2 = def.J1.DistanceTo(def.J2);
            def.PawLength = def.J2.DistanceTo(def.Ball);
            def.PawAngle = RigMath.AngleOf(def.Ball - def.J2);
            def.ToeLength = def.Ball.DistanceTo(def.Toe);
            def.ToeAngle = RigMath.AngleOf(def.Toe - def.Ball);
            def.TopX = def.J0.X + Entry(cfg.TopShift, leg);
            def.StandBallX = def.TopX + Entry(cfg.StandX, leg);
            def.StandToe = def.Toe + new Vector2(def.StandBallX - def.Ball.X, 0);
            s.Legs[leg] = def;

            s.Bones[def.Upper] = new RigBone { Name = names[leg] + "Upper", RestPos = def.J0, RestAngle = RigMath.AngleOf(def.J1 - def.J0), Length = def.L1 };
            s.Bones[def.Lower] = new RigBone { Name = names[leg] + "Lower", RestPos = def.J1, RestAngle = RigMath.AngleOf(def.J2 - def.J1), Length = def.L2 };
            s.Bones[def.Paw] = new RigBone { Name = names[leg] + "Paw", RestPos = def.J2, RestAngle = def.PawAngle, Length = def.PawLength };
            s.Bones[def.Toes] = new RigBone { Name = names[leg] + "Toes", RestPos = def.Ball, RestAngle = def.ToeAngle, Length = def.ToeLength };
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
        s.Bones[s.Middle] = new RigBone { Name = "middle", RestPos = s.Anchor, Length = 60f };
        s.Bones[s.Bib] = new RigBone { Name = "bib", RestPos = s.RestNeck + new Vector2((float)cfg.BibX, (float)cfg.BibY), Length = 40f };

        foreach (RigBone bone in s.Bones) bone.ResetPose();
        return s;
    }

    static float Entry(double[] list, int index) => list != null && list.Length > index ? (float)list[index] : 0f;

    /// <summary>Points of the tail chain (tailCount + 1), root to tip.</summary>
    public Vector2[] TailPoints;

    /// <summary>How every layer is bound to the bones.</summary>
    public Dictionary<string, RigSkinSpec> BuildSpecs(RigData data, RigProtoSettings cfg)
    {
        var specs = new Dictionary<string, RigSkinSpec>();
        var bib = new RigPull
        {
            From = Chest, To = Bib, At = Bones[Bib].RestPos, Reach = new Vector2((float)cfg.BibReachX, (float)cfg.BibReachY), Share = 1f,
        };
        // The fur of the rump goes along with the tail, so the tail grows out of him.
        var dock = new RigPull
        {
            From = Rump, To = TailFirst, At = TailPoints[0], Reach = new Vector2((float)cfg.DockReachPx, (float)cfg.DockReachPx), Share = (float)cfg.DockShare,
        };

        // Both layers of a leg are bound in the same way, so they never slide over each other. Only the upper one ends at the ankle:
        // it stays straight behind the paw and fills the crease when the paw folds.
        void Limb(string prefix, int leg)
        {
            RigLegDef d = Legs[leg];
            var bends = new float[3];
            for (int i = 0; i < 3; i++) bends[i] = Entry(cfg.LimbBendPx, i);
            foreach (string part in d.Front ? new[] { "_front_upper", "_front_lower" } : new[] { "_hind_thigh", "_hind_foot" })
            {
                bool whole = part.EndsWith("lower") || part.EndsWith("foot");
                specs[prefix + part] = new RigSkinSpec
                {
                    Name = prefix + part,
                    Bones = whole ? new[] { d.Upper, d.Lower, d.Paw, d.Toes } : new[] { d.Upper, d.Lower },
                    Joints = whole ? new[] { d.J0, d.J1, d.J2, d.Ball, d.Toe } : new[] { d.J0, d.J1, d.J2 },
                    Bends = bends,
                    Parent = d.Parent,
                    ByHeight = true,
                    FixedFrom = d.J0.Y - (float)cfg.LimbTopFrom,
                    FixedTo = d.J0.Y + (float)cfg.LimbTopTo,
                    Pulls = d.Front ? new[] { bib } : Array.Empty<RigPull>(),
                };
            }
        }

        Limb("far", FarHind);
        Limb("far", FarFront);
        Limb("near", NearHind);
        Limb("near", NearFront);

        var tailBones = new int[TailCount];
        for (int i = 0; i < TailCount; i++) tailBones[i] = TailFirst + i;
        specs["tail"] = new RigSkinSpec
        {
            Name = "tail", Bones = tailBones, Joints = TailPoints, Parent = Rump, Along = data.TailAlong(TailCount),
            RootWidth = (float)cfg.TailRootWidth, RootReach = (float)cfg.TailRootReach,
        };
        specs["body"] = new RigSkinSpec
        {
            Name = "body",
            Bones = new[] { Rump, Chest },
            Joints = new[] { RestRump, Anchor, RestChest },
            Bends = new[] { (float)cfg.BodyBlendPx },
            Pulls = new[] { bib, dock },
            Soft = Middle,
            SoftHalf = (RestChest.X - RestRump.X) * 0.5f,
        };
        specs["far_ear"] = new RigSkinSpec
        {
            Name = "far_ear",
            Bones = new[] { FarEar },
            Joints = new[] { RestEarBase, RestEarBase + new Vector2(0, -120) },
            Parent = Head,
            ParentBend = 50f,
        };
        specs["head"] = new RigSkinSpec
        {
            Name = "head",
            Bones = new[] { Neck, Head },
            Joints = new[] { RestNeck, RestHeadPivot, RestHeadPivot + new Vector2(120, 0) },
            Pulls = new[] { bib },
            Bends = new[] { (float)cfg.HeadBendPx },
            Parent = Chest,
            ParentBend = (float)cfg.HeadBendPx,
        };
        specs["neck"] = new RigSkinSpec
        {
            Name = "neck", Bones = specs["head"].Bones, Joints = specs["head"].Joints, Pulls = specs["head"].Pulls, Bends = specs["head"].Bends,
            Parent = Chest, ParentBend = specs["head"].ParentBend,
        };
        specs["neck_back"] = new RigSkinSpec
        {
            Name = "neck_back", Bones = specs["head"].Bones, Joints = specs["head"].Joints, Pulls = specs["head"].Pulls, Bends = specs["head"].Bends,
            Parent = Chest, ParentBend = specs["head"].ParentBend,
        };
        specs["tongue"] = new RigSkinSpec
        {
            Name = "tongue", Bones = new[] { Tongue }, Joints = new[] { Bones[Tongue].RestPos, Bones[Tongue].RestPos + new Vector2(20, 30) },
        };
        specs["eye_closed"] = new RigSkinSpec
        {
            Name = "eye_closed",
            Bones = new[] { Head },
            Joints = new[] { RestHeadPivot, RestHeadPivot + new Vector2(120, 0) },
        };
        return specs;
    }
}
