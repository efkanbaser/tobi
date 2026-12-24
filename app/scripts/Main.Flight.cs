using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Tobi flies in his suit: he takes off, does a few parts, each another way to fly or another weapon against the cursor, and lands again.
/// Only pictures: nothing on the desktop is touched, and every click goes through. Numbers: content/scenes/suit/scene.json "flight".
/// The parts come out of two shuffled bags, so that everything is seen before anything is seen again.
/// </summary>
public partial class Main
{
    enum Flight { None, Takeoff, Rise, Path, Dive, Orbit, Attack, Descend, Slam, Touch }

    Flight flight;
    long flightAt;
    double flightSeen;
    Vector2 flyPos, flyKick;        // the middle of his body, on the screen; and what a shot pushes him back
    float flyAngle, flyRoll = 1f, flySide = 1f, flyTilt;
    Rect2 flyArea;
    int flyFloor;
    float flyFrom, flyTo;
    double flySpeed;
    long flySideAt;
    FlightEffects effects;

    // The way he is on, and what comes when he is there.
    FlightPath flyPath;
    double flyWay;
    bool flyThrough;                // he does not slow down at the end of it
    Action flyArrived;

    // The parts of this flight.
    readonly Queue<string> flightParts = new();
    readonly List<string> moveBag = new(), weaponBag = new();
    string flightScript;            // developer capture: exactly these parts
    string attack = "";
    bool grandFinale;
    int volleysLeft, shotsLeft, attackCount;
    long nextShotAt;
    Vector2 attackPoint;            // where the beam burns; where the claws will strike
    float attackSpeed;

    // Dive and orbit.
    int diveStep;
    float circleSign;
    double circled;
    Vector2 circleMiddle;

    /// <summary>He is off the ground in his suit.</summary>
    bool Flying => scenePhase == 2 && flight != Flight.None;

    void BeginFlight(long t)
    {
        var f = scene.Flight;
        Rect2I area = WorkArea;
        flyArea = new Rect2(area.Position, area.Size);
        flyFloor = Floor(Feet);
        flySide = sideMirrored ? -1f : 1f;
        flyKick = Vector2.Zero;
        flyRoll = 1f;
        flyAngle = flyTilt = 0f;
        PlanFlight();
        if (perchId != 0) Detach();
        if (effects == null)
        {
            AddChild(effects = new FlightEffects { Platform = platform, Aim = () => Cursor, AreaAt = p => WorkAreaAt((Vector2I)p) });
            effects.Landed += () => SceneSound("hit");
        }
        effects.Begin(area, catSize, f.ScorchMs);
        platform.BringToTop(window);     // he himself is in front of it
        PlayClip("takeoff");
        GoFlight(Flight.Takeoff);
        flightSeen = NowExact;
        flyPos = HoverPoint(groundX, groundY);
        brain.LogEvent("Takes off", string.Join(", ", flightParts));
    }

    void PlanFlight()
    {
        var f = scene.Flight;
        flightParts.Clear();
        if (flightScript != null)
        {
            foreach (string part in flightScript.Split(',')) flightParts.Enqueue(part);
            flightScript = null;
        }
        else
        {
            int wanted = Dice.Int((int)f.Parts.Max - (int)f.Parts.Min + 1) + (int)f.Parts.Min;
            while (flightParts.Count < wanted)
            {
                string move = FromBag(moveBag, f.Moves);
                if (move == null) break;
                flightParts.Enqueue(move);
                // Diving and circling he shoots already.
                if (move is "dive" or "orbit") continue;
                string weapon = FromBag(weaponBag, f.Weapons);
                if (weapon != null) flightParts.Enqueue(weapon);
            }
            if (Dice.Chance(f.FinaleChance)) flightParts.Enqueue("finale");
        }
        grandFinale = flightParts.Contains("finale");
    }

