# Command Palette Extensions

A Windows-focused monorepo of PowerToys Command Palette extensions: the Dock package (Action Center, time and date, system analytics, and media controls in one process), NPU Awake, and NPU-backed image and text tools.

Start with the [documentation hub](docs/README.md). The canonical architecture, SDK constraints, development workflow, conventions, known risks, and roadmap live under `docs/`.

## Verify the repository

The local gate is read-only with respect to package registration and user data:

```powershell
./scripts/check.ps1
```

It checks formatting, package and provider identities, Command Palette UX conventions, documentation links, transitive NuGet vulnerabilities, the full x64 build, and unit tests. Build output goes under `.artifacts/`, so installed extensions can remain running. Installing the extensions (Release builds registered from `%LOCALAPPDATA%\Programs\CmdPalExtensions`) is a separate step: `./scripts/Install-Extensions.ps1`, documented in the [runbook](docs/RUNBOOK.md#install-and-update).

## Repository shape

- `src/` — extension projects, the Dock host, shared code, and tests
- `tools/` — developer linting and the Awake companion process
- `scripts/` — the repository gate and the install script
- `docs/` — authoritative engineering and operational documentation
- `references/` — ignored upstream checkouts used to verify Command Palette SDK patterns

Each provider keeps a unique app-extension ID, COM class ID, and provider ID, and each package a unique identity. See [Architecture](docs/ARCHITECTURE.md) before adding or copying a project.

## Third-party code

`src/MediaControlsExtension` is a modified port of [Media Controls Extension](https://github.com/jiripolasek/MediaControlsExtension) by Jiří Polášek. That folder stays under the Apache License 2.0; see its `LICENSE.txt` and `NOTICE.md`. The rest of the repository is under the MIT license in `LICENSE`.
