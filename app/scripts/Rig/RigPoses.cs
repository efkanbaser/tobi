using System;
using Godot;

namespace Tobi;

/// <summary>What the side rig does in a frame (None: a sprite is drawn).</summary>
public enum SidePose { None, Posture, Walk, Stand, Look, Crouch, Air, Land, Bite, SlapRaise, SlapHit }

/// <summary>The poses that are laid over the gait: window jumps, tidying, sniffing. u (0..1) is the progress. Numbers: settings.json "rig".</summary>
public static class RigPoses
{
    static float Rad(double degrees) => (float)(degrees * Math.PI / 180.0);

    public static RigPose For(RigSettings cfg, SidePose kind, float u, bool sniff)
    {
        switch (kind)
        {
            case SidePose.Walk:
                if (!sniff) return default;
                return new RigPose { Neck = Rad(cfg.SniffNeckDeg), Head = Rad(cfg.SniffHeadDeg), Drop = (float)cfg.SniffDrop, Pitch = Rad(cfg.SniffPitchDeg) };
            case SidePose.Look:
                return new RigPose { Neck = Rad(cfg.LookNeckDeg) * u };
            case SidePose.Crouch:
                return new RigPose
                {
                    Drop = (float)cfg.Jump.CrouchDrop * u,
                    Pitch = Rad(cfg.Jump.CrouchPitchDeg) * u,
                    Head = Rad(cfg.Jump.CrouchHeadDeg) * u,
                };
            case SidePose.Air:
                return Air(cfg.Jump, u);
            case SidePose.Land:
                return Land(cfg.Jump, u);
            case SidePose.Bite:
                return Bite(cfg.Bite, u);
            case SidePose.SlapRaise:
                return Paw(cfg.Slap.Raise, u);
            case SidePose.SlapHit:
                return RigPose.Lerp(Paw(cfg.Slap.Raise, 1f), Paw(cfg.Slap.Hit, 1f), u);
            default:
                return default;
        }
    }

    static RigPose Bite(RigBiteSettings b, float amount) => new()
    {
        Drop = (float)b.Drop * amount,
        Pitch = Rad(b.PitchDeg) * amount,
        Neck = Rad(b.NeckDeg) * amount,
        Head = Rad(b.HeadDeg) * amount,
    };

    static RigPose Paw(RigPawKey key, float weight) => new()
    {
        Drop = (float)key.Drop * weight,
        Pitch = Rad(key.PitchDeg) * weight,
        SlapW = weight,
        SlapX = (float)key.X,
        SlapY = (float)key.Y,
        SlapPaw = Rad(key.PawDeg),
    };

    // The keys of the flight, joined by a smooth curve that passes through each of them without stopping there.
    static RigPose Air(RigJumpSettings j, float u)
    {
        RigAirKey[] keys = j.Flight;
        if (keys == null || keys.Length == 0) return default;
        int next = 1;
        while (next < keys.Length - 1 && keys[next].At < u) next++;
        int b = Math.Min(next, keys.Length - 1), a = Math.Max(0, b - 1), before = Math.Max(0, a - 1), after = Math.Min(keys.Length - 1, b + 1);
        double span = Math.Max(1e-6, keys[b].At - keys[a].At), t = Math.Clamp((u - keys[a].At) / span, 0.0, 1.0);
        double Curve(Func<RigAirKey, double> of)
        {
            double p = of(keys[a]), q = of(keys[b]);
            double m0 = before == a ? q - p : (q - of(keys[before])) / Math.Max(1e-6, keys[b].At - keys[before].At) * span;
            double m1 = after == b ? q - p : (of(keys[after]) - p) / Math.Max(1e-6, keys[after].At - keys[a].At) * span;
            double t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * p + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * q + (t3 - t2) * m1;
        }
        return new RigPose
        {
            Air = 1f,
            Pitch = Rad(Curve(k => k.PitchDeg)),
            FrontX = (float)Curve(k => k.FrontX),
            FrontY = (float)Curve(k => k.FrontY),
            HindX = (float)Curve(k => k.HindX),
            HindY = (float)Curve(k => k.HindY),
            PawFront = Rad(Curve(k => k.FrontPawDeg)),
            PawHind = Rad(Curve(k => k.HindPawDeg)),
            Neck = Rad(Curve(k => k.NeckDeg)),
        };
    }

    // Front paws first: at u = 0 the pose is the end of the flight; then the hind feet come down, and the body gives and recovers.
    static RigPose Land(RigJumpSettings j, float u)
    {
        double share = Math.Clamp(j.LandTouchShare, 0.05, 0.9);
        RigPose end = Air(j, 1f);
        float touch = RigMath.Smooth01((float)(u / share));
        float give = u < share ? touch : 1f - RigMath.Smooth01((float)((u - share) / (1.0 - share)));
        end.Air = 1f - touch;
        end.Pitch *= 1f - touch;
        end.Neck *= 1f - touch;
        end.Drop = (float)j.LandDrop * give;
        return end;
    }
}
