# Roadmap

Every extension is a local, sideloaded build at package version 0.0.1.0, installed with `scripts/Install-Extensions.ps1`. None is published to the Microsoft Store or WinGet.

## Installed

| Package | Provider | What it does | State |
|---|---|---|---|
| DockExtension | Action Center | Quick Settings button; Virtual Desktop band with the active desktop's name | In daily use on the Dock |
| DockExtension | Time Date Dock | Time and date buttons that open Notification Center | In daily use on the Dock |
| DockExtension | Simple Analytics | Battery, Wi-Fi, and CPU bands | Battery and Wi-Fi on the Dock |
| DockExtension | Media Controls Dock | Now playing, playback, session, and volume controls | In daily use on the Dock |
| NpuAwakeExtension | NPU Awake | Toggle, Awake For, Awake Until, Let Sleep, dashboard, Dock band, and the keeper | In daily use; keeps the laptop awake |
| NpuImageEditorExtension | NPU Image Editor | OCR, background removal, 2×/4×/8× super-resolution | Kept until Windowsill's Flip takes these over as right-click actions |
| NpuTextToolsExtension | NPU Text Tools | Six Phi rewrite modes, Quick Rewrite, selection diagnostics | Installed but switched off in Command Palette |

## Retired (2026-12-07)

Removed after an inventory of what is actually used; the code is in Git history before commit `b35860f`.

- NPU Clipboard and its keeper: replaced by Windowsill's Stash.
- NPU Organize and its keeper: replaced by Windowsill's Glimpse; the renamer had been paused since Glimpse took over screenshots.
- NPU Notes, NPU Obsidian, and NPU Dev Toolbox: no recorded use.
- From NPU Awake: Smart Awake (the Phi natural-language mode) and schedules.

## Tests

`NpuTools.Tests` (xUnit) covers production logic that needs no Command Palette host: Awake JSON and time parsing, text-rewrite prompts, the virtual desktop reader and dock labels, and `AtomicFile`. Tests use isolated temporary storage and run in `./scripts/check.ps1`.

## Next Work

- Keep the `scripts/check.ps1` gate and the x64/ARM64 CI build matrix green.
- Move Image Editor's operations into Windowsill (Flip), then retire it here.
- Consider hosting Awake, Image Editor, and Text Tools in a shared process the way `DockExtension` hosts the Dock providers, if their memory starts to matter.
