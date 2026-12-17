# tobi (legacy Windows version)

This folder keeps the legacy version working until the new version (../app) reaches the same features.

Tobi is a desktop cat that roams the Windows desktop, jumps to window edges, and carries icons to shelves. The app is written in C# with Windows Forms and uses .NET Framework 4.8.

## Building

You need the **.NET desktop development** workload for Visual Studio 2022 and the **.NET Framework 4.8** targeting pack. There are no NuGet dependencies.

1. Open [tobi.csproj](tobi.csproj).
2. Select **Release** and **Any CPU**, then build the project.
3. If another Tobi is running, quit it from its panel. Then open bin\Release\tobi.exe.

Images, sounds and the wallpaper are embedded in the EXE. Alternatively, the [build.ps1](Kaynak/build.ps1) script uses the C# compiler that ships with Windows and writes tobi.exe to the project root.

## Quick test

After building, run this in PowerShell from the project root. When the test completes successfully, the exit code is 0.

~~~powershell
$test = Start-Process -FilePath .\bin\Release\tobi.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
~~~

## Desktop

Double-click Tobi to open the panel. Use **Preview shelves** to check the layout. **Put This PC on the desktop** makes the built-in Windows icon visible and applies the layout. During arrangement, the Windows wallpaper changes and auto arrange and align-to-grid are turned off. **Undo last layout** restores the icon positions and alignment settings. The wallpaper is changed separately from the Windows Personalization settings.

[Kaynak/Shelves.cs](Kaynak/Shelves.cs) manages the shelves and icon groups, [Kaynak/Office.cs](Kaynak/Office.cs) manages the wallpaper, and [Kaynak/Shell.cs](Kaynak/Shell.cs) handles Explorer interactions. Details are in the [Beni-Oku.txt](Beni-Oku.txt) file.

The wallpaper is adapted from the [AutoCAD Shelf and Desk](https://blog.miragestudio7.com/autocad-wallpaper-to-get-you-organized/3456/) drawing.
