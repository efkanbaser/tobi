using System;
using Godot;

namespace Tobi;

/// <summary>
/// What is laid over the gait of the rig (crouch, jump, bite, slap, sitting, lying...). Distances are canvas pixels of the art
/// (x forward, y down), angles are radians (positive = clockwise: nose / head down). All zero = the plain walking and standing rig.
/// </summary>
public struct RigPose
{
    public float Drop, Pitch, Neck, Head;
    /// <summary>0..1: the legs leave the gait and go to their standing toes plus the offsets below. Air: a jump. Hold: a posture on the ground.</summary>
    public float Air, Hold;
    public float HindX, HindY, FrontX, FrontY, PawHind, PawFront;
    /// <summary>Added for the far legs, and to the toes on top of the turn of the paw.</summary>
    public float FarHindX, FarHindY, FarFrontX, FarFrontY, ToeHind, ToeFront;
    /// <summary>The far front paw turned further than the near one, radians.</summary>
    public float FarPaw;
    /// <summary>0..1: the near front paw goes to its standing toe plus SlapX / SlapY.</summary>
    public float SlapW, SlapX, SlapY, SlapPaw;
    /// <summary>0..1: the near hind paw goes up to the ear, plus KickX / KickY; the paw and the toes turned by an angle.</summary>
    public float KickW, KickX, KickY, KickPaw, KickToe;
    /// <summary>The two ends of the body by themselves: moved and turned, on top of Drop and Pitch.</summary>
    public float RumpX, RumpY, RumpA, ChestX, ChestY, ChestA;
    /// <summary>The tail: turned at its root, bent evenly over its length, bent more toward the tip; Calm 0..1 takes the waving away.</summary>
    public float TailLean, TailCurl, TailTip, TailCalm;
    /// <summary>1: the tail hangs freely (he is held), it does not lie on the ground.</summary>
    public float TailFree;
    /// <summary>1: the front / hind legs are tucked under him and not seen.</summary>
    public float TuckFront, TuckHind;
    /// <summary>Above 0.5 the tail is drawn in front of him.</summary>
    public float TailFront;

    public static RigPose Lerp(RigPose a, RigPose b, float t) => new()
    {
        Drop = Mathf.Lerp(a.Drop, b.Drop, t),
        Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
        Neck = Mathf.Lerp(a.Neck, b.Neck, t),
        Head = Mathf.Lerp(a.Head, b.Head, t),
        Air = Mathf.Lerp(a.Air, b.Air, t),
        HindX = Mathf.Lerp(a.HindX, b.HindX, t),
        HindY = Mathf.Lerp(a.HindY, b.HindY, t),
        FrontX = Mathf.Lerp(a.FrontX, b.FrontX, t),
        FrontY = Mathf.Lerp(a.FrontY, b.FrontY, t),
        PawHind = Mathf.Lerp(a.PawHind, b.PawHind, t),
        PawFront = Mathf.Lerp(a.PawFront, b.PawFront, t),
        SlapW = Mathf.Lerp(a.SlapW, b.SlapW, t),
        SlapX = Mathf.Lerp(a.SlapX, b.SlapX, t),
        SlapY = Mathf.Lerp(a.SlapY, b.SlapY, t),
        SlapPaw = Mathf.Lerp(a.SlapPaw, b.SlapPaw, t),
        KickW = Mathf.Lerp(a.KickW, b.KickW, t),
        KickX = Mathf.Lerp(a.KickX, b.KickX, t),
        KickY = Mathf.Lerp(a.KickY, b.KickY, t),
        KickPaw = Mathf.Lerp(a.KickPaw, b.KickPaw, t),
        KickToe = Mathf.Lerp(a.KickToe, b.KickToe, t),
        Hold = Mathf.Lerp(a.Hold, b.Hold, t),
        RumpX = Mathf.Lerp(a.RumpX, b.RumpX, t),
        RumpY = Mathf.Lerp(a.RumpY, b.RumpY, t),
        RumpA = Mathf.Lerp(a.RumpA, b.RumpA, t),
        ChestX = Mathf.Lerp(a.ChestX, b.ChestX, t),
        ChestY = Mathf.Lerp(a.ChestY, b.ChestY, t),
        ChestA = Mathf.Lerp(a.ChestA, b.ChestA, t),
        ToeHind = Mathf.Lerp(a.ToeHind, b.ToeHind, t),
        ToeFront = Mathf.Lerp(a.ToeFront, b.ToeFront, t),
        FarHindX = Mathf.Lerp(a.FarHindX, b.FarHindX, t),
        FarHindY = Mathf.Lerp(a.FarHindY, b.FarHindY, t),
        FarFrontX = Mathf.Lerp(a.FarFrontX, b.FarFrontX, t),
        FarFrontY = Mathf.Lerp(a.FarFrontY, b.FarFrontY, t),
        FarPaw = Mathf.Lerp(a.FarPaw, b.FarPaw, t),
        TailLean = Mathf.Lerp(a.TailLean, b.TailLean, t),
        TailCurl = Mathf.Lerp(a.TailCurl, b.TailCurl, t),
        TailTip = Mathf.Lerp(a.TailTip, b.TailTip, t),
        TailCalm = Mathf.Lerp(a.TailCalm, b.TailCalm, t),
        TuckFront = Mathf.Lerp(a.TuckFront, b.TuckFront, t),
        TuckHind = Mathf.Lerp(a.TuckHind, b.TuckHind, t),
        TailFront = Mathf.Lerp(a.TailFront, b.TailFront, t),
        TailFree = Mathf.Lerp(a.TailFree, b.TailFree, t),
    };

