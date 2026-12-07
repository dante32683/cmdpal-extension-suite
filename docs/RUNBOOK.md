# Runbook

## Requirements

- Windows 11.
- .NET 9 SDK or newer.
- PowerToys v0.98.0 or newer.
- `Microsoft.CommandPalette.Extensions` SDK v0.9.260303001 or newer.

## CI Architecture Matrix

GitHub Actions cross-builds the extension projects for both `win-x64` and `win-arm64` on `windows-latest`. The hosted runner itself is x64, so the xUnit suite runs only in the x64 matrix job; attempting to execute the ARM64 test binary on that runner fails because no ARM64 `dotnet.exe` host is installed. ARM64 coverage in CI is compile/package validation, while architecture-neutral unit behavior is exercised on x64.

## Solution Build

Run the complete non-deploying repository gate before considering a change done:

```powershell
.\scripts\check.ps1
```

The gate restores with transitive vulnerability auditing, verifies formatting,
repository/package identities, UX conventions, and documentation links, then builds
with warnings treated as errors and runs the isolated x64 unit suite. It does not
register packages, start or stop extensions, or write to production application
data. Gate builds use `.artifacts/check/`, so registered `bin/` outputs may remain
locked by running extensions.

Build every project in the monorepo:

```powershell
dotnet build NpuCommandPaletteExtensions.sln -p:Platform=x64
```

The Command Palette SDK winmd currently lacks implementation metadata and can emit
packaging warning `APPX1707`. `Directory.Build.props` suppresses that external,
non-actionable warning so real packaging diagnostics remain visible.

## PowerToys Reference Checkout

The monorepo keeps an ignored sparse clone of PowerToys at:

```text
references\PowerToys
```

It is intended for local reference only. The checked-out path is `src/modules/cmdpal`, which includes Microsoft-maintained extensions such as:

```text
references\PowerToys\src\modules\cmdpal\ext\Microsoft.CmdPal.Ext.TimeDate
```

Refresh it manually when needed:

```powershell
git -C references\PowerToys pull
```

If Git reports a dubious ownership warning from the sandbox, run the refresh from the normal user shell or mark the checkout as safe for that user.

## Install And Update

Installed extensions are Release builds registered from a per-user folder outside the repo, so cleaning or rebuilding the repo never stops them:

```powershell
.\scripts\Install-Extensions.ps1                          # every packaged project
.\scripts\Install-Extensions.ps1 -Project DockExtension   # one package
```

The script builds each package as an unsigned Release MSIX into `.artifacts\install`, then stops Command Palette, the packages' COM servers, and `NpuAwakeKeeper`, extracts each MSIX to `%LOCALAPPDATA%\Programs\CmdPalExtensions\<PackageName>`, registers it with `Add-AppxPackage -Register` (Developer Mode), and restarts Command Palette if it was running. Everything is built before anything is stopped, so a failed build changes nothing.

