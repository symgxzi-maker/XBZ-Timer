# XBZ Timer

A tiny countdown timer that lives on your taskbar button.

* **Taskbar badge** – minutes left (seconds in the final minute, `!` when done)
* **Taskbar progress bar** – fills as time passes; yellow = paused, red = finished
* **Thumbnail buttons** – hover the taskbar icon for Start/Pause and Reset
* **Alarm** – sound + flashing taskbar button until you click the window
* Hover the taskbar icon to read the remaining time in the title

Shortcuts: `Space` start/pause, `Esc` reset, `Enter` in the box = start custom time.

## Build XBZ-Timer.exe
Double-click `build.bat` (needs the .NET 10 SDK: `winget install Microsoft.DotNet.SDK.10`).
Output: `dist\XBZ-Timer.exe` – single file, no runtime needed (~70 MB).

Want it ~200 KB instead? Run:
`dotnet publish -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o dist`
(then the PC needs the .NET Desktop Runtime).

No SDK? Push this folder to a GitHub repo – the included Action builds the exe for you.
