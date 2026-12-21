using System;
using System.Collections.Generic;
using System.IO;
using Tobi;

internal static class Program
{
    static int passed;
    static int failed;

    static readonly IntRect Area = new IntRect(0, 0, 400, 300);
    static readonly IntPoint Pitch = new IntPoint(76, 90);
    const int IconSize = 48;

    static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "tobi-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Run("grid order is column-major", GridOrder);
            Run("This PC takes the first cell", ThisPcFirstCell);
            Run("Recycle Bin takes the top-right cell", RecycleBinTopRight);
            Run("Recycle Bin cell is skipped for other icons", RecycleBinCellSkipped);
            Run("Kind sort groups and order", KindSortGroups);
            Run("Name sort ignores kind and case", NameSort);
            Run("too full throws", TooFull);
            Run("Pending respects tolerance", PendingTolerance);
            Run("Nearest picks the closest candidate", NearestPicksClosest);
            Run("LayoutStore round trip", () => LayoutStoreRoundTrip(root));
            Run("LayoutStore rejects invalid names", () => LayoutStoreInvalidNames(root));
            Run("LayoutStore missing file returns null", () => LayoutStoreMissing(root));
            Run("LayoutStore unreadable file returns null", () => LayoutStoreUnreadable(root));
            Run("LayoutStore designed layout save and load", () => LayoutStoreDesigned(root));
            Run("Apply keeps unknown icons in place", ApplyKeepsUnknown);
            Run("Capture copies icons, flags and time", CaptureCopies);
            Run("PlaceLibrary loads valid and skips invalid", () => PlaceLoad(root));
            Run("Place instances save and load", () => InstancesRoundTrip(root));
            Run("Anchor maps 0-1 to the area", AnchorMaps);
            Run("NearestOfType picks the nearest of a type", NearestOfTypeTest);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (Exception) { }
        }

        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    static void Check(bool condition, string name)
    {
        if (condition) passed++; else failed++;
        Console.WriteLine((condition ? "PASS  " : "FAIL  ") + name);
    }

    static void Run(string name, Action test)
    {
        try
        {
            test();
        }
        catch (Exception e)
        {
            Check(false, name + " (threw " + e.GetType().Name + ": " + e.Message + ")");
        }
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (Exception e)
        {
            return e is T;
        }
    }

    static TidyItem Item(string id, string name, string kind = "file", bool pc = false, bool bin = false, int x = 0, int y = 0)
    {
        return new TidyItem
        {
            Id = id,
            Name = name,
            Kind = kind,
            IsThisPc = pc,
            IsRecycleBin = bin,
            Position = new IntPoint(x, y),
        };
    }

    /// <summary>Expected target for a cell: icon left = cell left + 14, icon top = cell top + 8.</summary>
    static IntPoint Cell(int column, int row) => new IntPoint(column * 76 + 14, row * 90 + 8);

    static IntPoint[] Tidy(List<TidyItem> items, TidySort sort) => TidyLayout.Compute(items, Area, IconSize, Pitch, sort);

    static void GridOrder()
    {
        var items = new List<TidyItem> { Item("d", "d"), Item("c", "c"), Item("b", "b"), Item("a", "a") };
        IntPoint[] t = Tidy(items, TidySort.Name);
        Check(t[3] == Cell(0, 0), "grid: first name in order takes the top-left cell");
        Check(t[2] == Cell(0, 1), "grid: second name goes one row down in the same column");
        Check(t[1] == Cell(0, 2), "grid: third name goes to the bottom of the column");
        Check(t[0] == Cell(1, 0), "grid: fourth name starts the next column at the top");
    }

    static void ThisPcFirstCell()
    {
        var items = new List<TidyItem> { Item("x", "x"), Item("pc", "This PC", "special", pc: true), Item("y", "y") };
        IntPoint[] t = Tidy(items, TidySort.Kind);
        Check(t[1] == Cell(0, 0), "This PC: goes to the top-left cell");
        Check(t[0] != Cell(0, 0) && t[2] != Cell(0, 0), "This PC: no other icon shares its cell");
    }

    static void RecycleBinTopRight()
    {
        var items = new List<TidyItem>
        {
            Item("pc", "This PC", "special", pc: true),
            Item("bin", "Recycle Bin", "special", bin: true),
            Item("a", "a"),
            Item("b", "b"),
        };
        IntPoint[] t = Tidy(items, TidySort.Name);
        Check(t[1] == Cell(4, 0), "Recycle Bin: top-right cell (last full column, first row)");
        Check(t[0] == Cell(0, 0), "Recycle Bin: This PC still in the first cell");
        Check(t[2] != Cell(4, 0) && t[3] != Cell(4, 0), "Recycle Bin: its cell is not given to other icons");
    }

    static void RecycleBinCellSkipped()
    {
        var items = new List<TidyItem>
        {
            Item("pc", "This PC", "special", pc: true),
            Item("bin", "Recycle Bin", "special", bin: true),
        };
        for (int i = 0; i < 12; i++)
        {
            string name = "n" + i.ToString("D2");
            items.Add(Item(name, name));
        }
        IntPoint[] t = Tidy(items, TidySort.Name);
        Check(new HashSet<IntPoint>(t).Count == t.Length, "bin skip: all 14 icons get different cells");

        int hits = 0;
        foreach (IntPoint p in t)
        {
            if (p == Cell(4, 0)) hits++;
        }
        Check(hits == 1, "bin skip: only the Recycle Bin uses the top-right cell");
    }

    static void KindSortGroups()
    {
        var items = new List<TidyItem>
        {
            Item("a", "Notes", "txt"),
            Item("b", "Projects", "folder"),
            Item("c", "Chrome", ".lnk"),
            Item("d", "Control", "special"),
            Item("e", "Archive", "folder"),
            Item("f", "Report", "pdf"),
        };
        IntPoint[] t = Tidy(items, TidySort.Kind);
        Check(t[4] == Cell(0, 0), "Kind sort: first folder (Archive) comes first");
        Check(t[1] == Cell(0, 1), "Kind sort: second folder (Projects) follows");
        Check(t[2] == Cell(0, 2), "Kind sort: .lnk shortcuts come after folders");
        Check(t[5] == Cell(1, 0), "Kind sort: other kinds alphabetical (pdf before txt)");
        Check(t[0] == Cell(1, 1), "Kind sort: txt after pdf");
        Check(t[3] == Cell(1, 2), "Kind sort: special comes last");
    }

    static void NameSort()
    {
        var items = new List<TidyItem> { Item("b", "Banana", "folder"), Item("a", "apple", "txt"), Item("c", "cherry", "pdf") };
        IntPoint[] t = Tidy(items, TidySort.Name);
        Check(t[1] == Cell(0, 0), "Name sort: apple first (case-insensitive, kind ignored)");
        Check(t[0] == Cell(0, 1), "Name sort: Banana second");
        Check(t[2] == Cell(0, 2), "Name sort: cherry third");
    }

    static void TooFull()
    {
        var two = new List<TidyItem> { Item("a", "a"), Item("b", "b") };
        var one = new List<TidyItem> { Item("a", "a") };
        var small = new IntRect(0, 0, 100, 100);

        string message = null;
        try
        {
            TidyLayout.Compute(two, small, IconSize, Pitch, TidySort.Kind);
        }
        catch (InvalidOperationException e)
        {
            message = e.Message;
        }
        Check(message == "The desktop is too full to tidy up.", "too full: two icons in a one-cell area throw");
        Check(TidyLayout.Compute(one, small, IconSize, Pitch, TidySort.Kind).Length == 1, "too full: one icon fits the one-cell area");
    }

    static void PendingTolerance()
    {
        var items = new List<TidyItem>
        {
            Item("a", "a", x: 10, y: 10),
            Item("b", "b", x: 12, y: 10),
            Item("c", "c", x: 13, y: 10),
            Item("d", "d", x: 10, y: 20),
        };
        var targets = new[] { new IntPoint(10, 10), new IntPoint(10, 10), new IntPoint(10, 10), new IntPoint(10, 10) };

        List<int> pending = TidyLayout.Pending(items, targets);
        Check(pending.Count == 2 && pending[0] == 2 && pending[1] == 3, "Pending: 2 px off is fine, 3 px and 10 px off are pending");
        Check(TidyLayout.Pending(items, targets, 0).Count == 3, "Pending: tolerance 0 also flags the 2 px icon");
    }

    static void NearestPicksClosest()
    {
        var items = new List<TidyItem> { Item("a", "a", x: 0, y: 0), Item("b", "b", x: 100, y: 0), Item("c", "c", x: 50, y: 50) };
        Check(TidyLayout.Nearest(items, new[] { 0, 2 }, new IntPoint(90, 0)) == 2, "Nearest: picks the closer of two candidates");
        Check(TidyLayout.Nearest(items, new[] { 0, 1 }, new IntPoint(90, 0)) == 1, "Nearest: picks index 1 when it is closer");
        Check(TidyLayout.Nearest(items, new int[0], new IntPoint(0, 0)) == -1, "Nearest: -1 when there are no candidates");
    }

    static void LayoutStoreRoundTrip(string root)
    {
        string folder = Path.Combine(root, "store");
        var store = new LayoutStore(folder);
        var layout = new SavedLayout { SavedAtUtc = "2026-12-17T08:30:00.0000000Z", LayoutFlags = 7 };
        layout.Icons.Add(new SavedIcon { Id = "a.lnk", X = 14, Y = 8 });
        layout.Icons.Add(new SavedIcon { Id = "Recycle Bin", X = 318, Y = 8 });
        store.Save("first", layout);

        Check(store.Exists("first"), "store: saved file exists");
        Check(!store.Exists("last"), "store: other names do not exist");
        Check(File.Exists(Path.Combine(folder, "layout-first.json")), "store: file is named layout-first.json");

        SavedLayout loaded = store.Load("first");
        Check(loaded != null && loaded.LayoutFlags == 7 && loaded.SavedAtUtc == layout.SavedAtUtc, "store: round trip keeps time and flags");
        Check(loaded != null && loaded.Icons.Count == 2 && loaded.Icons[1].Id == "Recycle Bin" && loaded.Icons[1].X == 318 && loaded.Icons[1].Y == 8,
            "store: round trip keeps icons");

        layout.LayoutFlags = 8;
        store.Save("first", layout);
        SavedLayout overwritten = store.Load("first");
        Check(overwritten != null && overwritten.LayoutFlags == 8, "store: saving again overwrites the file");
        Check(!File.Exists(Path.Combine(folder, "layout-first.json.tmp")), "store: no temp file left behind");
    }

    static void LayoutStoreInvalidNames(string root)
    {
        var store = new LayoutStore(Path.Combine(root, "names"));
        Check(Throws<ArgumentException>(() => store.Save("bogus", new SavedLayout())), "store: Save rejects an unknown name");
        Check(Throws<ArgumentException>(() => store.Load("bogus")), "store: Load rejects an unknown name");
    }

    static void LayoutStoreDesigned(string root)
    {
        var store = new LayoutStore(Path.Combine(root, "designed"));
        Check(!store.Exists("designed"), "designed: missing before saving");
        var layout = new SavedLayout { SavedAtUtc = "2026-12-17T09:00:00.0000000Z", LayoutFlags = 0 };
        layout.Icons.Add(new SavedIcon { Id = "Recycle Bin", X = 900, Y = 8 });
        store.Save("designed", layout);
        Check(store.Exists("designed"), "designed: saved file exists");
        Check(File.Exists(Path.Combine(root, "designed", "layout-designed.json")), "designed: file is named layout-designed.json");
        SavedLayout loaded = store.Load("designed");
        Check(loaded != null && loaded.Icons.Count == 1 && loaded.Icons[0].Id == "Recycle Bin" && loaded.Icons[0].X == 900,
            "designed: round trip keeps the icon");
        Check(!store.Exists("first") && !store.Exists("last"), "designed: other names are unaffected");
    }

    static void LayoutStoreMissing(string root)
    {
        var store = new LayoutStore(Path.Combine(root, "missing"));
        Check(store.Load("last") == null, "store: missing file loads as null");
        Check(!store.Exists("last"), "store: missing file does not exist");
    }

    static void LayoutStoreUnreadable(string root)
    {
        string folder = Path.Combine(root, "unreadable");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "layout-remembered.json"), "{ broken");
        var store = new LayoutStore(folder);
        Check(store.Load("remembered") == null, "store: unreadable file loads as null");
    }

    static void ApplyKeepsUnknown()
    {
        var items = new List<TidyItem> { Item("a", "a", x: 1, y: 1), Item("b", "b", x: 7, y: 7) };
        var layout = new SavedLayout();
        layout.Icons.Add(new SavedIcon { Id = "a", X = 5, Y = 6 });
        IntPoint[] t = LayoutStore.Apply(layout, items);
        Check(t[0] == new IntPoint(5, 6), "Apply: saved icon goes to its saved position");
        Check(t[1] == new IntPoint(7, 7), "Apply: icon not in the layout stays where it is");
    }

    static void CaptureCopies()
    {
        var items = new List<TidyItem> { Item("a", "a", x: 1, y: 2), Item("b", "b", x: 3, y: 4) };
        SavedLayout layout = LayoutStore.Capture(items, 3u, new DateTime(2026, 12, 17, 8, 30, 0, DateTimeKind.Utc));
        Check(layout.Icons.Count == 2, "Capture: one saved icon per item");
        Check(layout.Icons[1].Id == "b" && layout.Icons[1].X == 3 && layout.Icons[1].Y == 4, "Capture: icon id and position copied");
        Check(layout.LayoutFlags == 3u, "Capture: flags copied");
        Check(layout.SavedAtUtc.StartsWith("2026-12-17T08:30:00", StringComparison.Ordinal), "Capture: time stored in UTC");
    }

    static void PlaceLoad(string root)
    {
        string folder = Path.Combine(root, "places");
        Directory.CreateDirectory(Path.Combine(folder, "bowl"));
        Directory.CreateDirectory(Path.Combine(folder, "broken"));
        Directory.CreateDirectory(Path.Combine(folder, "badspot"));

        File.WriteAllText(Path.Combine(folder, "bowl", "place.json"), @"{
  // a bowl
  ""type"": ""bowl"",
  ""image"": ""bowl.png"",
  ""width"": 1.0,
  ""height"": 0.5,
  ""spots"": [
    { ""kind"": ""sit"", ""x"": 0, ""y"": -0.2 },
    { ""kind"": ""stand"", ""x"": 0.6, ""y"": 0, },
  ],
  ""states"": [""empty"", ""full""],
}");
        File.WriteAllText(Path.Combine(folder, "broken", "place.json"), "{ not json");
        File.WriteAllText(Path.Combine(folder, "badspot", "place.json"),
            @"{ ""type"": ""table"", ""image"": ""t.png"", ""width"": 2, ""height"": 1, ""spots"": [{ ""kind"": ""fly"", ""x"": 0, ""y"": 0 }] }");

        List<string> errors;
        Dictionary<string, PlaceDefinition> defs = PlaceLibrary.LoadDefinitions(folder, out errors);
        Check(defs.Count == 1 && defs.ContainsKey("bowl"), "places: only the valid bowl is loaded");
        Check(errors.Count == 2, "places: the broken and the bad-spot files are reported");
        Check(defs.ContainsKey("bowl") && defs["bowl"].Width == 1.0 && defs["bowl"].Height == 0.5, "places: size read from place.json");
        Check(defs.ContainsKey("bowl") && defs["bowl"].Spots.Count == 2 && defs["bowl"].Spots[0].Kind == "sit", "places: spots read in order");
        Check(defs.ContainsKey("bowl") && defs["bowl"].States.Count == 2, "places: states read");
        Check(PlaceLibrary.LoadDefinitions(Path.Combine(root, "no-such-folder")).Count == 0, "places: missing folder gives no definitions");
    }

    static void InstancesRoundTrip(string root)
    {
        string file = Path.Combine(root, "instances", "places.json");
        var list = new List<PlaceInstance>
        {
            new PlaceInstance { Id = "bowl-1", Type = "bowl", Screen = 0, RX = 0.25, RY = 0.75, State = "full" },
            new PlaceInstance { Id = "bed-1", Type = "bed", Screen = 1, RX = 0.5, RY = 0.9, State = "" },
        };
        PlaceLibrary.SaveInstances(file, list);

        List<PlaceInstance> back = PlaceLibrary.LoadInstances(file);
        Check(back.Count == 2 && back[0].Id == "bowl-1" && back[0].RX == 0.25 && back[0].RY == 0.75 && back[0].State == "full",
            "instances: round trip keeps values");
        Check(back.Count == 2 && back[1].Screen == 1 && back[1].Type == "bed", "instances: round trip keeps the second instance");
        Check(PlaceLibrary.LoadInstances(Path.Combine(root, "nothing.json")).Count == 0, "instances: missing file gives an empty list");
    }

    static void AnchorMaps()
    {
        var area = new IntRect(100, 50, 400, 200);
        var corner = new PlaceInstance { RX = 0, RY = 0 };
        var far = new PlaceInstance { RX = 1, RY = 1 };
        var middle = new PlaceInstance { RX = 0.5, RY = 0.25 };
        Check(PlaceLibrary.Anchor(corner, area) == new IntPoint(100, 50), "Anchor: 0,0 is the top-left of the area");
        Check(PlaceLibrary.Anchor(far, area) == new IntPoint(500, 250), "Anchor: 1,1 is the bottom-right of the area");
        Check(PlaceLibrary.Anchor(middle, area) == new IntPoint(300, 100), "Anchor: 0.5,0.25 maps inside the area");
    }

    static void NearestOfTypeTest()
    {
        var area = new IntRect(100, 50, 400, 200);
        var all = new List<PlaceInstance>
        {
            new PlaceInstance { Id = "bowl-a", Type = "bowl", RX = 0, RY = 0 },
            new PlaceInstance { Id = "bowl-b", Type = "bowl", RX = 1, RY = 1 },
            new PlaceInstance { Id = "bed", Type = "bed", RX = 0.5, RY = 0.5 },
        };
        Func<PlaceInstance, IntPoint> anchorOf = p => PlaceLibrary.Anchor(p, area);

        PlaceInstance near = PlaceLibrary.NearestOfType(all, "bowl", anchorOf, new IntPoint(0, 0));
        Check(near != null && near.Id == "bowl-a", "NearestOfType: nearest bowl to the top-left is bowl-a");

        near = PlaceLibrary.NearestOfType(all, "bowl", anchorOf, new IntPoint(480, 240));
        Check(near != null && near.Id == "bowl-b", "NearestOfType: nearest bowl to the bottom-right is bowl-b");

        Check(PlaceLibrary.NearestOfType(all, "toy", anchorOf, new IntPoint(0, 0)) == null, "NearestOfType: null when no instance of the type exists");
    }
}