    string FromBag(List<string> bag, string[] all)
    {
        if (all.Length == 0) return null;
        if (bag.Count == 0)
        {
            bag.AddRange(all);
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int k = Dice.Int(i + 1);
                (bag[i], bag[k]) = (bag[k], bag[i]);
            }
            // What this flight has already comes last (it is taken from the end).
            var had = bag.FindAll(flightParts.Contains);
            bag.RemoveAll(flightParts.Contains);
            bag.InsertRange(0, had);
        }
        string next = bag[^1];
        bag.RemoveAt(bag.Count - 1);
        return next;
    }

    void GoFlight(Flight next)
    {
        flight = next;
        flightAt = Now;
    }

    // The middle of his body when he hovers over this ground point, and back.
    Vector2 HoverOffset()
    {
        float[] m = scene.Clips["hover"].Middle;
        return new Vector2((m[0] - scene.Ground[0]) * flySide, m[1] - scene.Ground[1]) * (catSize / scene.Size);
    }

    Vector2 HoverPoint(double x, double y) => new Vector2((float)x, (float)y) + HoverOffset();

    Vector2 Cursor => (Vector2)(demoHand ?? DisplayServer.MouseGetPosition());

    /// <summary>Where the middle of him may be while he flies.</summary>
    Rect2 FlyRoom => flyArea.GrowIndividual(-catSize * 0.95f, -catSize * 0.95f, -catSize * 0.95f, -catSize * 1.05f);

    static Vector2 Inside(Vector2 p, Rect2 area) => new(Mathf.Clamp(p.X, area.Position.X, area.End.X), Mathf.Clamp(p.Y, area.Position.Y, area.End.Y));

    void StepFlight(long t)
    {
        var f = scene.Flight;
        double now = NowExact, dt = Math.Clamp(now - flightSeen, 0.0, 60.0) / 1000.0;
        flightSeen = now;
        float s = catSize;
        double ms = t - flightAt;
        flyKick *= (float)Math.Exp(-dt * 9.0);
        switch (flight)
        {
            case Flight.Takeoff:
            {
                // The second half of the clip shows him leaving the ground.
                double u = (NowExact - sceneClipAt) / scene.Clips["takeoff"].Ms;
                flyPos = HoverPoint(groundX, flyFloorOf(u));
                if (u < 1.0) break;
                PlayClip("hover");
                flyFrom = flyPos.Y;
                flyTo = Math.Clamp(flyPos.Y - s * (float)Dice.Uniform(f.RiseSizes), flyArea.Position.Y + s * 1.2f, flyPos.Y);
                GoFlight(Flight.Rise);
                break;
            }
            case Flight.Rise:
            {
                double u = Math.Min(1.0, ms / f.RiseMs);
                // He is not used to it yet: too high, a little back, and he wobbles.
                float way = (float)(1.0 - Math.Pow(1.0 - u, 3.0) + 0.1 * Math.Sin(u * Math.PI));
                flyPos.Y = Mathf.Lerp(flyFrom, flyTo, way);
                flyTilt = 0.16f * (float)(Math.Sin(ms / 95.0) * (1.0 - u));
                if (u >= 1.0) NextPart(t);
                break;
            }
            case Flight.Path: StepPath(t, dt); break;
            case Flight.Dive: StepDive(t, dt, ms); break;
            case Flight.Orbit: StepOrbit(t, dt, ms); break;
            case Flight.Attack: StepAttack(t, dt, ms); break;
            case Flight.Descend:
            {
                double each = f.LandMs * Math.Clamp((flyTo - flyFrom) / (s * 3.0), 0.5, 1.5), u = Math.Min(1.0, ms / each);
                flyPos.Y = Mathf.Lerp(flyFrom, flyTo, (float)RigMath.Smooth01(u));
                flyTilt *= (float)Math.Exp(-dt * 6.0);
                if (u < 1.0) break;
                flyTilt = 0f;
                PlayClip("land");
                GoFlight(Flight.Touch);
                break;
            }
            case Flight.Slam:
            {
                StepSlam(dt, ms);
                if (flight == Flight.None) return;
                break;
            }
            case Flight.Touch:
            {
                double u = (NowExact - sceneClipAt) / scene.Clips["land"].Ms;
                flyPos.Y = flyFloorOf(1.0 - u) + HoverOffset().Y;
                if (u < 1.0) break;
                PutDown();
                PlayClip("idle");
                return;
            }
        }
        // His ground point goes along below him; the window follows it.
        Vector2 ground = flyPos + flyKick - HoverOffset();
        groundX = ground.X;
        groundY = (int)Math.Round(ground.Y);
        facing = flySide < 0f ? -1 : 1;
    }

    // How high his paws are (as a screen line) at this share of the take-off.
    float flyFloorOf(double u) => flyFloor - catSize * 0.5f * (float)Math.Pow(Math.Clamp((u - 0.54) / 0.46, 0.0, 1.0), 2.0);

    void PutDown()
    {
        flight = Flight.None;
        facing = flySide < 0f ? -1 : 1;
        sideMirrored = flySide < 0f;
        sideFlipAt = -1;
        actor.EndTurn();
        groundY = flyFloor;
        sceneLanded = true;
        MoveWindow();
    }

    // ---------------------------------------------------------------- one part after the other

    void NextPart(long t)
    {
        if (flightParts.Count == 0)
        {
            BeginLanding();
            return;
        }
        string part = flightParts.Dequeue();
        Rect2 room = FlyRoom;
        float s = catSize, side = flyPos.X < flyArea.GetCenter().X ? 1f : -1f;
        switch (part)
        {
            case "cross":
                Go(FlightPath.Across(flyPos, side, room, s, Dice.Chance(0.75), Dice.Range(0.2, 0.8), Dice.Range(0.15, 0.6)), side, false, Arrive);
                break;
            case "corkscrew":
                Go(FlightPath.Across(flyPos, side, room, s, false, Dice.Range(0.3, 0.7), Dice.Range(0.15, 0.5), twist: true), side, false, Arrive);
                break;
            case "jump": Jump(side); break;
            case "dive":
                diveStep = 0;
                StartSteering(new Vector2(Cursor.X >= flyPos.X ? 0.5f : -0.5f, -1f));
                attackPoint = DiveGoal();
                GoFlight(Flight.Dive);
                break;
            case "orbit":
                circleMiddle = OrbitMiddle();
                circled = 0.0;
                nextShotAt = t + 700;
                // Whichever way round he is facing already.
                circleSign = (flyPos.Y - circleMiddle.Y) * flySide < 0f ? 1f : -1f;
                StartSteering(new Vector2(flySide, -0.2f));
                GoFlight(Flight.Orbit);
                break;
            default: BeginAttack(part, t); break;
        }
    }

    void Arrive() => NextPart(Now);

    void Go(FlightPath path, float side, bool through, Action arrived, bool keepSpeed = false)
    {
        flyPath = path;
        flyWay = 0.0;
        flyThrough = through;
        flyArrived = arrived;
        if (!keepSpeed)
        {
            flySpeed = catSize;
            flyRoll = side;
        }
        flyTilt = 0f;
        if (sceneClip != "fly") PlayClip("fly");
        GoFlight(Flight.Path);
    }

    void StepPath(long t, double dt)
    {
        var f = scene.Flight;
        float s = catSize;
        double left = flyPath.Length - flyWay, top = f.SpeedSizes * s * (flyThrough ? 1.35 : 1.0);
        double want = flyThrough ? top : Math.Min(top, Math.Max(s * 1.2, Math.Sqrt(2.0 * top * 2.6 * Math.Max(0.0, left))));
        flySpeed += Math.Clamp(want - flySpeed, -top * 4.0 * dt, top * 2.2 * dt);
        double before = flyWay;
        flyWay = Math.Min(flyPath.Length, flyWay + flySpeed * dt);
        // Small steps, so that the trail is round however few pictures the computer draws.
        for (double way = before + s * 0.08; way < flyWay; way += s * 0.08) TrailAt(way);
        TrailAt(flyWay);
        flyPath.At(flyWay, out Vector2 at, out Vector2 along, out bool looping);
        flyAngle = along.Angle();
        float level = along.X >= 0f ? 1f : -1f;
        if (flyPath.Twist(flyWay, s, out float phase, out float wide))
        {
            // Round and round his own way: up, over, down, under.
            at += along.Orthogonal() * (float)Math.Sin(phase) * wide;
            flyRoll = level * (float)Math.Cos(phase);
        }
        // In a loop he stays as he is; after it he rolls until his paws are down again.
        else if (!looping) flyRoll = Mathf.MoveToward(flyRoll, level, (float)(dt * 2.0 / 0.24));
        flyPos = at;
        if (flyWay < flyPath.Length - 1.0) return;
        if (!flyThrough) Hover(level, t);
        flyArrived();
    }

    void TrailAt(double way)
    {
        flyPath.At(way, out Vector2 at, out Vector2 along, out _);
        if (!flyPath.Twist(way, catSize, out float phase, out float wide))
        {
            effects.Trail(TailEnd(at, along.Angle()));
            return;
        }
        // Two ribbons that wind round each other; the one in front is the thicker one.
        Vector2 tail = at - along * catSize * 0.75f, aside = along.Orthogonal();
        for (int i = 0; i < 2; i++)
        {
            float turn = phase + i * Mathf.Pi;
            effects.Trail(tail + aside * (float)Math.Sin(turn) * (wide + catSize * 0.12f), 1 + i, 0.75f + 0.45f * (float)Math.Cos(turn));
        }
    }

    void Hover(float side, long t)
    {
        flySide = side;
        flySideAt = t;
        flyRoll = 1f;
        flyTilt = 0f;
        PlayClip("hover");
    }

    // ---------------------------------------------------------------- off one screen and onto the next

    void Jump(float side)
    {
        float s = catSize;
        Rect2 room = FlyRoom;
        // To the cursor if it is on another screen; otherwise to any other. With one screen he comes back in on its other side.
        int here = FindScreen((Vector2I)flyArea.GetCenter()), goal = FindScreen((Vector2I)Cursor);
        if (goal == here)
        {
            var others = new List<int>();
            for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
            {
                if (i != here) others.Add(i);
            }
            if (others.Count > 0) goal = others[Dice.Int(others.Count)];
        }
        Rect2I next = DisplayServer.ScreenGetUsableRect(goal);
        var area = new Rect2(next.Position, next.Size);
        Rect2 there = area.GrowIndividual(-s * 0.95f, -s * 0.95f, -s * 0.95f, -s * 1.05f);
        float top = Math.Max(room.Position.Y, there.Position.Y), bottom = Math.Min(room.End.Y, there.End.Y);
        float apart = area.GetCenter().X - flyArea.GetCenter().X;
        bool beside = goal != here && Math.Abs(apart) > (area.Size.X + flyArea.Size.X) * 0.45f;
        if (beside) side = apart > 0f ? 1f : -1f;
        // Side by side and touching: straight through. Otherwise he is gone for a moment.
        bool straight = beside && bottom - top > s && Math.Abs(side > 0f ? area.Position.X - flyArea.End.X : area.End.X - flyArea.Position.X) < s;
        float edge = side > 0f ? flyArea.End.X : flyArea.Position.X;
        var leave = new Vector2(straight ? edge : edge + side * s * 1.3f, Mathf.Clamp(flyPos.Y + s * (float)Dice.Range(-0.8, 0.8), straight ? top : room.Position.Y, straight ? bottom : room.End.Y));
        Go(FlightPath.Between(flyPos, new Vector2(side, 0), leave, new Vector2(side, 0), s), side, true, () =>
        {
            flyArea = area;
            flyFloor = Floor((Vector2I)area.GetCenter());
            effects.Cover(next);
            platform.BringToTop(window);
            Vector2 from = straight ? leave : new Vector2(side > 0f ? area.Position.X - s * 1.3f : area.End.X + s * 1.3f, Mathf.Clamp(leave.Y, there.Position.Y, there.End.Y));
            var stop = new Vector2(area.Position.X + area.Size.X * (float)Dice.Range(0.35, 0.65), there.Position.Y + there.Size.Y * (float)Dice.Range(0.1, 0.55));
            Go(FlightPath.Between(from, new Vector2(side, 0), stop, new Vector2(side, 0), s), side, false, Arrive, keepSpeed: true);
        });
    }

    // ---------------------------------------------------------------- flying by hand: dive and orbit

    void StartSteering(Vector2 direction)
    {
        flyAngle = direction.Angle();
        flySpeed = catSize * 2.0;
        flyRoll = direction.X >= 0f ? 1f : -1f;
        flyTilt = 0f;
        PlayClip("fly");
    }

    /// <summary>Turns towards a direction as fast as he can and flies on.</summary>
    void Steer(Vector2 wanted, double rate, double speedSizes, double dt)
    {
        double left = dt;
        while (left > 0.0)
        {
            double step = Math.Min(left, 0.008);
            left -= step;
            flyAngle += Mathf.Clamp(Mathf.AngleDifference(flyAngle, wanted.Angle()) * (float)(step * 16.0), (float)(-rate * step), (float)(rate * step));
            double goal = speedSizes * catSize;
            flySpeed += Math.Clamp(goal - flySpeed, -30.0 * catSize * step, 26.0 * catSize * step);
            flyPos = Inside(flyPos + Vector2.FromAngle(flyAngle) * (float)(flySpeed * step), flyArea.Grow(-catSize * 0.6f));
            effects.Trail(TailEnd(flyPos, flyAngle));
        }
    }

    /// <summary>From wherever he is and however fast: a bow to a place where he can hover.</summary>
    void LevelOut()
    {
        Rect2 room = FlyRoom;
        Vector2 along = Vector2.FromAngle(flyAngle);
        float s = catSize, side = along.X >= 0f ? 1f : -1f, ahead = side > 0f ? room.End.X - flyPos.X : flyPos.X - room.Position.X;
        if (ahead < s * 3f && Math.Abs(along.X) < 0.75f) side = -side;
        ahead = side > 0f ? room.End.X - flyPos.X : flyPos.X - room.Position.X;
        var stop = new Vector2(flyPos.X + side * Math.Min(ahead, s * (float)Dice.Range(3.5, 5.5)), room.Position.Y + room.Size.Y * (float)Dice.Range(0.12, 0.5));
        Go(FlightPath.Between(flyPos, along, stop, new Vector2(side, 0), s, room), side, false, Arrive, keepSpeed: true);
    }

    Vector2 DiveGoal()
    {
        Rect2 room = FlyRoom;
        Vector2 c = Inside(Cursor, room);
        c.Y = Mathf.Clamp(c.Y, Math.Min(room.Position.Y + catSize * 2.4f, room.End.Y - catSize), room.End.Y - catSize * 0.9f);
        return c;
    }

    void StepDive(long t, double dt, double ms)
    {
        float s = catSize;
        Rect2 room = FlyRoom;
        float side = attackPoint.X < flyArea.GetCenter().X ? 1f : -1f;
        switch (diveStep)
        {
            case 0:
            {
                // Up, to a point above the cursor.
                attackPoint = DiveGoal();
                var over = Inside(new Vector2(attackPoint.X - side * s * 0.8f, room.Position.Y), room);
                Steer(over - flyPos, 8.0, 8.5, dt);
                if (flyPos.DistanceTo(over) > s * 0.9f && ms < 2600) break;
                diveStep = 1;
                flightAt = t;
                SceneSound("dive");
                break;
            }
            case 1:
            {
                // Over the top and down, faster and faster. For the last part he cannot change his mind.
                if (flyPos.DistanceTo(attackPoint) > s * 2.4f) attackPoint = attackPoint.MoveToward(DiveGoal(), (float)(s * 5.0 * dt));
                Vector2 to = attackPoint - flyPos;
                Steer(to, 10.0, 17.0, dt);
                if (to.Length() > s * 1.25f && ms < 1500 && flyPos.Y < room.End.Y - s * 0.4f) break;
                diveStep = 2;
                flightAt = t;
                effects.Shoot(flyPos, Cursor.DistanceTo(flyPos) < s * 5f ? Cursor : attackPoint, s * 16f, 2.3f);
                SceneSound("bomb");
                break;
            }
            default:
                Steer(new Vector2(side, -0.35f), 13.0, 13.0, dt);
                if (Math.Abs(Mathf.AngleDifference(flyAngle, new Vector2(side, -0.35f).Angle())) < 0.1f || ms > 700) LevelOut();
                break;
        }
    }

    float OrbitSize => Math.Min(catSize * 2.5f, Math.Min(FlyRoom.Size.X, FlyRoom.Size.Y) * 0.46f);

    Vector2 OrbitMiddle()
    {
        Rect2 room = FlyRoom;
        return Inside(Cursor, room.Grow(-OrbitSize));
    }

    void StepOrbit(long t, double dt, double ms)
    {
        var f = scene.Flight;
        float s = catSize, r = OrbitSize;
        circleMiddle = circleMiddle.MoveToward(OrbitMiddle(), (float)(s * 4.0 * dt));
        Vector2 off = flyPos - circleMiddle, unit = off.Length() > 1f ? off.Normalized() : new Vector2(0, -1);
        // Along the circle, and back to it where he is off it.
        Vector2 along = new Vector2(-unit.Y, unit.X) * circleSign;
        Steer(along + unit * Mathf.Clamp((r - off.Length()) / r * 2.2f, -1.6f, 1.6f), 8.0, 7.0, dt);
        circled += Math.Abs(Mathf.AngleDifference(unit.Angle(), (flyPos - circleMiddle).Angle()));
        bool near = Math.Abs(off.Length() - r) < s * 0.9f;
        if (near && t >= nextShotAt)
        {
            Shoot(Cursor - flyPos);
            nextShotAt = t + f.ShotGapMs;
        }
        if (circled > Math.Tau * f.OrbitTurns || ms > 9000) LevelOut();
    }

    // ---------------------------------------------------------------- weapons

    Vector2 Muzzle()
    {
        SceneClip clip = scene.Clips[sceneClip == "fly" ? "fly" : "hover"];
        return flyPos + flyKick + FlightTransform(clip).BasisXform((new Vector2(clip.Gun[0], clip.Gun[1]) - new Vector2(clip.Middle[0], clip.Middle[1])) * (catSize / scene.Size));
    }

    void BeginAttack(string what, long t)
    {
        var f = scene.Flight;
        attack = what;
        attackCount = 0;
        flyFrom = flyPos.Y;
        GoFlight(Flight.Attack);
        if (what == "shots")
        {
            volleysLeft = Dice.Int((int)f.Volleys.Max - (int)f.Volleys.Min + 1) + (int)f.Volleys.Min;
            Volley(t + f.AimMs);
        }
        else if (what == "missiles") shotsLeft = Dice.Int((int)f.Missiles.Max - (int)f.Missiles.Min + 1) + (int)f.Missiles.Min;
        else if (what is "beam" or "finale") attackSpeed = 0f;
    }

    void StepAttack(long t, double dt, double ms)
    {
        var f = scene.Flight;
        float s = catSize;
        Vector2 to = Cursor - flyPos;
        if (to.X * flySide < -s * 0.3f && t - flySideAt > 450)
        {
            flySide = -flySide;
            flySideAt = t;
        }
        float aim = Mathf.Clamp((float)Math.Atan2(to.Y, Math.Max(s * 0.4f, Math.Abs(to.X))) * 0.55f, -0.5f, 0.5f);
        if (attack == "claws") aim += ClawLean(ms);
        flyTilt += (aim - flyTilt) * (float)Math.Min(1.0, dt * (attack == "claws" ? 22.0 : 9.0));
        // Too close: he backs off.
        if (to.Length() < s * 1.9f) flyPos.X = Mathf.Clamp(flyPos.X - flySide * (float)(s * 2.6 * dt), flyArea.Position.X + s, flyArea.End.X - s);
        flyPos.Y = flyFrom + 0.05f * s * (float)Math.Sin(ms / 1000.0 * Math.Tau * 0.7);
        // The cursor may be on another screen: that one is ready before the first shot gets there.
        effects.Cover(WorkAreaAt((Vector2I)Cursor));
        bool done = attack switch
        {
            "shots" => StepShots(t, to),
            "missiles" => StepMissiles(ms - 450.0) && ms > 450.0 + shotsLeft * f.MissileGapMs + 1500.0,
            "beam" => StepBeam(ms, dt),
            "claws" => StepClaws(ms),
            "finale" => StepFinale(t, ms, dt, to),
            _ => true,
        };
        if (done) NextPart(t);
    }

    void Volley(long at)
    {
        var shots = scene.Flight.Shots;
        shotsLeft = Dice.Int((int)shots.Max - (int)shots.Min + 1) + (int)shots.Min;
        nextShotAt = at;
    }

    bool StepShots(long t, Vector2 to)
    {
        var f = scene.Flight;
        if (t < nextShotAt) return false;
        if (shotsLeft > 0)
        {
            Shoot(to);
            shotsLeft--;
            nextShotAt = t + f.ShotGapMs;
            return false;
        }
        if (--volleysLeft <= 0) return true;
        Volley(t + Dice.RollMs(f.VolleyGapMs));
        return false;
    }

    void Shoot(Vector2 to)
    {
        var f = scene.Flight;
        Vector2 from = Muzzle(), miss = new Vector2((float)Dice.Range(-1.0, 1.0), (float)Dice.Range(-1.0, 1.0)) * (float)f.MissSizes * catSize, goal = flyPos + to + miss;
        // A shot to the far end of another screen is faster, so that it still means where the cursor is now.
        effects.Shoot(from, goal, Math.Max((float)f.BoltSizes * catSize, from.DistanceTo(goal) * 1000f / Math.Max(100, f.BoltMs)));
        SceneSound("shot");
        if (sceneClip == "hover") flyKick -= to.Normalized() * catSize * 0.07f;
    }

    /// <summary>One after the other out of his back, up and apart; then they turn after the cursor. True when all are out.</summary>
    bool StepMissiles(double ms)
    {
        var f = scene.Flight;
        while (attackCount < shotsLeft && ms >= attackCount * f.MissileGapMs)
        {
            float fan = (attackCount % 2 == 0 ? 1f : -1f) * (0.25f + 0.75f * attackCount / Math.Max(1, shotsLeft - 1)) * 0.95f;
            effects.Launch(Muzzle(), -Mathf.Pi / 2f - flySide * 0.35f + fan, Dice.RollMs(f.MissileLifeMs), (float)f.MissileTurn * (float)Dice.Range(0.85, 1.15));
            SceneSound("missile");
            flyKick += new Vector2(-flySide * 0.02f, 0.06f) * catSize;
            attackCount++;
        }
        return attackCount >= shotsLeft;
    }

    /// <summary>It gathers light, then burns: a point that runs after the cursor and leaves a glowing line.</summary>
    bool StepBeam(double ms, double dt)
    {
        var f = scene.Flight;
        float s = catSize;
        if (ms < f.ChargeMs)
        {
            if (attackCount == 0)
            {
                attackCount = 1;
                SceneSound("charge");
            }
            effects.Charge(Muzzle(), (float)(ms / f.ChargeMs));
            flyKick += new Vector2((float)Dice.Range(-1.0, 1.0), (float)Dice.Range(-1.0, 1.0)) * s * 0.012f * (float)(ms / f.ChargeMs);
            // It starts beside the cursor, so that there is a chance to get away.
            Vector2 aside = (Cursor - flyPos).Orthogonal().Normalized();
            attackPoint = Cursor + aside * s * 2.2f * (aside.Y < 0f ? 1f : -1f);
            attackSpeed = 0f;
            return false;
        }
        if (ms > f.ChargeMs + f.BeamMs) return true;
        if (attackCount == 1)
        {
            attackCount = 2;
            SceneSound("beam");
        }
        // Small steps, so that the line is round however few pictures the computer draws.
        int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.008));
        for (int i = 1; i <= steps; i++)
        {
            double step = dt / steps, at = ms - (steps - i) * step * 1000.0;
            attackSpeed = Mathf.MoveToward(attackSpeed, (float)f.BeamSizes * s, (float)(f.BeamSizes * s * 2.5 * step));
            attackPoint += (Cursor - attackPoint).LimitLength(attackSpeed * 0.22f) * (float)Math.Min(1.0, step / 0.22);
            // Never quite still, even on a cursor that is.
            effects.Beam(Muzzle(), attackPoint + new Vector2((float)Math.Sin(at * 0.011), (float)Math.Cos(at * 0.008)) * s * 0.16f);
        }
        flyKick -= (Cursor - flyPos).Normalized() * (float)(s * 0.9 * dt);
        return false;
    }

    // He raises his paw, strikes, and swings back; twice, the second one the other way.
    const double ClawWind = 620.0, ClawEach = 1150.0;

    static float ClawLean(double ms)
    {
        double u = ms % ClawEach;
        if (ms > 2.0 * ClawEach) return 0f;
        return u < ClawWind ? -0.55f * (float)RigMath.Smooth01(u / (ClawWind * 0.7)) : 0.5f * (float)Math.Max(0.0, 1.0 - (u - ClawWind) / 380.0);
    }

    bool StepClaws(double ms)
    {
        int n = (int)(ms / ClawEach);
        double u = ms - n * ClawEach;
        if (n >= 2) return ms > 2.0 * ClawEach + 300.0;
        if (u < ClawWind - 230.0) attackPoint = Cursor;      // from here on it can be dodged
        if (u < ClawWind || attackCount > n) return false;
        attackCount = n + 1;
        Strike(n % 2 == 0);
        return false;
    }

    void Strike(bool down)
    {
        effects.Slash(attackPoint, (down ? 0.95f : -0.95f) * flySide + (float)Dice.Range(-0.15, 0.15), flySide);
        flyKick += (attackPoint - flyPos).Normalized() * catSize * 0.45f;
        SceneSound("slash");
    }

    /// <summary>Everything at once.</summary>
    bool StepFinale(long t, double ms, double dt, Vector2 to)
    {
        var f = scene.Flight;
        double beamFrom = 2600.0;
        if (ms < 500.0)
        {
            shotsLeft = (int)f.Missiles.Max + 4;
            nextShotAt = t + 700;
        }
        else if (ms < beamFrom)
        {
            StepMissiles(ms - 500.0);
            if (t >= nextShotAt)
            {
                Shoot(to);
                nextShotAt = t + f.ShotGapMs * 2 / 3;
            }
        }
        else if (shotsLeft > 0)
        {
            // Once: from here on the counters are those of the beam and the claws.
            attackCount = shotsLeft = volleysLeft = 0;
        }
        if (ms < beamFrom) return false;
        double after = ms - beamFrom;
        if (after > f.ChargeMs && volleysLeft < 2 && after > f.ChargeMs + 350.0 + 800.0 * volleysLeft)
        {
            Vector2 burning = attackPoint;
            attackPoint = Cursor;
            Strike(volleysLeft++ == 0);
            attackPoint = burning;
        }
        return StepBeam(after, dt);
    }

    // ---------------------------------------------------------------- down again

    void BeginLanding()
    {
        float s = catSize;
        flyFrom = flyPos.Y;
        flyTo = flyFloorOf(0.0) + HoverOffset().Y;
        flyPos.X = Mathf.Clamp(flyPos.X, flyArea.Position.X + s, flyArea.End.X - s);
        if (grandFinale || Dice.Chance(scene.Flight.SlamChance))
        {
            slammed = false;
            GoFlight(Flight.Slam);
            return;
        }
        flyTo = flyFloorOf(1.0) + HoverOffset().Y;
        GoFlight(Flight.Descend);
    }

    bool slammed;

    /// <summary>A breath up, then he lets himself drop, and light runs along the floor.</summary>
    void StepSlam(double dt, double ms)
    {
        const double breath = 420.0, touch = 0.46;       // at this share of the clip his paws are down
        SceneClip land = scene.Clips["land"];
        float s = catSize, high = Math.Max(1f, flyTo - flyFrom);
        double fall = Math.Sqrt(2.0 * high / (s * scene.Flight.SlamGravity)) * 1000.0, down = breath + fall;
        flyTilt *= (float)Math.Exp(-dt * 10.0);
        if (sceneClip != "land" && ms >= down - touch * land.Ms)
        {
            flyTilt = 0f;
            PlayClip("land");
        }
        if (ms < breath) flyPos.Y = flyFrom - s * 0.22f * (float)Math.Sin(ms / breath * Math.PI * 0.5);
        else if (ms < down)
        {
            double u = (ms - breath) / fall;
            flyPos.Y = Mathf.Lerp(flyFrom - s * 0.22f, flyTo, (float)(u * u));
        }
        else flyPos.Y = flyTo;
        if (ms < down) return;
        if (!slammed)
        {
            slammed = true;
            effects.Slam(new Vector2(flyPos.X - HoverOffset().X, flyFloor), grandFinale ? 1.4f : 1f);
            SceneSound("slam");
        }
        if (sceneClip == "land" && NowExact - sceneClipAt < land.Ms) return;
        PutDown();
        PlayClip("idle");
    }

    Transform2D FlightTransform(SceneClip clip)
    {
        // Flying he points where he goes; hovering he faces one side and leans a little.
        // Rolling over he shows his back or his belly for a moment, and those are not thin.
        if (sceneClip == "fly") return new Transform2D(flyAngle, Vector2.Zero) * new Transform2D(new Vector2(1, 0), new Vector2(0, (flyRoll < 0f ? -1f : 1f) * (0.58f + 0.42f * Math.Abs(flyRoll))), Vector2.Zero);
        return new Transform2D(new Vector2(flySide, 0), new Vector2(0, 1), Vector2.Zero) * new Transform2D(flyTilt, Vector2.Zero);
    }

    Vector2 TailEnd(Vector2 at, float angle)
    {
        SceneClip clip = scene.Clips["fly"];
        Vector2 engine = (new Vector2(clip.Engines[0][0], clip.Engines[0][1]) - new Vector2(clip.Middle[0], clip.Middle[1])) * (catSize / scene.Size);
        return at + new Vector2(engine.X - catSize * 0.25f, engine.Y * flyRoll).Rotated(angle);
    }

    float JetPower() => flight switch { Flight.Takeoff or Flight.Touch or Flight.Slam => 0f, Flight.Path or Flight.Dive or Flight.Orbit => 1.25f, Flight.Rise => 1.1f, Flight.Descend => 0.7f, _ => 0.6f };
}

