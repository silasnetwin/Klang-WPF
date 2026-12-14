# Klang 2.0 personal development build

Launch Klang.App.exe from this folder. Keep all accompanying files together.
This is a self-contained Windows x64 development build. It uses a separate
instance identity and %LOCALAPPDATA%/SilasNet/Klang2Development for settings,
history, models and logs. The existing Klang installation is preserved.
Development mode does not change the existing launch-at-login registry entry.

## Prepared configuration on Silas's PC

Parakeet TDT 0.6B v3, CPU, automatic language, warm model retention, Caps Lock
push-to-talk, no automatic Enter, preserved clipboard, history off, automatic
updates off. Local rewriting is disabled for the first dictation checks.
The current PC's existing Parakeet and Whisper Small weights are linked into
the separate development model folder. Weights are excluded from this ZIP.
On another PC, use Models to install the required weights before dictation.

Whisper Small remains available as a manually selected fallback. In Settings,
choose Whisper Small explicitly if Parakeet fails. Engine changes are a user
action. The old installed profile already selected Parakeet. Earlier Whisper
screenshots were fresh smoke-test profiles.

## Manual acceptance check

1. Quit Wispr Flow and the original Klang from their trays to avoid hook
   conflicts. Launch this executable. Confirm Parakeet in the footer.
2. Open a new blank Notepad document. Hold Caps Lock, speak and release it.
   Expected result is one insertion at the caret, with Notepad keeping focus.
3. Say in German
   Morgen um zehn Uhr besprechen wir Klang, Visual Studio und die nächsten
   drei Schritte.
4. Say mixed German-English
   Bitte öffne Visual Studio Code und ändere die Funktion BuildReport,
   danach committe den Fix für Version zwei Punkt null.
   Review names, numbers, technical terms and meaning.
5. Hold Caps Lock again, speak briefly, press Escape, then release Caps Lock.
   Expected result is cancellation with no inserted text.
6. Repeat short dictations in a blank Chrome textarea and a new ChatGPT
   composer. Inspect the text before sending anything. Klang should never
   submit it automatically. Do not use a password field.
7. Copy plain text before dictation, then verify paste still returns that text.
   Repeat with bold/italic text copied from Word or another rich editor.
8. While recording, switch to a different window. Verify Klang refuses an
   unrelated destination or offers recovery. Check no duplicate insertion.
9. Quit the development app. Caps Lock must work normally again.

The alternative shortcut can be configured in Settings. Prefer Ctrl+Shift+Space
with toggle mode if Caps Lock conflicts with another program.

## Timing and resource evidence

Development diagnostics are enabled. Structured phase timings are saved under
the development data folder's Logs. T0 starts the recording interaction.
T2 precedes microphone capture, Audio marks first data, T6 recognition finish.
Stop-to-insertion requires a successful real target recording and timing log.
No valid end-to-end dictation timing is claimed yet.

Initial launch measurement was 187 MiB working set and 0.45% normalized CPU
over two seconds after launching. This is a short idle sample, not an active
dictation resource benchmark. Reference model benchmarks are in docs/v2.

## Known limitations

Manual Caps Lock, Escape, Notepad, Chrome and ChatGPT acceptance is pending
unless separately confirmed in the project progress report. Natural German
and mixed-language accuracy and real insertion latency are pending.
The clipboard issue was reproduced as a .NET reader returning empty/zero-filled
values despite correct native clipboard bytes. Native common-format publication
and raw rich-format capture avoid that path. Other formats retain OLE handling.
The 20-round preservation test and full 252-test suite pass on this PC.
Further real Office interoperability checks remain useful.

Models require local installation. The runtime DLLs and optional Qwen runtime
are reused from the existing installation and have not been rebuilt from pinned
native source in this milestone. No release installer or signing is included.
This is a development package, with no automatic update feed.
