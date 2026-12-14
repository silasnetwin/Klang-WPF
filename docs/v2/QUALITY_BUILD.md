# Quality checkpoint personal build

Version resource: 0.1.3. Window identity: Klang 2.0 Development. This is a local quality checkpoint, not a public release.

## Launch

From the repository root, run `dist/Klang-2-Quality/Klang.App.exe`. The updated process is launched as part of verification. Quit any earlier development instance before launching another copy.

Portable package: `dist/Klang-2-Quality-Portable-x64.zip`. Extract the entire archive and launch `Klang.App.exe`. Keep its runtime subdirectories together. Models are excluded. On this computer the development data root already has the installed models. A new computer requires verified model installation before offline use.

Installer: `dist/Klang-2-Quality-Setup-x64.exe`. It targets the separate development installation under `%LOCALAPPDATA%/Programs/Klang2Development`, not the original Klang installation. It was built and its embedded payload checked. Actual installation/uninstallation is a pending manual release gate. No installer was run automatically.

Development settings/data: `%LOCALAPPDATA%/SilasNet/Klang2Development`. Existing model selection, shortcuts and privacy settings are preserved. Recommended existing configuration remains Parakeet TDT 0.6B v3, CPU and automatic language, with Whisper available as an explicitly selected fallback. Transcript retention remains optional and off in the current personal configuration.

## Manual checks still needed

1. Quit competing dictation tools. In a blank Notepad document, hold Caps Lock, speak a short German sentence, then release. Confirm one insertion at the caret and no focus change. Repeat with natural English and mixed technical vocabulary.
2. Repeat in a blank Chrome field, an unsent ChatGPT draft and a VS Code editor. Confirm no Enter, submission, duplicate or command execution. Use only disposable test content.
3. Hold Caps Lock, speak, press Escape, then release. Confirm cancellation without inserted text. Switch target windows during another disposable test and confirm safe recovery.
4. Copy disposable plain text, dictate, paste elsewhere and confirm it survives. Repeat with formatted text from a document. Test password-field refusal using an empty test field, without entering real credentials.
5. Open Insights after a confirmed dictation. Verify counts change once. Cancellation/failure must not add successful events. Restart and check persistence. The existing repository regression tests cover count persistence and Meeting exclusion, but the entire physical matrix has not been repeated.

## Build and provenance

`dotnet test Klang.slnx -c Release` passes 268/268 tests. Publish the WPF app self-contained for win-x64 with `PublishTrimmed=false` and `DefineConstants=KLANG_DEVELOPMENT`. The quality package reuses native/runtime files and licenses from the previous development bundle, replacing managed outputs with this checkpoint's publish. No new models or dependencies were downloaded.

The portable archive has a flat root. SHA-256 checks compare its app executable/DLL with the launched folder. Installer `--verify-payload <report-path>` validates required entries and path containment without installing. Artifact reports and package hashes are under `artifacts/v2/quality-*`. This verifies the local package's provenance, not clean-machine compatibility.

Screenshots of the personal build are under `artifacts/v2/screenshots/quality-development`. Empty-store captures in both themes and smaller layouts are under `artifacts/v2/screenshots/quality-isolated`. Only `full-pill-microphone.png` represents the newly approved real microphone test. Synthetic listening frames are geometry checks.

See QUALITY_AUDIT.md for remaining product work and MCP_ROADMAP.md for future read-only diagnostics.

## Final package identity

Portable SHA-256: E5E6E68345072E38B45026E572A3FA0EF3A2366FB8C2E237AC777187240580B1

Installer SHA-256: A5BDFDCEC6787586BB68DDBD2DE62B94688E21E15DF8EA64FE6CBCA33B09D8DE

App DLL SHA-256: 86064A64AEE090C5614DC30F186D365328F6FD5D764B3AD20F667D42E6D088CD

Installer payload verification passed for 15,701 entries. Parakeet CPU reference-audio integration smoke also passed with the existing model. Neither check establishes new natural German accuracy, cross-application delivery or clean-machine installation results.