A registration from another folder (for example an old Debug registration from `bin`) is removed with `-PreserveApplicationData` first, which keeps the package's settings. Without that switch, removing a package deletes `%LOCALAPPDATA%\Packages\<PackageFamilyName>`, whose `LocalState` holds the provider's Command Palette settings file. Data an extension writes under `%LOCALAPPDATA%` itself (Awake's `NpuTools\Awake`) is not redirected and survives an uninstall.

This is the dev loop too: change code, run the gate, run the script for the changed project, and check the result in Command Palette (AGENTS.md, Verification).

Installed packages and their processes:

| Package | Process | Providers |
|---|---|---|
| `DockExtension` | `DockExtension` | Action Center, Time Date Dock, Simple Analytics, Media Controls Dock |
| `NpuAwakeExtension` | `NpuAwakeExtension`, `NpuAwakeKeeper` | NPU Awake |
| `NpuImageEditorExtension` | `NpuImageEditorExtension` | NPU Image Editor |
| `NpuTextToolsExtension` | `NpuTextToolsExtension` | NPU Text Tools (switched off in Command Palette's settings) |

## Dock Migration (2026-12-07)

Action Center, Time Date Dock, Simple Analytics, and Media Controls were four packages and are now providers in `DockExtension`. Their provider IDs, command IDs, COM class IDs, and app-extension IDs did not change. What changed is the package family in Command Palette's Dock entries: a band's `ProviderId` is `<PackageFamilyName>!App!<AppExtensionId>`, so `TimeDateDockExtension_8wekyb3d8bbwe!App!TimeDateDock` became `DockExtension_8wekyb3d8bbwe!App!TimeDateDock`. The one-time migration:

1. Install `DockExtension`, then uninstall the four old packages with `Remove-AppxPackage`.
2. With Command Palette closed (it rewrites its settings on exit), rewrite each Dock band's `ProviderId` in `%LOCALAPPDATA%\Packages\Microsoft.CommandPalette_8wekyb3d8bbwe\LocalState\settings.json` (`DockSettings` `StartBands`, `CenterBands`, and `EndBands`) to the new family, and drop bands whose command no longer exists.
3. Copy each old package's `LocalState\*.settings.json` into `%LOCALAPPDATA%\Packages\DockExtension_8wekyb3d8bbwe\LocalState`. Only `timeDateDock.settings.json` had non-default values.

The retired extensions (Clipboard, Organize, Notes, Obsidian, Dev Toolbox) were uninstalled the same day. Clipboard's history (`%LOCALAPPDATA%\NpuClipboard`) was deleted at Dante's request, since Stash holds his real history; the others' data folders were left in place.

## Identity Change (rare — Remove-AppxPackage required)

The only case where `Remove-AppxPackage` is necessary during development is when the package `Name`, `Publisher`, or `Version` in `Package.appxmanifest` changes. Windows treats a different identity as a different package and `Add-AppxPackage -Register` will fail with `0x80073CFB` (same-version block) or a publisher mismatch error.

Procedure for an identity change: uninstall the old package with `Remove-AppxPackage` (add `-PreserveApplicationData` only if the new identity should not start fresh; the data stays under the old package family either way), then run `.\scripts\Install-Extensions.ps1 -Project <Name>`. Update any Dock bands and pins that name the old package family (see Dock Migration).

Keep all package names at `Version="0.0.1.0"` and `Publisher="CN=Microsoft Corporation, ..."` to avoid needing this. Do not bump the version for local builds.

## Awake Daemon

`NpuAwakeExtension` depends on `tools\NpuAwakeKeeper`. The Awake project adds the keeper's output as package content under `Tools\` (target `IncludeAwakeKeeper`), so both `bin` and the MSIX carry it. The keeper holds a named mutex, so only one runs per session.

Stop the daemon during development:

```powershell
Stop-Process -Name "NpuAwakeKeeper" -Force -ErrorAction SilentlyContinue
```

Awake runtime files live under:

```text
%LocalAppData%\NpuTools\Awake
```

The keeper sleeps until `state.json` changes, `stop.flag` appears, or the active override expires; it does not poll or write a heartbeat. A leftover `schedules.json` or `heartbeat.json` from older builds is ignored and safe to delete.

## Publish

Publish one extension:

```powershell
dotnet publish "src\[ExtensionName]\[ExtensionName].csproj" -p:PublishProfile=win-x64
```

Publish artifacts are per extension. GitHub releases should attach one MSIX/artifact per independently installable extension.

## Git Workflow

- The monorepo uses one `main` branch.
- Keep extension work in focused branches such as `feature/awake-schedules` or `fix/action-center-toggle`.
- Do not create long-lived per-extension branches.
- Do not commit `bin/` or `obj/`.
- Preserve imported history by keeping old repo histories merged or tagged in this monorepo; do not keep nested `.git` directories under `src/`.

Imported histories:

- The old ActionCenter repository history was merged into this monorepo.
- Simple Analytics had no `.git` repository at migration time, so only its files and docs were imported.

## Starting A New AI Agent Session

`AGENTS.md` at the repo root is the entry point for AI agents. It lists the docs in the correct read order.

To get a fresh agent fully oriented, open a new chat in this working directory and say:

```
Read the docs in the order specified in AGENTS.md before we start.
```

The agent will then read:

1. `docs/README.md` — what the repo contains
2. `docs/CONTEXT.md` — why extensions live together, key gotchas (GetItems blocking, COM lifetime)
3. `docs/ARCHITECTURE.md` — file layout, SDK primitives, async patterns
4. `docs/RUNBOOK.md` — build/deploy loop, log reading, common failures
5. `docs/CONVENTIONS.md` — naming, icons, async rules, git workflow, AI search pattern, verification steps
6. `docs/BUGS.md` — known issues and resolved bugs to avoid re-introducing
7. `docs/ROADMAP.md` — what is implemented and what is planned

After reading, the agent will know the branch naming convention, the deploy loop, how to read the log, how to verify AI features, and all established patterns. You should not need to re-explain any of this.

### Keeping docs current

The agent is only as good as the docs. When you establish a new pattern, fix a recurring mistake, or discover something non-obvious about the SDK or tooling, update the smallest relevant doc in that same session. The docs are the persistent memory across agent sessions.

---

## Reading The Log

The Command Palette host writes a rolling log at:

```text
%LocalAppData%\Microsoft\PowerToys\CmdPal\Logs\{version}\Log_{date}.log
```

`{date}` is the day the host process started, not today's date. A host left running past midnight keeps writing to the older file, so pick the file by last write time.

Read the tail in PowerShell:

```powershell
$logFile = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\PowerToys\CmdPal\Logs" -Recurse -Filter 'Log_*.log' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
Get-Content $logFile.FullName | Select-Object -Last 60
```

Or grep for extension-specific lines:

```powershell
Get-Content $logFile.FullName | Select-String -Pattern "(DockExtension|NpuAwake|error|Started|Loaded)" | Select-Object -Last 30
```

### Key patterns to look for

| Pattern | What it means |
|---|---|
| `Started extension FooExtension_... in N ms` | Extension process launched and responded to COM activation |
| `Loaded N command(s) and M band(s) from FooExtension` | Extension's `TopLevelCommands()` and `GetDockBands()` returned successfully |
| `Loaded N command(s) ... from K extension(s) in N ms` | Full palette reload completed — total counts across all extensions |
| `Failed to find band com.dziad...` | A previously pinned dock band is not available — normal during partial reloads |
| `SearchQuery TryExecuteFallbackQuery` | Host's own file-system search found nothing for the typed string — not an extension error |

### Verifying your extension loaded

After `Reload Command Palette extensions`, find your extension's load line and confirm the command count matches the length of your `TopLevelCommands()` array:

```text
Loaded 5 command(s) and 1 band(s) from NpuAwakeExtension_0.0.1.0_x64__8wekyb3d8bbwe in 63 ms
```

If the count is wrong or the line is missing, the extension process crashed during startup — check for exceptions above that line.

### Noise to ignore

**`error fast initializing CommandItemViewModel` / `COMException -2147023174 (RPC_S_SERVER_UNAVAILABLE)`** — this fires when the host tries to read a command ID from a COM server that is no longer running. It almost always comes from OTHER extensions whose processes have died (e.g. the old version of your extension that was just killed before the reload, or a different extension that is not registered in the current session). If your extension's `Loaded N command(s)` line appears cleanly and N is correct, these errors are not yours.

The reliable signal for your extension crashing is: no `Started extension` line, or an unhandled exception in the log between `Starting extension` and `Loaded`.

### Tailing the log live

To watch new entries appear during a test session:

```powershell
$log = "path\to\Log_yyyy-MM-dd.log"
$pos = (Get-Item $log).Length
Start-Sleep -Seconds 10   # do something in the palette during this window
$content = Get-Content $log -Raw
$content.Substring([int]$pos)
```

---

## Common Failures

### Extension Does Not Appear

- Confirm the extension was registered with `Add-AppxPackage -Register`.
- Run the Command Palette reload command.
- Check `%LocalAppData%\Microsoft\PowerToys\CmdPal\Logs\`.
- Verify the COM GUID in `[ExtensionName].cs` matches `Package.appxmanifest`.

### Dock Band Does Not Appear

- Confirm `GetDockBands()` returns a command item.
- Confirm the provider and dock command/page have non-empty IDs.
- Remove duplicate stale dock pins, then reload the extension.
- Confirm the PowerToys dock is enabled.

### Build Fails After Moving Projects

- Build through `NpuCommandPaletteExtensions.sln`.
- Confirm project references use the new `src/` and `tools/` paths.
- Confirm central versions are in `Directory.Packages.props`.
- Delete stale `bin/` and `obj/` folders, then rebuild.

### Dock Button Reopens Instead Of Closing

Use the state-toggle workaround. Do not rely on Win32 window detection for Windows 11 Quick Settings or other system UI.

### Build Fails With MSB3021 / MSB3027 (File Locked)

```text
error MSB3021: Unable to copy file "...NpuAwakeExtension.exe"...
The process cannot access the file because it is being used by another process.
```

A process is running from the folder being built into. Installed extensions run from `%LOCALAPPDATA%\Programs\CmdPalExtensions`, not `bin`, so this usually means an old Debug registration or a manually started copy. Stop it first:

```powershell
Stop-Process -Name "NpuAwakeExtension" -Force -ErrorAction SilentlyContinue
```

If the extension has a companion daemon (`NpuAwakeKeeper`), stop that too.

Always use PowerShell (`Stop-Process`, `Add-AppxPackage`) for process and package management on Windows — these cmdlets are not available in a bash shell.

### Testing AI Features Incrementally

AI pipeline features (`ImageDescriptionGenerator`, `OcrEngine`, `LanguageModel`) cannot be unit-tested outside the MSIX+COM context. Test them in stages:

1. **One file first.** Before triggering any bulk operation, run the same pipeline on a single file through the normal UI. Confirm the result is correct and the index or output is updated. A bug in the pipeline will surface immediately without processing hundreds of files.
2. **Check the index/output file.** For index-backed features, verify the backing file was created and contains the expected fields after the single-file test.
3. **Then bulk.** Once the single-file round-trip is confirmed, the bulk operation is just that same path repeated — run it confidently.
