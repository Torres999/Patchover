<p align="center">
  <img src="docs/icon.png" width="96" alt="Patchover icon" />
</p>

<p align="center">
  <b>Preview a folder overwrite, then write only the files that changed.</b><br />
  Extra files in the destination stay. Replaced files are kept in a history folder next to the destination.
</p>

<p align="center">
  <a href="https://github.com/Torres999/Patchover"><b>GitHub</b></a> ·
  <a href="#install"><b>Install</b></a> ·
  <a href="#graphical-interface">Graphical interface</a> ·
  <a href="#command-line">Command line</a> ·
  <a href="#development">Development</a>
</p>

<p align="center">
  <a href="LICENSE"><img src="docs/badges/license.svg" alt="License: GPL-3.0-or-later" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="docs/badges/dotnet.svg" alt=".NET 10" /></a>
  <a href="#requirements"><img src="docs/badges/platform.svg" alt="Platform: macOS 15+" /></a>
  <img src="docs/badges/status.svg" alt="Status: v0.2" />
</p>

<p align="center">
  <b>English</b> ·
  <a href="README.zh-CN.md">简体中文</a>
</p>

<table>
  <tr>
    <td width="33%" valign="top">
      <b>Preview first</b><br />
      Choose a new folder and an old folder, compare them, and confirm before anything is written.
    </td>
    <td width="33%" valign="top">
      <b>Keep what should stay</b><br />
      Extra files in the old folder remain. Replaced files move into history before the new file is installed.
    </td>
    <td width="33%" valign="top">
      <b>Stays on your Mac</b><br />
      Comparison uses file contents. Patchover works offline and writes the result on the same machine.
    </td>
  </tr>
</table>

## Screenshots

<p align="center">
  <img src="docs/screenshots/pick-en.png" width="720" alt="Choose the new folder and the old folder" />
</p>

<p align="center">
  <img src="docs/screenshots/diff-en.png" width="720" alt="Review differences before overwrite" />
</p>

<p align="center">
  <img src="docs/screenshots/settings-en.png" width="720" alt="Settings, overwrite steps, and file rules" />
</p>

## Install

