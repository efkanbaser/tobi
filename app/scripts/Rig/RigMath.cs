using Godot;

namespace Tobi;

/// <summary>Small math helpers of the rig prototype.</summary>
public static class RigMath
{
    /// <summary>0 for x &lt;= 0, 1 for x &gt;= 1, smooth in between.</summary>
    public static float Smooth01(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    public static double Smooth01(double x)
    {
        x = System.Math.Clamp(x, 0.0, 1.0);
        return x * x * (3.0 - 2.0 * x);
    }

    public static double Frac(double x) => x - System.Math.Floor(x);

    /// <summary>Unit vector of an angle (radians, clockwise on the screen: y points down).</summary>
    public static Vector2 Dir(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));

    public static Vector2 Rotate(Vector2 v, float angle)
    {
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        return new Vector2(c * v.X - s * v.Y, s * v.X + c * v.Y);
    }

    public static float AngleOf(Vector2 v) => Mathf.Atan2(v.Y, v.X);
}
