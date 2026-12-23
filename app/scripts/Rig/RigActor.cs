using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// One rig cat of the app: the walker, its skinned meshes and where they are on screen. Coordinates of Local() and of the
/// meshes are screen pixels relative to the ground point of Tobi.
/// </summary>
public sealed class RigActor
{
    readonly RigData data;
    readonly RigSettings cfg;
    readonly List<RigSkinnedLayer> layers = new();
    readonly RigSkinnedLayer eyeClosed, tailFront, neckFront, neckBack, tongue;
    // Looking back over his shoulder shows more of the neck: that is a drawing of its own.
    RigSkinnedLayer neck => Head is { Over: true } ? neckBack : neckFront;
    readonly List<RigSkinnedLayer> ordered = new();
    Vector2 offset, scale = Vector2.One;

    public readonly RigCat Cat;
    /// <summary>The head turned toward the viewer (null: there is no art for it).</summary>
    public readonly RigTurnedHead Head;
    public bool EyesShut;
    /// <summary>1: a turned head lies on the neck; 0: the neck is hidden behind it (asleep, with the head down on his paws).</summary>
    public float NeckShown = 1f;
    public readonly RigHang Hang = new();
    /// <summary>On a wall: the finished picture is turned around his ground point (1 = a quarter turn, his nose up) and that point put there.</summary>
    public float WallTurn;
    public Vector2 WallAt;
    float hangTurn;
    Vector2 hangFrom, hangTo;
    readonly HashSet<Vector2[]> turnedPoints = new();

    public RigActor(RigData rigData, RigProtoSettings tuning, RigSettings settings)
    {
        data = rigData;
        cfg = settings;
        RigSkeleton skeleton = RigSkeleton.Build(data, tuning);
        Cat = new RigCat(skeleton, tuning);
        Dictionary<string, RigSkinSpec> specs = skeleton.BuildSpecs(data, tuning);
        foreach (string name in data.Order)
        {
            RigSkinnedLayer layer = RigSkinnedLayer.Build(data.Layers[name], specs[name], skeleton.Bones, tuning);
            if (name == "eye_closed") eyeClosed = layer;
            else layers.Add(layer);
            if (name == "tail") tailFront = layer.FrontPart((float)settings.TailFrontFrom, (float)settings.TailFrontTo);
        }
        if (data.Layers.ContainsKey("tongue")) tongue = RigSkinnedLayer.Build(data.Layers["tongue"], specs["tongue"], skeleton.Bones, tuning);
        if (data.KeyboardJson != null) Typing = new RigTyping(data.KeyboardJson, data.Layers[RigData.Board], data.Layers[RigData.BoardDown], settings.Type);
        if (!data.HasTurnedHeads || !settings.Head.Enabled) return;
        if (data.FrontJson != null) Front = new RigFront(data.FrontJson, name => data.Layers[name], settings.Front);
        neckFront = RigSkinnedLayer.Build(data.Layers["neck"], specs["neck"], skeleton.Bones, tuning);
        neckBack = RigSkinnedLayer.Build(data.Layers["neck_back"], specs["neck_back"], skeleton.Bones, tuning);
        Head = new RigTurnedHead(data, settings.Head);
    }

    /// <summary>Tobi from the front, at the keyboard; null without its pictures.</summary>
    public RigFront Front { get; private set; }

    /// <summary>He is turned toward you as a whole, or on the way.</summary>
    public bool FrontOn => Front is { On: true };
    public bool FrontMoving => Front is { Moving: true };
    public bool FrontThere => Front is { There: true };

    /// <summary>He turns to you (or back) for the keyboard: the rig begins, the drawings go on.</summary>
    public void StepFront(double dt, bool wanted)
    {
        if (Front == null || !wanted && !Front.On) return;
        if (!Front.On) turnHeadFrom = Head.Turn;
        Front.Step(dt, wanted, Head.Turn, Typing);
        if (!Front.On && !wanted)
        {
            EndTurn();
            return;
        }
        if (!Front.On)
        {
            Head.TurnGoal = Front.HeadTurn;
            return;
        }
        Head.Force(Front.HeadTurn);
        Head.Forced = true;
    }

