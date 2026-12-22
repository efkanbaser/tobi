using System;

namespace Tobi;

/// <summary>
/// A posture he can hold on the ground: sitting, lying, sleeping, stretching (settings.json: rig.postures). Distances are canvas
/// pixels of the art (x forward, y down), angles are degrees (positive = clockwise: nose / head down). See RigPose for the parts.
/// </summary>
public sealed class RigPosture
{
    public double RumpX { get; set; }
    public double RumpY { get; set; }
    public double RumpDeg { get; set; }
    public double ChestX { get; set; }
    public double ChestY { get; set; }
    public double ChestDeg { get; set; }
    public double NeckDeg { get; set; }
    public double HeadDeg { get; set; }
    public double HindX { get; set; }
    public double HindY { get; set; }
    public double HindPawDeg { get; set; }
    public double HindToeDeg { get; set; }
    public double FarHindX { get; set; }
    public double FarHindY { get; set; }
    public double FrontX { get; set; }
    public double FrontY { get; set; }
    public double FrontPawDeg { get; set; }
    public double FrontToeDeg { get; set; }
    public double FarFrontX { get; set; }
    public double FarFrontY { get; set; }
    public double TailLeanDeg { get; set; }
    public double TailCurlDeg { get; set; }
    public double TailTipDeg { get; set; }
    public double TailCalm { get; set; }
    public bool TailFront { get; set; }
    /// <summary>The front / hind paws are curled in under him: frontX/Y (hindX/Y) is then the place of the wrist, not of the toes.</summary>
    public bool TuckFront { get; set; }
    public bool TuckHind { get; set; }
    /// <summary>The near front paw by itself (licking, wiping): where its toes are relative to where they stand, and how it is turned.</summary>
    public bool Paw { get; set; }
    public double PawX { get; set; }
    public double PawY { get; set; }
    public double PawDeg { get; set; }
    /// <summary>The near hind paw at the ear (scratching): where its toes are relative to the ear, and how the paw and the toes are turned.</summary>
    public bool Kick { get; set; }
    public double KickX { get; set; }
    public double KickY { get; set; }
    public double KickPawDeg { get; set; }
    public double KickToeDeg { get; set; }
    /// <summary>The tail hangs freely instead of lying on the ground.</summary>
    public bool TailFree { get; set; }
    public bool EyesClosed { get; set; }

    static float Rad(double degrees) => (float)(degrees * Math.PI / 180.0);

    public RigPose ToPose() => new()
    {
        Hold = 1f,
        RumpX = (float)RumpX, RumpY = (float)RumpY, RumpA = Rad(RumpDeg),
        ChestX = (float)ChestX, ChestY = (float)ChestY, ChestA = Rad(ChestDeg),
        Neck = Rad(NeckDeg), Head = Rad(HeadDeg),
        HindX = (float)HindX, HindY = (float)HindY, PawHind = Rad(HindPawDeg), ToeHind = Rad(HindToeDeg),
        FarHindX = (float)FarHindX, FarHindY = (float)FarHindY,
        FrontX = (float)FrontX, FrontY = (float)FrontY, PawFront = Rad(FrontPawDeg), ToeFront = Rad(FrontToeDeg),
        FarFrontX = (float)FarFrontX, FarFrontY = (float)FarFrontY,
        KickW = Kick ? 1f : 0f, KickX = (float)KickX, KickY = (float)KickY, KickPaw = Rad(KickPawDeg), KickToe = Rad(KickToeDeg),
        TailLean = Rad(TailLeanDeg), TailCurl = Rad(TailCurlDeg), TailTip = Rad(TailTipDeg), TailCalm = (float)TailCalm,
        TailFront = TailFront ? 1f : 0f, TuckFront = TuckFront ? 1f : 0f, TuckHind = TuckHind ? 1f : 0f, TailFree = TailFree ? 1f : 0f,
        SlapW = Paw ? 1f : 0f, SlapX = (float)PawX, SlapY = (float)PawY, SlapPaw = Rad(PawDeg),
    };
}
