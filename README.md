# Zipify

A native Windows archiving application (WPF / .NET) in the spirit of WinRAR / 7-Zip,
with a built-in, honest password-recovery utility for archives **you own**.

> Status: **Phase 1 + Phase 2 engines complete and tested; WPF UI built.**
> Archiving (create/list/extract/test, AES-256 ZIP & 7z, split volumes) and the password-recovery
> engine (dictionary/mask, multi-threaded, pause/resume, session save/restore) work and are covered
> by the test suite. The WPF app wires both engines with MVVM + DI.

## Solution layout

```
Zipify.slnx
├─ Directory.Build.props          # shared build settings (TargetFramework, nullable, etc.)
├─ src/
│  ├─ Zipify.Core/              # archive abstraction layer — no UI deps
│  │  ├─ Abstractions/            # IArchiveService, IArchiveServiceProvider, IConflictResolver
│  │  ├─ Models/                  # enums, ArchiveEntry/Info, Create/ExtractOptions, SourceItem, TestResult, FormatCapabilities
│  │  ├─ Progress/                # ArchiveProgress (speed/ETA reporting)
│  │  └─ ArchiveExceptions.cs
│  ├─ Zipify.Recovery/          # password-recovery engine — no UI deps, offline only
│  │  ├─ Abstractions/            # ICandidateGenerator, IPasswordVerifier, IRecoveryEngine (+ pause/session)
│  │  ├─ Models/                  # AttackConfig, RecoveryProgress/Result, RecoverySession
│  │  └─ DESIGN_NOTES.md          # honesty + offline-only constraints (read before extending)
│  └─ Zipify.App/               # WPF GUI (MVVM, CommunityToolkit.Mvvm) — binds to the two libs via DI
└─ tests/
   └─ Zipify.Tests/             # xUnit tests for Core round-trips and Recovery generators
```

Dependency direction: `App → {Core, Recovery}`, `Recovery → Core`. The libraries never
reference WPF.

## Build

Requires the **.NET 10 SDK** (the Windows Desktop workload for the WPF app).

```powershell
dotnet build Zipify.slnx
dotnet test  Zipify.slnx
```

Run the app directly:

```powershell
dotnet run --project src/Zipify.App
```

## Packaging & installer

The installer is an [Inno Setup](https://jrsoftware.org/isdl.php) script. Build it with:

```powershell
pwsh installer/build-installer.ps1
```

This publishes a **self-contained x64** build to `artifacts/publish` (bundling the .NET runtime
and the native `x64/7z.dll`), then — if Inno Setup is installed — compiles
`installer/Zipify.iss` into `artifacts/installer/Zipify-Setup-<version>-x64.exe`. If Inno
Setup is absent, the script stops after publishing and prints the download link.

The installer targets **x64 Windows 10/11** and registers **shell context-menu** entries
(enabled by an optional task, so defaults are not hijacked):

| Target | Menu entries | Command |
|--------|--------------|---------|
| `.zip .7z .rar .tar .gz .bz2 .xz .iso` | Open with Zipify · Extract here · Extract to subfolder | `Zipify.App.exe [--extract-here\|--extract-to] "%1"` |
| Any file / folder | Add to Zipify archive… | `Zipify.App.exe --add "%1"` |

Verbs are added under `SystemFileAssociations` so they appear in the right-click menu **without**
changing each type's default handler. Uninstalling removes all keys (`uninsdeletekey`).

### Command-line interface
`Zipify.App.exe` accepts: a bare archive path (open & browse), `--extract-here <archive>`,
`--extract-to <archive>` (into a subfolder named after the archive), and `--add <paths…>`.

## Dependencies

| Package                                  | Project   | Purpose                                      |
|------------------------------------------|-----------|----------------------------------------------|
| SharpCompress                            | Core      | Read RAR/7z/ZIP/TAR/GZ/BZ2/XZ; write ZIP/TAR/GZ |
| CommunityToolkit.Mvvm                    | App       | MVVM (ObservableObject, RelayCommand)        |
| Microsoft.Extensions.DependencyInjection | App       | DI container wiring services to the two libs |
| xUnit                                    | Tests     | Unit tests                                   |

**7z creation with strong AES**, **AES-256 ZIP creation**, and **split volumes** are provided by a
bundled native `7z.dll` behind the same `IArchiveService` (via the `SharpSevenZip` wrapper +
`7z.libs`). Reads of every format, and unencrypted ZIP/TAR/GZip creation, use SharpCompress. The
native `x64/7z.dll` is copied into the app output and shipped by the installer.

## Important constraints

- **No RAR creation.** The RAR compression format is proprietary and licensed only to RARLAB.
  Zipify can **extract** RAR but will **only create** open formats (ZIP, 7z, TAR, GZip).
  This is enforced in code: `ArchiveFormat.Rar` reports `CanCreate = false`, and the format is
  absent from the "New archive" picker.
- **Password recovery is for your own archives.** It works purely by **guessing** (dictionary /
  mask / brute force). There is **no decryption backdoor** and **no key extraction** — strong
  AES-256 passwords are expected to be **unrecoverable**. The tool says so plainly.
- **The recovery module is fully offline.** No network calls; nothing (archives, candidates,
  found passwords, session files) is ever sent anywhere. See
  [`src/Zipify.Recovery/DESIGN_NOTES.md`](src/Zipify.Recovery/DESIGN_NOTES.md).
