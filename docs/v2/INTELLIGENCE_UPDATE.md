# Intelligence update — first checkpoint

Continues e799a39. The full Intelligence, Performance & Polish request remains active. The subsequently requested ecosystem expansion remains queued.

## Implemented scope

### Confirmed Parakeet integration defect

The native C ABI defaults enable_automatic_punctuation to false. ParakeetEngine previously used that default unchanged. In the checked-in native postprocessor, false calls strip_formatting, which actively lowercases ASCII capitals and removes sentence punctuation already emitted by the decoder. This was also reproduced against the actual reused native DLL, not inferred solely from source.

ParakeetEngine now preserves decoder formatting by default. The managed bridge sets the native punctuation option to true. No PnC model, grammar model, new runtime or model download is added. The optional native PnC model path is not configured. This keeps the existing self-punctuating decoder output instead of stripping it. Recognition words remain unchanged in the differential checks.

The dedicated --compare-parakeet-formatting diagnostic creates two fresh recognizers with identical existing audio and flags false/true. It fails unless capitals and punctuation are restored without changing normalized recognized words. The existing synthetic German fixture now produces “Bitte öffne das neue Dokument. Wir treffen uns morgen um 10 Uhr und besprechen die nächsten Schritte.” The public English reference also restores capitals and commas. Reports are artifacts/v2/parakeet-formatting-de.json and parakeet-formatting-en.json. These are targeted defect regressions, not a repeated engine-selection benchmark or a new natural German accuracy claim.

### Feedback and safe cleanup

The intrusive successful-insertion popup came from RecordingOverlay.ShowNotice: it expanded the 76 × 29 pill to 430 × 76 and stayed open for eight seconds with the previous quick-actions preference. Successful delivery now dismisses the overlay by default. ShowSuccessConfirmation is a new persisted opt-in. It shows a 360 ms opacity pulse of the compact black pill. No large success message is displayed. The obsolete post-delivery quick-actions toggle is replaced by this preference in Dictation settings, while the legacy JSON field is retained for compatibility.

Error messages retain their accessible full-detail action. Unverified compatibility pastes now use attention feedback rather than a success presentation. No insertion backend, model selection or clipboard restoration behavior was changed.

Processing animation no longer restarts when the pipeline progresses from recognition to editing and insertion. Its color blends from white to gray with its existing geometry transition. A new recording cancels the previous confirmation opacity clock so it cannot remain dim. Inactive waveform rendering remains unsubscribed.

The deterministic prose pipeline now restores exact approved dictionary spelling, including capitalization. This is bounded to 1,000 terms of at most 128 characters, uses literal matching and has a 50 ms match timeout with source fallback. It does not guess similar-sounding words or claim acoustic vocabulary boosting. Existing personal vocabulary is not modified. Code/terminal surfaces bypass prose cleanup, preserving whitespace and identifiers. Setting rows now give otherwise unnamed controls their visible titles and descriptions for accessibility.

Optional Spoken German punctuation recognizes explicit Punkt, Komma, Fragezeichen and Ausrufezeichen commands. It is off by default because punctuation words can also be literal. Quoted/code/URL-like text, common literal constructions and ambiguous number pairs are preserved. This is a command interpreter, not an automatic German grammar engine. The existing Writing cleanup description now states that full grammar correction is not included.

## User-provided German case

The user clarified these desired test sentences:

1. Digga, ich möchte mit Codex eine neue Windows-Anwendung entwickeln.
2. Ich möchte, dass die Rechtschreibung und Grammatik automatisch verbessert werden, ohne meine Aussage zu verändern.

The reported German result omitted Digga, used lowercase product/noun spelling and retained spoken punkt. No original audio is available. The surrounding exercise introduction/list was also supplied as desired text, but whether it was spoken is not established. Do not invent that missing material.

A constructed regression input deliberately includes Digga to verify that filler removal preserves it. With approved Codex/Windows-Anwendung dictionary entries and the punctuation option enabled, those spellings and the explicit sentence boundary are corrected. A separate assertion verifies that cleanup does not invent Digga when absent. This is a text-processing test, not a successful recognition test or measured WER result. General noun capitalization, comma placement and grammar in the second sentence remain open.

## Investigation boundaries

Checked-in NeMo runtime source passes four compute threads in session.cpp. The current managed thread selector only controls Whisper. Do not describe Parakeet as unrestricted or claim a Quiet Mode fix from this source observation. Actual packaged-runtime thread behavior, fan correlation and short/long active resource profiles still need measurement. No fan, BIOS, global power-policy, GPU or model changes were made.

Ordinary dictation does not invoke the local writing model. The development model inventory contains the existing Parakeet weights and no installed writing GGUF. No grammar model was downloaded. Native decoder formatting is now preserved, while general spelling/grammar rewriting, streaming and comparative model quality remain unverified.

## Verification

Run the full regression suite and the published-app smoke verification. feedback-check.json verifies default silence, compact opt-in size, automatic dismissal, correct opacity on a new recording and retained error feedback. Screenshot names containing preview are explicitly simulated UI states, not evidence of live microphone activity or successful target insertion. No microphone was started for this checkpoint. Prior microphone verification belongs to the earlier quality checkpoint.

## Next work before ecosystem expansion

Obtain paired natural German/English recordings and intended text with permission. Compare raw output before/after cleanup, including low-volume leading words and pauses. Investigate capture/trimming/model behavior before choosing another engine. Evaluate a lightweight verified grammar path and correction profiles without making an LLM mandatory. Then measure Quiet Mode candidates, implement accurate timed savings, and complete the optional vocabulary-pack workflow. QUEUED_TASKS.md preserves the requested order and expansion milestones.

## Final verification and launch

284/284 regression tests pass, including all prior tests. Published-app smoke checks pass and both native formatting comparisons assert restored formatting with unchanged recognized words. Full-window screenshots include Home, Insights, General and the new Dictation preferences in light and dark. A resource sample overlapping short recording attempts is not labeled idle. See BENCHMARKS.md for measured scopes and unresolved measurements.

The app is running from dist/Klang-2-Intelligence/Klang.App.exe. Portable ZIP: dist/Klang-2-Intelligence-Portable-x64.zip. Installer: dist/Klang-2-Intelligence-Setup-x64.exe. Version resource remains 0.1.3 with the separate Klang 2.0 Development identity. The installer is unsigned and was not installed. Its payload check passed for 15,701 entries. App/Core/Transcription hashes in the archive match the launched folder.

Optional spoken punctuation is under Settings → Dictation → Spoken German punctuation. It remains off until chosen and saved. Pill confirmation is in the same page under Recording & insertion and is off by default. The existing personal model, language, history and cleanup choices were preserved.

For the manual follow-up, open a disposable Notepad or browser field. Hold Caps Lock for each of the two supplied sentences, then release. Compare the complete inserted words, capitals and punctuation. Do not submit the text. The UI automation phase is over so it will not switch pages during this test. The missing Digga and full grammar quality still need this paired real-speech check.
