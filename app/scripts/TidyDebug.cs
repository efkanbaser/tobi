using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>
/// Writes user://tidy-debug.json (overwritten each time): the screens, the icon grid and every icon as Windows
/// reported it, with the targets when a tidy starts. Used to find out why icons ended up in the wrong places.
/// Failing to write it never stops the tidy or the designer.
/// </summary>
public static class TidyDebug
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static void Write(string reason, IDesktopIcons desk, IReadOnlyList<TidyItem> items, IntPoint[] targets)
    {
        try
        {
            var screens = new List<object>();
            int primary = DisplayServer.GetPrimaryScreen();
            int count = DisplayServer.GetScreenCount();
            for (int i = 0; i < count; i++)
            {
                Vector2I position = DisplayServer.ScreenGetPosition(i);
                Vector2I size = DisplayServer.ScreenGetSize(i);
                Rect2I usable = DisplayServer.ScreenGetUsableRect(i);
                screens.Add(new
                {
                    index = i,
                    primary = i == primary,
                    position = new { x = position.X, y = position.Y },
                    size = new { width = size.X, height = size.Y },
                    usable = new { x = usable.Position.X, y = usable.Position.Y, width = usable.Size.X, height = usable.Size.Y },
                    dpi = DisplayServer.ScreenGetDpi(i),
                });
            }

            var icons = new List<object>();
            for (int i = 0; i < items.Count; i++)
            {
                TidyItem item = items[i];
                object target = targets == null ? null : new { x = targets[i].X, y = targets[i].Y };
                icons.Add(new
                {
                    index = i,
                    id = item.Id,
                    name = item.Name,
                    kind = item.Kind,
                    position = new { x = item.Position.X, y = item.Position.Y },
                    target,
                });
            }

            Rect2I area = desk.IconArea;
            var record = new
            {
                utcTime = DateTime.UtcNow.ToString("O"),
                reason,
                primaryScreen = primary,
                screens,
                iconSize = desk.IconSize,
                pitch = new { x = desk.Pitch.X, y = desk.Pitch.Y },
                iconArea = new { x = area.Position.X, y = area.Position.Y, width = area.Size.X, height = area.Size.Y },
                iconCount = items.Count,
                icons,
            };
            string path = ProjectSettings.GlobalizePath("user://tidy-debug.json");
            File.WriteAllText(path, JsonSerializer.Serialize(record, Options), new UTF8Encoding(false));
        }
        catch (Exception error)
        {
            GD.PushWarning($"Tidy debug file could not be written: {error.Message}");
        }
    }
}