/// <summary>How he flies ("flight" of a scene).</summary>
public sealed class FlightSettings
{
    public double SpeedSizes { get; set; } = 9;
    public RangeValue RiseSizes { get; set; } = new(1.6, 2.6);
    public int RiseMs { get; set; } = 1000;
    /// <summary>How many parts one flight has, and what they are taken from.</summary>
    public RangeValue Parts { get; set; } = new(3, 4);
    public string[] Moves { get; set; } = { "cross", "corkscrew", "dive", "orbit", "jump" };
    public string[] Weapons { get; set; } = { "shots", "missiles", "beam", "claws" };
    public double FinaleChance { get; set; } = 0.12;
    public double OrbitTurns { get; set; } = 2;
    public RangeValue Missiles { get; set; } = new(6, 8);
    public int MissileGapMs { get; set; } = 120;
    public RangeValue MissileLifeMs { get; set; } = new(2600, 3600);
    /// <summary>How fast they turn (radians per second): less is easier to shake off.</summary>
    public double MissileTurn { get; set; } = 3.6;
    public int ChargeMs { get; set; } = 1500;
    public int BeamMs { get; set; } = 1900;
    /// <summary>How fast the burning point runs after the cursor (sizes per second).</summary>
    public double BeamSizes { get; set; } = 7;
    public double SlamChance { get; set; } = 0.6;
    public double SlamGravity { get; set; } = 26;
    public RangeValue Volleys { get; set; } = new(2, 3);
    public RangeValue Shots { get; set; } = new(2, 4);
    public int ShotGapMs { get; set; } = 340;
    public RangeValue VolleyGapMs { get; set; } = new(500, 1100);
    public int AimMs { get; set; } = 550;
    public double BoltSizes { get; set; } = 14;
    /// <summary>The longest a shot is on its way.</summary>
    public int BoltMs { get; set; } = 1000;
    public double MissSizes { get; set; } = 0.22;
    public int LandMs { get; set; } = 1000;
    public int ScorchMs { get; set; } = 4500;
}