    /// <summary>The keyboard in front of him and his paws on it; null without its pictures.</summary>
    public RigTyping Typing { get; private set; }

    /// <summary>Uploads the pictures of all layers, once (needs the running engine).</summary>
    public void CreateTextures()
    {
        foreach (RigSkinnedLayer layer in layers) layer.CreateTexture();
        eyeClosed.CreateTexture();
        tailFront.CreateTexture();
        neckFront?.CreateTexture();
        neckBack?.CreateTexture();
        tongue?.CreateTexture();
        Typing?.CreateTextures();
        Front?.CreateTextures();
        Head?.CreateTextures();
    }

    /// <summary>Advances the cat by dt seconds. The pose follows the target with the time constant blendSec (0 = at once).</summary>
    public void Advance(double dt, double speedSizes, int gait, RigPose target, double blendSec)
    {
        float k = blendSec <= 0.0 ? 1f : (float)(1.0 - Math.Exp(-dt / blendSec));
        Cat.Pose = RigPose.Lerp(Cat.Pose, target, k);
        Cat.ForceGait = gait;
        Cat.Plants.Clear();
        Cat.HeadTurned = Head == null ? 0f : RigMath.Smooth01(Head.Turn);
        Cat.Update(dt, speedSizes);
        if (Head == null) return;
        if (EyesShut || Cat.Blinking) Head.LidsGoal = 1f;
        Head.Advance(dt);
        Cat.EarBack = Head.EarFar;
    }

    /// <summary>The keyboard and his paws on it, for this step (call before Advance).</summary>
    public void Type(ref RigPose pose, double dt, int size, bool mirrored)
    {
        if (Typing == null) return;
        Typing.Step(dt);
        Typing.Place(size, mirrored);
        if (!FrontOn) Typing.Apply(ref pose, Cat.Skeleton, mirrored, size, ToCanvas);
    }

    /// <summary>He looks up (-) or down, radians: from the side with neck and head; the more the head is turned toward the viewer,
    /// the less the neck takes part.</summary>
    public void Look(ref RigPose pose, float pitch)
    {
        float turned = Head == null ? 0f : RigMath.Smooth01(Head.Turn * 2f);
        float neckShare = 0.55f * (1f - (float)cfg.Head.NeckStays * turned), headShare = 0.45f * (1f - turned);
        // Over the shoulder: a neck that is stretched up leaves its place at the chest open, so it comes down for it.
        float back = Head == null ? 0f : RigMath.Smooth01((Head.Turn - 1f) * 2f);
        pose.Neck = Mathf.Lerp(pose.Neck, Math.Max(pose.Neck, 0.035f), back);
        pose.Neck += pitch * neckShare;
        pose.Head += pitch * headShare;
        if (Head != null) Head.PitchGoal = pitch * (1f - neckShare - headShare);
    }

    // ---------------------------------------------------------------- turning around

    float yaw;                 // how far he is turned toward the viewer: 0 side view, half pi from the front
    bool turnSwapped;
    float turnHeadFrom;

    string turnHow;            // the drawings of this turn ("stand", "sit"), or null: the rig turns by itself
    double turnU, turnMs;
    bool turnFrom;             // he faced left when he began
    RigSkinnedLayer turnPicture;

    /// <summary>He is turning around right now, as drawings.</summary>
    public bool DrawnTurn => turnHow != null;

    /// <summary>The shadow under the drawing of the turn (in 1/160 sizes): narrow from the front, longer from the side.</summary>
    public (float X, float Width) TurnShadow
    {
        get
        {
            float side = (float)Math.Abs(turnU * 2.0 - 1.0);
            return (0f, turnHow == "sit" ? 82f : Mathf.Lerp(78f, 122f, side));
        }
    }

    /// <summary>Has he drawings for turning around like this?</summary>
    public bool TurnDrawn(string how) => Front != null && Front.Turns(how);

