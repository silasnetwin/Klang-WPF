# Klang Workspace Vocabulary — optional VS Code adapter

This extension uses documented VS Code commands and trusted workspace APIs. It sends no network requests and does not watch files. It never runs dictated commands, edits source or submits prompts. The Klang Windows app stays native WPF.

## Use

1. In Klang Settings → Vibe Coding, choose **Connect workspace…** and approve one local Git repository root. Preview the vocabulary before enabling coding corrections. Personal dictionary entries stay separate and take precedence.
2. Enable Vibe Coding. Automatic activation defaults to Codex, VS Code, Visual Studio, Cursor and Windows Terminal. Browser entries apply to the whole browser; GitHub website detection/tagging is not implemented. With automatic scoping disabled the mode applies to all targets.
3. Open this extension in an Extension Development Host using your installed VS Code, or run from the Klang repository in PowerShell:
   ```powershell
   code --new-window --extensionDevelopmentPath="$PWD/extensions/klang-vscode" "C:\your-approved-repository"
   ```
   This does not install into or replace your normal extension collection. Use ordinary Workspace Trust prompts; do not grant trust to unfamiliar projects. No Marketplace publication or VSIX installation is claimed.
4. In Klang choose **Create VS Code pairing**. The displayed file is inside the development app's local data folder. Its 256-bit pairing key is restricted to your Windows user. Never publish/share the pairing file or commit it to Git.
5. In the trusted, exact same workspace, run **Klang: Connect workspace snapshot** from Ctrl+Shift+P and select that pairing file. Status bar indicates paired/disconnected snapshot state; this is not a live connection.
6. Run **Klang: Export approved vocabulary snapshot**. Only already approved paths are eligible; bounded document symbol requests use installed providers. Save the signed `.klang-vocabulary.json` file, then explicitly **Import IDE snapshot…** in Klang. HMAC, exact root, one-hour age, approved files, source links and term limits are validated. No raw source text is exported.
7. Refresh explicitly after changes. A new file requires Klang Refresh and a new pairing file. VS Code Disconnect discards its in-memory key. Klang Revoke IDE pairing invalidates further packets; Disconnect & remove deletes its local workspace index and pairing. Already approved terms remain after revoking pairing until disconnected or refreshed.

## Scope

Manual selection works independently of any IDE, including Codex. The installed Codex CLI's public help was inspected; no private app-server/authentication surface was used or claimed as an external vocabulary API. There is no direct Codex/Cursor/Visual Studio protocol adapter or native file tagging. This explicit snapshot mechanism avoids an idle server or watcher.

Index bounds: 2,000 eligible paths, 4 MB source content per refresh, 64 KB maximum parsed source, 100 terms per source, 4,000 active terms and 4 MB snapshot. Larger files retain their filename without reading contents. Git `.gitignore` applies even to tracked ignored files; hidden/secrets/private keys/generated/dependency folders and reparse links are excluded. Simple local declarations and package dependency names supplement filenames; this is not a complete language parser. The VS Code adapter consults up to 200 approved paths and at most 100 symbols per source, with 1.5-second provider/30-second session budgets. A timed-out provider may finish inside VS Code; Klang has no background indexing service.

Corrections require a unique existing spelling and an exact isolated phrase or explicit `file`, `Datei`, `class`, `Klasse`, `function`, `variable`, `namespace`, `package` context. Ambiguous aliases, ordinary prose, quotes and alternatives are preserved. No fuzzy phonetic replacement, invented identifier or guessed `1011` time correction. Parakeet's acoustic model is unchanged and does not support vocabulary boosting in this backend.

## Verification

`node extensions/klang-vscode/extension.test.js` tests adapter contracts using a mock VS Code API with real local files/HMAC. Separately, the installed VS Code 1.147.0 Extension Development Host loaded the extension, registered all three commands and returned real JavaScript document symbols. Interactive pairing/export/import, full C#/Python provider behavior and a physical spoken coding dictation remain manual gates; do not interpret the host check as a completed interactive round trip.

Official API references: [document symbol command](https://code.visualstudio.com/api/references/commands), [Workspace Trust](https://code.visualstudio.com/api/extension-guides/workspace-trust), [extension APIs](https://code.visualstudio.com/api/references/vscode-api), [extension testing](https://code.visualstudio.com/api/working-with-extensions/testing-extension).
