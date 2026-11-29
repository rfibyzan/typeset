# Publishing Typeset 2.0.0

Order matters: the zip must be downloadable before `update.json` points at it. 1.0.x installs poll `update.json` on
`main`, so the last step is the one that makes the release visible to users.

The merge in step 3 brings `v2/` onto `main` alongside the AutoHotkey sources, which stay on `main` untouched until you decide to remove them (a later cleanup, not part of 2.0.0). `update.json` must not change in any merge before the GitHub release zip is live.

0. Gate: all human checks in `v2/PROGRESS.md` section 2 pass (Word cases 1-6, and #10 Geist on a machine without it). Then run #9: point a copied 1.0.15 install's update at a local manifest built from `release\update-2.0.0.json` before pushing `update.json`. Step 4 moves every public 1.0.15 user to v2 and is one-way.
1. On `v2-csharp`, run `powershell -File v2\scripts\package.ps1`. It publishes, stages `release\Typeset-2.0.0\`
   (`Typeset.exe`, `assets\fonts\` with the TTFs and `OFL.txt`), refuses to continue if any `*.ini` is present, zips it to
   `release\Typeset-2.0.0.zip` (top folder inside) and prints the size, the SHA-256 and the `update.json` text. The same
   text is written to `release\update-2.0.0.json`. Nothing under `release\` is committed.
2. Create the GitHub release `v2.0.0` on `rfibyzan/typeset` and upload `release\Typeset-2.0.0.zip` as an asset. Check that
   `https://github.com/rfibyzan/typeset/releases/download/v2.0.0/Typeset-2.0.0.zip` downloads.
3. Merge `v2-csharp` into `main`.
4. On `main`, replace `update.json` with the contents of `release\update-2.0.0.json` and push. Installed copies pick it
   up within 15 minutes (or on "Check for updates").

Do not edit the size or hash by hand. If the zip is rebuilt, regenerate `update.json` from the new output. If the zip is rebuilt after `update.json` was already pushed, re-upload the zip and update `size` and `sha256` together in `update.json`; until both match, installs reject the download.

## After publishing

- Start an installed 1.0.x copy, wait for the Update Available card, and update. It must relaunch as v2 (legacy `ui\`,
  `64bit\` and `WebView2Loader.dll` are removed on first start, `typeset.ini` is untouched).
- On v2, "Check for updates" must say "You are up to date."

## Rollback

A fix ships as 2.0.1. Reverting update.json only stops new installs from being offered 2.0.0; it never downgrades a copy that already updated.