    /// <summary>He starts to turn around. how: "stand", "sit", or null for every other posture.</summary>
    public void BeginTurn(string how = null, double ms = 1, bool mirrored = false)
    {
        turnHow = TurnDrawn(how) ? how : null;
        turnMs = ms;
        turnFrom = mirrored;
        turnU = 0;
        turnSwapped = false;
        turnHeadFrom = Head?.Turn ?? 0f;
    }

    /// <summary>
    /// The turn at this moment (u from 0 to 1): the head goes first, the body follows, past the front view, and the paws step around.
    /// Returns true from the middle on: he has to be drawn facing the other way.
    /// </summary>
    public bool StepTurn(double u)
    {
        turnU = u;
        if (turnHow != null)
        {
            // The drawings turn; the rig waits behind them, and looks the other way from the middle on.
            bool over = u >= 0.5;
            if (over && !turnSwapped)
            {
                turnSwapped = true;
                Cat.ResetStance();
                Head?.Mirror();
            }
            Head?.Force(0.5f);
            if (Head != null) Head.Forced = true;
            return over;
        }
        // Soft at both ends, but not much faster in the middle: that is where one sees whether it is a real turn.
        static float Ease(double x)
        {
            float a = Mathf.Clamp((float)x, 0f, 1f);
            return Mathf.Lerp(RigMath.Smooth01(a), a, 0.4f);
        }
        float body = Mathf.Pi * Ease((u - 0.08) / 0.9), head = Mathf.Pi * Ease(u / 0.8);
        bool other = body >= Mathf.Pi * 0.5f;
        yaw = other ? Mathf.Pi - body : body;
        if (other && !turnSwapped)
        {
            turnSwapped = true;
            Cat.ResetStance();
            Head?.Mirror();
        }
        Cat.TurnU = (float)u;
        Cat.TurnSwapped = other;
        Cat.TurnStepPx = (float)cfg.TurnStepPx;
        if (Head != null)
        {
            float at = head / (Mathf.Pi * 0.5f);
            at = Math.Max(at, turnHeadFrom * (1f - RigMath.Smooth01((float)u * 3f)));
            Head.Force(other ? 2f - at : at);
            Head.Forced = true;
        }
        return other;
    }

    public void EndTurn()
    {
        yaw = 0f;
        turnHow = null;
        turnPicture = null;
        Cat.TurnU = -1f;
        if (Head != null) Head.Forced = false;
    }