    /// <summary>One pose on top of another.</summary>
    public static RigPose Add(RigPose a, RigPose b) => new()
    {
        Drop = a.Drop + b.Drop,
        Pitch = a.Pitch + b.Pitch,
        Neck = a.Neck + b.Neck,
        Head = a.Head + b.Head,
        Air = Math.Max(a.Air, b.Air),
        HindX = a.HindX + b.HindX,
        HindY = a.HindY + b.HindY,
        FrontX = a.FrontX + b.FrontX,
        FrontY = a.FrontY + b.FrontY,
        PawHind = a.PawHind + b.PawHind,
        PawFront = a.PawFront + b.PawFront,
        SlapW = Math.Max(a.SlapW, b.SlapW),
        SlapX = a.SlapX + b.SlapX,
        SlapY = a.SlapY + b.SlapY,
        SlapPaw = a.SlapPaw + b.SlapPaw,
        KickW = Math.Max(a.KickW, b.KickW),
        KickX = a.KickX + b.KickX,
        KickY = a.KickY + b.KickY,
        KickPaw = a.KickPaw + b.KickPaw,
        KickToe = a.KickToe + b.KickToe,
        Hold = Math.Max(a.Hold, b.Hold),
        RumpX = a.RumpX + b.RumpX,
        RumpY = a.RumpY + b.RumpY,
        RumpA = a.RumpA + b.RumpA,
        ChestX = a.ChestX + b.ChestX,
        ChestY = a.ChestY + b.ChestY,
        ChestA = a.ChestA + b.ChestA,
        ToeHind = a.ToeHind + b.ToeHind,
        ToeFront = a.ToeFront + b.ToeFront,
        FarHindX = a.FarHindX + b.FarHindX,
        FarHindY = a.FarHindY + b.FarHindY,
        FarFrontX = a.FarFrontX + b.FarFrontX,
        FarFrontY = a.FarFrontY + b.FarFrontY,
        FarPaw = a.FarPaw + b.FarPaw,
        TailLean = a.TailLean + b.TailLean,
        TailCurl = a.TailCurl + b.TailCurl,
        TailTip = a.TailTip + b.TailTip,
        TailCalm = Math.Max(a.TailCalm, b.TailCalm),
        TuckFront = Math.Max(a.TuckFront, b.TuckFront),
        TuckHind = Math.Max(a.TuckHind, b.TuckHind),
        TailFront = Math.Max(a.TailFront, b.TailFront),
        TailFree = Math.Max(a.TailFree, b.TailFree),
    };

    /// <summary>True when the two poses would look the same.</summary>
    public static bool Near(RigPose a, RigPose b) =>
        Mathf.Abs(a.Drop - b.Drop) < 1f && Mathf.Abs(a.Pitch - b.Pitch) < 0.005f && Mathf.Abs(a.Neck - b.Neck) < 0.005f
        && Mathf.Abs(a.Head - b.Head) < 0.005f && Mathf.Abs(a.Air - b.Air) < 0.005f && Mathf.Abs(a.SlapW - b.SlapW) < 0.005f
        && Mathf.Abs(a.Hold - b.Hold) < 0.005f && Mathf.Abs(a.RumpY - b.RumpY) < 1f && Mathf.Abs(a.ChestY - b.ChestY) < 1f
        && Mathf.Abs(a.RumpA - b.RumpA) < 0.005f && Mathf.Abs(a.ChestA - b.ChestA) < 0.005f && Mathf.Abs(a.TailLean - b.TailLean) < 0.01f;
}
