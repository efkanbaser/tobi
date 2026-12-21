using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Finds exactly where Explorer draws an icon's image inside its item. Explorer reports an item's position as the
/// top-left of the whole item (image, padding and label), not of the image, and the gap depends on the Windows
/// version, scaling and icon size. Guessing it left the carried picture a few pixels off the real icon, so for a
/// moment two icons showed. Here the real icon image is searched for in a screenshot of the item (template matching
/// on its opaque pixels), and the offset found on several icons is combined into one.
/// </summary>
public static class IconCalibration
{
    /// <summary>The best match of icon inside capture: the top-left where it sits, and how good it is
    /// (mean absolute colour difference per channel, 0 = perfect, 255 = worst). False if nothing usable was found.</summary>
    public static bool Find(Image capture, Image icon, out Vector2I topLeft, out double error)
    {
        topLeft = Vector2I.Zero;
        error = double.MaxValue;
        if (capture == null || icon == null) return false;
        if (capture.GetFormat() != Image.Format.Rgba8) capture.Convert(Image.Format.Rgba8);
        if (icon.GetFormat() != Image.Format.Rgba8) icon.Convert(Image.Format.Rgba8);
        int cw = capture.GetWidth(), ch = capture.GetHeight();
        int iw = icon.GetWidth(), ih = icon.GetHeight();
        if (iw < 8 || ih < 8 || iw > cw || ih > ch) return false;
        byte[] cap = capture.GetData();
        byte[] ico = icon.GetData();

        // Only clearly opaque pixels count (the screen shows them over the wallpaper unchanged), on a 2 px lattice.
        var samples = new List<int>();
        for (int y = 0; y < ih; y += 2)
        {
            for (int x = 0; x < iw; x += 2)
            {
                if (ico[(y * iw + x) * 4 + 3] >= 230) samples.Add(y * iw + x);
            }
        }
        if (samples.Count < 12) return false;

        long best = long.MaxValue;
        for (int oy = 0; oy + ih <= ch; oy++)
        {
            for (int ox = 0; ox + iw <= cw; ox++)
            {
                long sum = 0;
                foreach (int s in samples)
                {
                    int sx = s % iw, sy = s / iw;
                    int a = s * 4;
                    int b = ((oy + sy) * cw + ox + sx) * 4;
                    sum += Math.Abs(ico[a] - cap[b]) + Math.Abs(ico[a + 1] - cap[b + 1]) + Math.Abs(ico[a + 2] - cap[b + 2]);
                    if (sum >= best) break;   // already worse than the best: stop early
                }
                if (sum < best)
                {
                    best = sum;
                    topLeft = new Vector2I(ox, oy);
                }
            }
        }
        error = best / (samples.Count * 3.0);
        return true;
    }

    /// <summary>
    /// Measures the image offset (item position -> image top-left) on up to maxIcons icons and returns the offset most
    /// of them agree on. skip(rect) tells which screen rectangles must not be used (covered by Tobi, the cursor...).
    /// Null if no icon gave a confident match.
    /// </summary>
    public static Vector2I? Measure(IDesktopIcons desk, Func<Rect2I, bool> skip, int maxIcons, double maxError)
    {
        if (desk == null) return null;
        int size = desk.IconSize;
        Vector2I pitch = desk.Pitch;
        // Search area: the item's cell plus a margin, tall enough for the image (the label is below it).
        int margin = Math.Max(6, size / 6);
        var found = new List<Vector2I>();
        int tried = 0;
        for (int i = 0; i < desk.Icons.Count && tried < maxIcons; i++)
        {
            Vector2I at = desk.Icons[i].Position;
            var area = new Rect2I(at.X - margin, at.Y - margin, Math.Max(pitch.X, size) + margin * 2, size + pitch.Y / 3 + margin * 2);
            if (skip != null && skip(area)) continue;
            Image icon = desk.IconImage(i, size);
            Image shot = desk.CaptureScreen(area);
            if (icon == null || shot == null) continue;
            tried++;
            if (!Find(shot, icon, out Vector2I hit, out double error) || error > maxError) continue;
            found.Add(hit - new Vector2I(margin, margin));
        }
        if (found.Count == 0) return null;
        // The offset with the most neighbours within 1 px wins (robust against a stray match).
        Vector2I bestOffset = found[0];
        int bestVotes = -1;
        foreach (Vector2I candidate in found)
        {
            int votes = 0;
            foreach (Vector2I other in found)
            {
                if (Math.Abs(other.X - candidate.X) <= 1 && Math.Abs(other.Y - candidate.Y) <= 1) votes++;
            }
            if (votes > bestVotes)
            {
                bestVotes = votes;
                bestOffset = candidate;
            }
        }
        return bestOffset;
    }

    /// <summary>The usual place of the image when nothing could be measured: centred in the cell, near its top.</summary>
    public static Vector2I Fallback(int iconSize, Vector2I pitch) => new(Math.Max(0, (pitch.X - iconSize) / 2), 2);
}