    /// <summary>Puts the cat on screen (size, direction, sub-pixel part of the ground x) and skins it.</summary>
    public void Place(int size, bool mirrored, float subX)
    {
        float k = (float)(size * cfg.CanvasToSize);
        float dir = mirrored ? -1f : 1f;
        RigSkeleton skeleton = Cat.Skeleton;
        float middle = skeleton.Anchor.X, along = Mathf.Cos(yaw), across = Mathf.Sin(yaw);
        float baseX = dir * along * (float)(cfg.OffsetForward * size) + subX, baseY = -(float)(cfg.GroundLift * size / 160.0) - k * skeleton.GroundY;

        // Every part turns around the middle of the body at its own distance from the viewer: "root" goes along with the turn, the
        // part itself gets as narrow as it is seen from the front.
        float Width(double front) => Mathf.Sqrt(along * along + (float)(front * front) * across * across);
        void Turned(float root, float follow, float shift, float own, out Vector2 at, out Vector2 by)
        {
            by = new Vector2(dir * k * own, k);
            at = new Vector2(baseX + dir * k * ((root - middle) * follow + shift - root * own), baseY);
        }

        float body = Width(cfg.FrontBody), leg = Width(cfg.FrontLeg);
        Turned(middle, 1f, 0f, body, out offset, out scale);
        float side = 1f;
        if (Head != null)
        {
            RigBone bone = skeleton.Bones[RigSkeleton.Head];
            float nearer = 1f + (float)cfg.FrontNearer * across;
            Vector2 Map(Vector2 p) => new(baseX + dir * k * (p.X - middle) * along, baseY + k * p.Y);
            Head.Place(bone, Cat.Pose.Neck + Cat.Pose.Head, Cat.EarTwitch, Map, new Vector2(dir * k, k) * nearer);
            side = Head.SideAlpha;
            if (side < 1f)
            {
                neck.SetAlpha(NeckShown);
                neck.Skin(skeleton, offset, scale);
            }
        }
        // The head in profile keeps its width: it is already turned further than the body.
        Turned(skeleton.Bones[RigSkeleton.Head].Pos.X, body, 0f, Width(cfg.FrontHead), out Vector2 headAt, out Vector2 headBy);
        foreach (RigSkinnedLayer layer in layers)
        {
            if (layer.Name is "head" or "far_ear") layer.SetAlpha(side);
            if (layer.Name.EndsWith("_front_lower")) layer.PawUnder(Cat.Pose.TuckFront > 0.3f);
            Vector2 at = offset, by = scale;
            if (across > 0.001f)
            {
                int limb = Limb(layer.Name);
                if (limb >= 0)
                {
                    float apart = (limb < RigSkeleton.FarHind ? -1f : 1f) * (float)cfg.FrontApart * (skeleton.Legs[limb].Front ? 1f : 0.85f) * across;
                    Turned(skeleton.Bones[skeleton.Legs[limb].Upper].Pos.X, along, apart, leg, out at, out by);
                }
                else if (layer.Name is "head" or "far_ear")
                {
                    at = headAt;
                    by = headBy;
                }
                else if (layer.Name == "tail") Turned(skeleton.Bones[skeleton.TailFirst].Pos.X, body, 0f, body, out at, out by);
            }
            layer.Skin(skeleton, at, by);
        }
        eyeClosed.SetAlpha(EyesShut || Cat.Blinking ? side : 0f);
        eyeClosed.Skin(skeleton, headAt, headBy);
        tongue?.SetAlpha(RigMath.Smooth01(Cat.Tongue * 3f) * side);
        tongue?.Skin(skeleton, headAt, headBy);
        tailFront.SetAlpha(RigMath.Smooth01(Cat.Pose.TailFront * 2f - 0.7f));
        PlaceHang();
        Front?.Place(size, mirrored, (float)(cfg.GroundLift * size / 160.0), Typing);
        turnPicture = turnHow == null ? null : Front.PlaceTurn(turnHow, turnU, turnMs, size, turnFrom, (float)(cfg.GroundLift * size / 160.0), subX);
    }

    // Turns the finished picture around the point he is held by, and puts that point into the hand.
    void PlaceHang()
    {
        hangTurn = 0f;
        hangFrom = hangTo = Vector2.Zero;
        if (WallTurn > 0f || WallAt != Vector2.Zero)
        {
            hangTo = WallAt;
            hangTurn = -Mathf.Pi * 0.5f * WallTurn * Mathf.Sign(scale.X);
            TurnAll();
            return;
        }
        if (Hang.Grip == RigGrip.None || Hang.Weight <= 0f) return;
        RigBone[] bones = Cat.Skeleton.Bones;
        hangFrom = Hang.Grip == RigGrip.Body ? Hang.To : offset + scale * Hang.Point(Cat);
        Hang.Aim(hangFrom, offset + scale * ((bones[RigSkeleton.Rump].Pos + bones[RigSkeleton.Chest].Pos) * 0.5f));
        hangTo = hangFrom.Lerp(Hang.To + Hang.Slip, Hang.Weight);
        hangTurn = Hang.Angle * Hang.Weight;
        TurnAll();
    }