/// <summary>A soft round light, once for everybody.</summary>
public static class Glowing
{
    static ImageTexture texture;

    public static Texture2D Texture
    {
        get
        {
            if (texture != null) return texture;
            const int n = 96;
            Image image = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Math.Min(1f, new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).Length() / (n / 2f)), a = (1f - d) * (1f - d) * (1f + 2f * d);
                    image.SetPixel(x, y, new Color(a, a, a, a));
                }
            }
            return texture = ImageTexture.CreateFromImage(image);
        }
    }
}

/// <summary>The jet of one of his engines: 0 the near one, in front of him; 1 the far one, behind him.</summary>
public partial class JetView : Node2D
{
    SceneClip clip;
    float scale, power, shown;
    double seen;
    public int Engine;

    public JetView() => Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };

    public void Show(SceneClip now, float pixels, float wanted)
    {
        double t = Time.GetTicksMsec();
        shown += (wanted - shown) * (float)Math.Min(1.0, (t - seen) / 1000.0 * 10.0);
        seen = t;
        clip = now;
        scale = pixels;
        power = shown;
        Visible = power > 0.03f && now.Engines.Length > Engine;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (clip == null) return;
        double t = Time.GetTicksMsec() / 1000.0;
        int i = Engine;
        {
            Vector2 at = (new Vector2(clip.Engines[i][0], clip.Engines[i][1]) - new Vector2(clip.Middle[0], clip.Middle[1])) * scale;
            float flicker = 1f + 0.13f * (float)Math.Sin(t * 71 + i * 2) + 0.09f * (float)Math.Sin(t * 113 + i), length = 135f * scale * power * flicker, wide = 22f * scale * (0.6f + 0.4f * power);
            DrawSetTransform(at, Mathf.DegToRad((float)clip.EngineDeg));
            void Flame(float l, float w, Color c, float a) => DrawTextureRect(Glowing.Texture, new Rect2(-l * 0.16f, -w, l, 2 * w), false, new Color(c.R * a, c.G * a, c.B * a, a));
            Flame(length, wide, new Color(0.15f, 0.55f, 1f), 0.85f);
            Flame(length * 0.72f, wide * 0.62f, new Color(0.55f, 0.92f, 1f), 0.95f);
            Flame(length * 0.42f, wide * 0.36f, Colors.White, 1f);
        }
        DrawSetTransform(Vector2.Zero);
    }
}
