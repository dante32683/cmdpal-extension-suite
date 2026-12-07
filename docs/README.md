# Documentation Hub

This repository is the monorepo for local PowerToys Command Palette extensions. Each extension remains its own MSIX package with its own provider ID, COM class GUID, package identity, and install/uninstall lifecycle.

The repo-level docs are the authoritative standards for all extensions in this workspace.

## Read Order

1. `CONTEXT.md` - what this monorepo is and why the extensions live together.
2. `ARCHITECTURE.md` - layout, SDK primitives, project structure, and shared patterns.
3. `RUNBOOK.md` - build, deploy, reload, publish, and git workflow.
4. `CONVENTIONS.md` - coding, naming, UX, settings, icons, services, and docs standards.
5. `BUGS.md` - active issue ledger and known risks.
6. `ROADMAP.md` - what is installed, what was retired, and planned work.


## Current Extension Projects

Four packages are installed. `DockExtension` hosts four providers in one process.

- `src/DockExtension` - the Dock package: one COM server process hosting the four provider libraries below.
  - `src/ActionCenterExtension` - Quick Settings and Virtual Desktop dock bands.
  - `src/TimeDateDockExtension` - configurable time and date dock buttons that open Notification Center.
  - `src/SimpleAnalyticsExtension` - battery, Wi-Fi, and CPU dock bands.
  - `src/MediaControlsExtension` - media playback dock controls (Apache-2.0 port).
- `src/NpuAwakeExtension` - NPU Awake: toggle, Awake For, Awake Until, dashboard, and Dock band; packages `tools/NpuAwakeKeeper`.
- `src/NpuImageEditorExtension` - NPU Image Editor: OCR, background removal, upscale. Planned to move into Windowsill (Flip).
- `src/NpuTextToolsExtension` - NPU Text Tools: six AI rewrite modes via Phi. Installed but switched off in Command Palette.
- `src/NpuTools.Shared` - shared helpers (`AtomicFile`, `NpuPaths`), assets, and app manifest.
- `tools/NpuAwakeKeeper` - companion daemon packaged by `NpuAwakeExtension`.

Retired on 2026-12-07 and kept only in Git history: Clipboard (and its keeper), Organize (and its keeper), Notes, Obsidian, and Dev Toolbox. Windowsill's Stash and Glimpse replaced Clipboard and Organize; the others had no use. Their entries in `BUGS.md` stay as history.

## Extension-Specific Notes

Imported project docs live under `docs/extensions/`. Treat them as historical or extension-specific notes unless a root canonical doc points to them.

- `docs/extensions/action-center`
- `docs/extensions/simple-analytics`

## Local Reference Checkouts

- `references/PowerToys` - ignored sparse clone of `microsoft/PowerToys`, checked out to `src/modules/cmdpal`. Use it as the first source for fully correct Command Palette extension syntax and SDK usage examples.
- `references/MediaControlsExtension` - ignored clone of `jiripolasek/MediaControlsExtension`, used as the source reference for the local media-controls port.

## Planning Documents

- `RAYCAST_MIGRATION_PLAN.md` - the finished migration plan for Raycast tools, kept as history; several extensions it describes are retired.
- `docs/ephemeral-plans/` - ignored local planning notes for future agents on this machine. These files are intentionally excluded from git and are not authoritative unless copied into canonical docs.

## Authority Levels

- Canonical: `ARCHITECTURE.md`, `RUNBOOK.md`, `CONVENTIONS.md`
- Operational: `BUGS.md`, `ROADMAP.md`
- Historical/reference: `docs/extensions/*`, copied PDFs, old extension docs, `references/PowerToys`