    // Every layer once around hangFrom.
    void TurnAll()
    {
        turnedPoints.Clear();
        foreach (RigSkinnedLayer layer in layers) Turn(layer);
        Turn(eyeClosed);
        Turn(tailFront);
        Turn(tongue);
        if (Head == null) return;
        if (Head.SideAlpha < 1f) Turn(neck);
        foreach (RigSkinnedLayer layer in Head.Shown) Turn(layer);

        void Turn(RigSkinnedLayer layer)
        {
            // Two layers may share their points (the end of the tail).
            if (layer == null || !turnedPoints.Add(layer.Screen)) return;
            Vector2[] points = layer.Screen;
            float cos = Mathf.Cos(hangTurn), sin = Mathf.Sin(hangTurn);
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 p = points[i] - hangFrom;
                points[i] = new Vector2(hangTo.X + cos * p.X - sin * p.Y, hangTo.Y + sin * p.X + cos * p.Y);
            }
        }
    }

    bool frontNested;

    const double FrontOrderFrom = 0.85;

    static int Limb(string layer) => layer switch
    {
        "near_hind_thigh" or "near_hind_foot" => RigSkeleton.NearHind,
        "near_front_upper" or "near_front_lower" => RigSkeleton.NearFront,
        "far_hind_thigh" or "far_hind_foot" => RigSkeleton.FarHind,
        "far_front_upper" or "far_front_lower" => RigSkeleton.FarFront,
        _ => -1,
    };

    /// <summary>For a renderer without the engine.</summary>
    public IReadOnlyList<RigSkinnedLayer> DebugLayers => layers;
    public RigSkinnedLayer DebugEyeClosed => eyeClosed;

    public Vector2 Local(Vector2 canvas) => hangTo + RigMath.Rotate(offset + scale * canvas - hangFrom, hangTurn);

    /// <summary>The point of the art that is at this place (the other way round).</summary>
    public Vector2 ToCanvas(Vector2 local) => (hangFrom + RigMath.Rotate(local - hangTo, -hangTurn) - offset) / scale;

    /// <summary>The mouth, moved with the head.</summary>
    public Vector2 Mouth => Local(Cat.Skeleton.Bones[RigSkeleton.Head].Carry(data.Mouth));

    /// <summary>A point just above the head, between the ears.</summary>
    public Vector2 HeadTop => Front is { Body.Count: > 0 } ? Front.HeadTop : Local(Cat.Skeleton.Bones[RigSkeleton.Head].Carry(Cat.Skeleton.RestHeadPivot + new Vector2(70, -170)));

    public Vector2 Toe(int leg) => Local(Cat.Legs[leg].Toe);

    public void AddPoints(RigHull hull)
    {
        Typing?.AddPoints(hull);
        if (turnPicture != null)
        {
            foreach (Vector2 point in turnPicture.Screen) hull.Add(point);
            return;
        }
        if (FrontThere)
        {
            Front.AddPoints(hull);
            return;
        }
        foreach (RigSkinnedLayer layer in layers)
        {
            if (layer.Alpha < 0.004f) continue;
            foreach (Vector2 point in layer.Screen) hull.Add(point);
        }
        Head?.AddPoints(hull);
    }

    /// <summary>The visible layers back to front in the current pose: the slapping paw goes over the head; a tail that is laid
    /// around him starts behind him and its end is drawn again in front of him; tucked legs are left out.</summary>
    public List<RigSkinnedLayer> Ordered()
    {
        RigPose pose = Cat.Pose;
        ordered.Clear();
        void Give(Func<string, bool> which)
        {
            foreach (RigSkinnedLayer layer in layers)
            {
                if (which(layer.Name)) ordered.Add(layer);
            }
        }
        if (turnPicture != null)
        {
            ordered.Add(turnPicture);
            return ordered;
        }
        if (FrontOn && !frontNested && Front.Body.Count > 0)
        {
            // The drawings from the front; the rig behind them as long as the first one is not there yet.
            var behind = Array.Empty<RigSkinnedLayer>();
            if (Front.RigSeen)
            {
                frontNested = true;
                behind = System.Linq.Enumerable.ToArray(Ordered());
                frontNested = false;
            }
            ordered.Clear();
            ordered.AddRange(behind);
            ordered.AddRange(Front.Body);
            ordered.AddRange(Front.Behind);
            if (Typing != null) ordered.AddRange(Typing.Layers);
            ordered.AddRange(Front.Over);
            return ordered;
        }
        if (yaw > (float)FrontOrderFrom)
        {
            // Seen from the front: the tail and the hind legs are behind the body, both front legs before it.
            Give(name => name == "tail");
            Give(name => name.StartsWith("far_hind"));
            Give(name => name.StartsWith("near_hind"));
            Give(name => name == "body");
            Give(name => name.StartsWith("far_front"));
            Give(name => name.StartsWith("near_front"));
            if (neck != null && Head is { SideAlpha: < 1f }) ordered.Add(neck);
            Give(name => name is "far_ear" or "head");
            if (Head != null) ordered.AddRange(Head.Shown);
            if (Typing != null) ordered.AddRange(Typing.Layers);
            return ordered;
        }
        if (Typing is { Shown: > 0f })
        {
            // The keyboard lies in front of him, over his hind paws and tail; the paw he types with is on it, his head is over everything.
            bool OnKeys(string name) => name.StartsWith("near_front");
            bool OfHead(string name) => name is "far_ear" or "head";
            Give(name => !OnKeys(name) && !OfHead(name));
            if (tailFront.Alpha > 0.004f) ordered.Add(tailFront);
            ordered.AddRange(Typing.Layers);
            Give(OnKeys);
            if (neck != null && Head.SideAlpha < 1f) ordered.Add(neck);
            Give(OfHead);
            if (eyeClosed.Alpha > 0.004f) ordered.Add(eyeClosed);
            if (Head != null) ordered.AddRange(Head.Shown);
            return ordered;
        }
        bool Slapping(string name) => pose.SlapW > 0.3f && name.StartsWith("near_front");
        bool Kicking(string name) => pose.KickW > 0.25f && name.StartsWith("near_hind");
        foreach (RigSkinnedLayer layer in layers)
        {
            if (layer.Name == "head")
            {
                // The tongue comes out from behind the lips; a turned head lies on the neck.
                if (tongue != null && tongue.Alpha > 0.004f) ordered.Add(tongue);
                if (neck != null && Head.SideAlpha < 1f) ordered.Add(neck);
            }
            if (layer.Alpha > 0.004f && !Slapping(layer.Name) && !Kicking(layer.Name)) ordered.Add(layer);
            if (layer.Name == "head" && eyeClosed.Alpha > 0.004f) ordered.Add(eyeClosed);
        }
        if (Head != null) ordered.AddRange(Head.Shown);
        Give(Slapping);
        Give(Kicking);
        if (tailFront.Alpha > 0.004f) ordered.Add(tailFront);
        return ordered;
    }

    /// <summary>Draws the layers as they were placed last.</summary>
    public void Draw(Rid item)
    {
        foreach (RigSkinnedLayer layer in Ordered()) DrawLayer(item, layer);
    }

    static void DrawLayer(Rid item, RigSkinnedLayer layer)
    {
        if (layer.Indices.Length == 0) return;
        RenderingServer.CanvasItemAddTriangleArray(item, layer.Indices, layer.Screen, layer.Colors, layer.Uvs, null, null, layer.TextureRid);
    }

    /// <summary>
    /// Where the mouth and the near front toe are when he stands in this pose, facing right, as [forward, up] in sizes from
    /// the ground point. A separate walker is used, so the visible cat is not touched.
    /// </summary>
    public static void Probe(RigData data, RigProtoSettings tuning, RigSettings cfg, RigPose pose, out double[] mouth, out double[] paw)
    {
        var cat = new RigCat(RigSkeleton.Build(data, tuning), tuning) { Pose = pose };
        for (int i = 0; i < 30; i++) cat.Update(1.0 / 60.0, 0.0);
        RigSkeleton skeleton = cat.Skeleton;
        double[] Point(Vector2 canvas) => new[]
        {
            cfg.OffsetForward + (canvas.X - skeleton.Anchor.X) * cfg.CanvasToSize,
            cfg.GroundLift / 160.0 + (skeleton.GroundY - canvas.Y) * cfg.CanvasToSize,
        };
        mouth = Point(skeleton.Bones[RigSkeleton.Head].Carry(data.Mouth));
        paw = Point(cat.Legs[RigSkeleton.NearFront].Toe);
    }
}
