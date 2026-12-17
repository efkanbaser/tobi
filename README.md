# tobi

A desktop cat named Tobi. Being rewritten to run on Windows and macOS.

## Folders

- **app**: New app (Godot 4.8, C#). Currently at Phase 3 (version 0.3.0): walking, paw prints, activities, poses, petting, sounds, sizes, the control panel (it opens at launch; left-click the tray icon to open it again), sleep, typing company, jumping onto windows, quiet time, a custom purr sound, random decisions, Tobi's cleaned-up voice, and a brain (needs, personality, mood of the day, daily rhythm, "Why did he do that?" window). Everything is also reachable from the tray menu (right click). The interface is English with a Turkish translation.
- **[legacy-windows](legacy-windows/README.md)**: The current fully working Windows version (.NET Framework 4.8, Windows Forms). Details are in [legacy-windows/README.md](legacy-windows/README.md).
- **[Features.txt](Features.txt)**: Tobi's features, line by line.
- **[Vision.txt](Vision.txt)**: Vision and the phase-by-phase roadmap. The status of each phase is in the PROGRESS section at the bottom.

## Running the new version (Windows)

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download). Godot 4.8 requires at least .NET 10 for C# projects.
2. Download the **Godot 4.8 .NET** edition from [godotengine.org](https://godotengine.org/download). It is a zip file; no installation is needed.
3. Open Godot and use **Import** to select `app/project.godot`.
4. Press the play button at the top right (F5). The first launch takes a few seconds to compile the C# code.

## Settings

- Default settings: [app/content/settings.json](app/content/settings.json)
- Poses and image sheets: [app/content/tobi/tobi.json](app/content/tobi/tobi.json)
- User data (position, etc.): `%APPDATA%\Tobi` on Windows, `~/Library/Application Support/Tobi` on macOS
