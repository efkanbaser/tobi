using System;
using System.Collections.Generic;

namespace Tobi;

/// <summary>One desktop icon as the tidy logic sees it. Position is the top-left corner of the icon image.</summary>
public sealed class TidyItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public bool IsThisPc { get; set; }
    public bool IsRecycleBin { get; set; }
    public IntPoint Position { get; set; }
}

public enum TidySort
{
    Kind,
    Name,
}

/// <summary>
/// Target positions for a tidied desktop. The area is cut into pitch-sized cells that run column by column,
/// top to bottom, then the next column to the right, like Windows does. A cell is used only if it fits fully
/// inside the area. Each icon's position is the top-left of its image: x = cellLeft + (pitch.X - iconSize) / 2,
/// y = cellTop + 8. Pure logic, no Godot types.
/// </summary>
public static class TidyLayout
{
    /// <summary>Gap between the top of a cell and the top of its icon.</summary>
    public const int TopMarginPx = 8;

    /// <summary>
    /// One target per item, in input order. This PC takes the first cell, the Recycle Bin takes the top-right cell,
    /// and the other icons follow This PC in grid order, sorted by <paramref name="sort"/>.
    /// Throws InvalidOperationException if the icons do not fit in the area.
    /// </summary>
    public static IntPoint[] Compute(IReadOnlyList<TidyItem> items, IntRect area, int iconSize, IntPoint pitch, TidySort sort)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (pitch.X <= 0 || pitch.Y <= 0) throw new ArgumentException("The grid pitch must be positive.", nameof(pitch));
        if (iconSize < 0) throw new ArgumentException("The icon size cannot be negative.", nameof(iconSize));

        var targets = new IntPoint[items.Count];
        if (items.Count == 0) return targets;

        int columns = Math.Max(0, area.Width) / pitch.X;
        int rows = Math.Max(0, area.Height) / pitch.Y;
        int capacity = columns * rows;
        if (items.Count > capacity) throw new InvalidOperationException("The desktop is too full to tidy up.");

        int pcIndex = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].IsThisPc) { pcIndex = i; break; }
        }

        int binIndex = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (i != pcIndex && items[i].IsRecycleBin) { binIndex = i; break; }
        }

        // Column-major cell index is column * rows + row, so the top-right cell (last column, first row) is (columns - 1) * rows.
        int binCell = -1;
        if (binIndex >= 0)
        {
            binCell = (columns - 1) * rows;
            // On a one-column desktop that cell is also the top-left one, so the Recycle Bin takes the next cell instead.
            if (pcIndex >= 0 && binCell == 0) binCell = 1;
        }

        var others = new List<int>();
        for (int i = 0; i < items.Count; i++)
        {
            if (i != pcIndex && i != binIndex) others.Add(i);
        }
        others.Sort((a, b) => CompareItems(items, a, b, sort));

        var slots = new List<int>(capacity);
        for (int cell = 0; cell < capacity; cell++)
        {
            if (cell != binCell) slots.Add(cell);
        }

        int next = 0;
        if (pcIndex >= 0) targets[pcIndex] = CellTarget(slots[next++], area, iconSize, pitch, rows);
        if (binIndex >= 0) targets[binIndex] = CellTarget(binCell, area, iconSize, pitch, rows);
        foreach (int index in others) targets[index] = CellTarget(slots[next++], area, iconSize, pitch, rows);
        return targets;
    }

    /// <summary>Indexes of the items that are more than tolerancePx away (on either axis) from their target.</summary>
    public static List<int> Pending(IReadOnlyList<TidyItem> items, IntPoint[] targets, int tolerancePx = 2)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (targets == null) throw new ArgumentNullException(nameof(targets));
        if (targets.Length != items.Count) throw new ArgumentException("There must be one target per item.", nameof(targets));
        if (tolerancePx < 0) throw new ArgumentException("The tolerance cannot be negative.", nameof(tolerancePx));

        var pending = new List<int>();
        for (int i = 0; i < items.Count; i++)
        {
            IntPoint p = items[i].Position;
            IntPoint t = targets[i];
            if (Math.Abs(p.X - t.X) > tolerancePx || Math.Abs(p.Y - t.Y) > tolerancePx) pending.Add(i);
        }
        return pending;
    }

    /// <summary>The candidate whose icon position is nearest to <paramref name="from"/>, or -1 if there are no candidates.</summary>
    public static int Nearest(IReadOnlyList<TidyItem> items, IEnumerable<int> candidates, IntPoint from)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));
        if (candidates == null) throw new ArgumentNullException(nameof(candidates));

        int best = -1;
        long bestDistance = 0;
        foreach (int index in candidates)
        {
            IntPoint p = items[index].Position;
            long dx = (long)p.X - from.X;
            long dy = (long)p.Y - from.Y;
            long distance = dx * dx + dy * dy;
            if (best < 0 || distance < bestDistance)
            {
                best = index;
                bestDistance = distance;
            }
        }
        return best;
    }

    static IntPoint CellTarget(int cell, IntRect area, int iconSize, IntPoint pitch, int rows)
    {
        int column = cell / rows;
        int row = cell % rows;
        int cellLeft = area.X + column * pitch.X;
        int cellTop = area.Y + row * pitch.Y;
        return new IntPoint(cellLeft + (pitch.X - iconSize) / 2, cellTop + TopMarginPx);
    }

    static int CompareItems(IReadOnlyList<TidyItem> items, int ia, int ib, TidySort sort)
    {
        TidyItem a = items[ia];
        TidyItem b = items[ib];
        int result = 0;
        if (sort == TidySort.Kind)
        {
            result = KindGroup(a.Kind).CompareTo(KindGroup(b.Kind));
            if (result == 0 && KindGroup(a.Kind) == 2)
            {
                result = string.Compare(a.Kind ?? "", b.Kind ?? "", StringComparison.CurrentCultureIgnoreCase);
            }
        }
        if (result == 0) result = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.CurrentCultureIgnoreCase);
        if (result == 0) result = string.CompareOrdinal(a.Id ?? "", b.Id ?? "");
        if (result == 0) result = ia.CompareTo(ib);
        return result;
    }

    /// <summary>Folders first, then .lnk shortcuts, then other kinds alphabetically, then "special" last.</summary>
    static int KindGroup(string kind)
    {
        if (string.Equals(kind, "folder", StringComparison.OrdinalIgnoreCase)) return 0;
        if (string.Equals(kind, ".lnk", StringComparison.OrdinalIgnoreCase)) return 1;
        if (string.Equals(kind, "special", StringComparison.OrdinalIgnoreCase)) return 3;
        return 2;
    }
}
