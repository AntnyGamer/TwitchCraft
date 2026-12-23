# Releases

## Versioning

Before publishing, align the release identity:

- Application `Version` and `FileVersion` in `TwitchCraft_SOURCE/TwitchCraft.csproj` use the four-part Windows/.NET form (for example, `1.9.0.0`); `FileVersion` is the canonical version reported in structured logs
- Git tag, GitHub Release title, and `CHANGELOG.md` use the public three-part release for normal versions (for example, `1.9.0`) or a four-part release for intentional revisions (for example, `1.10.0.1`)
- The public version must match `Version` and `FileVersion`. Omit a trailing `.0` only when publishing a three-part release; retain all four components for an explicitly four-part release like `1.10.0.1`. Normally leave `AssemblyVersion` unchanged to preserve assembly identity unless intentionally updating it.

Do not publish from an unreviewed working tree.

## Release checklist

1. Confirm the intended source branch and review the complete diff.
2. Update `CHANGELOG.md` with subsystem-specific entries.
3. Run:

   ```powershell
   dotnet restore TwitchCraft.slnx
   dotnet format TwitchCraft.slnx --verify-no-changes --no-restore
   dotnet build TwitchCraft.slnx -c Release --no-restore
   Push-Location TwitchCraft.Tests
   dotnet test --project TwitchCraft.Tests.csproj -c Release --no-build
   Pop-Location
   ```

4. Confirm the root solution built TwitchCraft, `TwitchCraft.Tests`, and the test-process helper project.
5. Download or inspect the CI `code-coverage` artifact and confirm line coverage remains at or above the 50% CI floor.
6. Manually smoke-test startup, browser device authorization, automatic bot-account display, disabled-Start validation, saved-authorization renewal and reauthorization, Twitch connection, local server startup, remote RCON, one paid command/refund path, multiplayer targeting, settings save/load, and shutdown.
7. Check the release archive for tokens, passwords, configs, databases, logs, worlds, build symbols, and unrelated files.
8. Verify documentation links and supported Minecraft/Java versions.
9. After review, run the **Release** workflow from `main` with the public version (without `v`).
10. Inspect the generated draft release and ZIP, then publish it when ready.

## Release notes

The workflow generates the standard release description, extracts the matching version entry from `CHANGELOG.md`, and reads Minecraft compatibility and Java requirements from the application source. It builds and tests with .NET 10, enforces the coverage floor, and packages `TwitchCraft.exe`, `README.txt`, and `licenses/` into `TwitchCraft.zip`. The release remains a draft until manually published.

## Historical releases

Older releases predate the repository changelog. Preserve existing Git tags and GitHub Release notes as the historical record; do not rewrite published artifacts.