Patchover currently ships as a source build for macOS 15 or later. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
git clone https://github.com/Torres999/Patchover.git
cd Patchover
dotnet build Patchover.slnx
dotnet test Patchover.slnx --filter "FullyQualifiedName!~BenchmarkTests"
```

If the SDK is installed in `~/.dotnet`, run `export PATH="$HOME/.dotnet:$PATH"` in the current terminal first.

Open the graphical interface from the app bundle produced by the build:

```sh
dotnet build src/Patchover.App
open src/Patchover.App/bin/Debug/net10.0/Patchover.app
```

`dotnet run --project src/Patchover.App` starts a bare executable, so macOS shows the generic `exec` icon in the Dock.

Publish a self-contained command-line binary for Apple Silicon or Intel:

```sh
dotnet publish src/Patchover.Cli -c Release -r osx-arm64 --self-contained
dotnet publish src/Patchover.Cli -c Release -r osx-x64 --self-contained
```

The published executable is named `patchover`. Local builds are unsigned, so Gatekeeper may block the first launch until you allow the app in System Settings → Privacy & Security.

## Requirements

- macOS 15 or later
- .NET 10 SDK to build from source
- Apple Silicon or Intel; publish each architecture separately
- The old folder must already exist
- The new folder and the old folder must be different, and neither may sit inside the other

## Graphical interface

1. Open **Sync**.
2. Choose or drop the **New** folder and the **Old** folder.
3. Click **Compare** and review the list. Uncheck any item you want to leave unchanged.
4. Click **Confirm**, then **Overwrite**.

**History** shows earlier overwrite versions for a destination folder. **Ignore** lists the built-in rules and lets you add rules for the current session. **Settings** switches the interface between English and Simplified Chinese. The app starts in Simplified Chinese.

Volume roots such as `/` and `/Volumes/MyDrive` cannot be used as the destination.

## Features

- **One-way overwrite.** Files move from the new folder onto the old folder.
- **Content comparison.** Patchover hashes file contents with BLAKE3. Regular-file timestamps are copied with the file. Comparison uses content and names.
- **Preview, then confirm.** The graphical interface and the command line both show the plan before writing.
- **Keep extra files.** A file that exists only in the old folder stays there.
- **History before replace.** An overwritten file is moved into `old-folder.patchover-backup/` first.
- **Skip files that changed.** If a file changes after preview, Patchover skips it and reports the skip.
- **Symbolic links.** Links are compared and copied as links.
- **Ignore rules.** Built-in macOS metadata names are skipped. Extra rules use `.gitignore` syntax.
- **JSON and reports.** The command line can print JSON and write a report file.
- **English and Simplified Chinese.** Switch the graphical interface in Settings.
- **Session-only extras.** Custom ignore rules and the language choice last for the current run. Patchover stores no cache or configuration in the user library folders.

## Command line

The command-line help and messages are currently in Chinese.

Preview first:

```sh
patchover sync /path/to/new-folder /path/to/old-folder
```

Apply after confirmation. `--apply` rescans and asks `y/N`:

```sh
patchover sync /path/to/new-folder /path/to/old-folder --apply
```

Skip the prompt in scripts:

```sh
patchover sync /path/to/new-folder /path/to/old-folder --apply --yes
```

```text
patchover sync <source> <destination> [--apply] [--yes] [--include-conflicts] [--ignore <rule>] [--json] [--report <path>]
patchover backups list <destination> [--json]
patchover --help
```

| Option | Meaning |
| --- | --- |
| `--apply` | Rescan and write. Omit it to preview only. |
| `--yes` | Skip the `y/N` prompt. |
| `--include-conflicts` | Include type conflicts. Leave it off to skip them. |
| `--ignore <rule>` | Add an ignore rule. Repeat the option for more rules. |
| `--json` | Print JSON. Scripts should read the diff counts from JSON. |
| `--report <path>` | Also write a JSON report to this path. |

`--json --apply` requires `--yes`.

### Diff types

| Type | Default action |
| --- | --- |
| Added | Copy to the destination |
| Modified | Overwrite. If the names differ, keep the source name |
| Extra | Keep. Patchover leaves the file in place |
| Type conflict | Skip. One side is a directory, the other is a file or symlink |
| Same | Skip |

## Ignore rules

Default ignores:

- `.DS_Store`
- `._*`
- `.Spotlight-V100`
- `.Trashes`
- `.fseventsd`

Patchover also ignores its own temporary files, `.patchover-tmp-*`.

Rules use `.gitignore` syntax, including `!` negation and directory rules. Patchover reads the rules you pass in; it leaves `.gitignore` files in the tree unread. Ignored paths are excluded before file attributes are read.

Custom rules in the graphical interface last for the current run. On the command line, add them with `--ignore`.

## History

```text
old-folder.patchover-backup/
  0001/
    notes.txt
  manifests/
    0001.json
  .patchover.lock
```

```sh
patchover backups list /path/to/old-folder
```

A numbered version is created when a run overwrites files. `manifests/<id>.json` records which files were overwritten or added. A run that only adds files creates no history version.

To recover an old file, copy it back from that version directory. The History page is a viewer.

The last 5 successful versions are kept. Failed or cancelled runs leave older successful versions in place.

If the history folder cannot be created next to the destination, is not writable, or is on another volume, the task stops.

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Success. A preview with differences also returns 0. A cancelled confirmation also returns 0. |
| 1 | Finished, with some items skipped because a file changed. |
| 2 | Usage or configuration error. |
| 3 | Aborted or fatal error. |

## Limitations

- This version runs on macOS 15+.
- Restore is a manual copy from the history folder.
- Volume roots cannot be destinations.
- If a copy fails after the old file was moved to history, that destination file may be missing until you copy it back or rerun.
- Overwriting an `.app` bundle can break its internal code signature.

## Development

```text
src/Patchover.Core         scan, compare, plan, execute, backup
src/Patchover.Platform     macOS metadata, exclusive rename, locks, xattrs
src/Patchover.Cli          command line
src/Patchover.App          macOS graphical interface
tests/Patchover.Core.Tests
```

```sh
dotnet build Patchover.slnx
dotnet test Patchover.slnx --filter "FullyQualifiedName!~BenchmarkTests"
```

The 100,000-file benchmark is optional:

```sh
dotnet test Patchover.slnx --filter "FullyQualifiedName~BenchmarkTests"
```

Pull requests are welcome. Keep the test suite passing. Changes to overwrite, backup, symlink, or case-pairing behavior need tests.

If Patchover saves you a careful overwrite, a ⭐ helps other people find it.

## Privacy

Patchover compares and copies files on your Mac. It uploads nothing, collects no usage data, and sends no telemetry.

## License

[GPL-3.0-or-later](LICENSE)
