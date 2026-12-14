# German/English substitutions — 27 November 2026

Reported speech: “Ja, ja, ja, ich teste es.” Inserted: “Yeah yeah yeah ich teste it.” No phrase-specific replacements were added.

## Findings and limits

The original recording and raw ASR output were not retained. Existing logs intentionally omit transcripts. The exact origin of the original substitutions therefore cannot be proven retrospectively. Current saved preferences are Parakeet/automatic, automatic punctuation and deterministic cleanup enabled, no explicit vocabulary replacements or snippets, spoken instructions off and automatic Ollama correction off. This does not establish the settings at the time of every earlier recording.

The important engine finding is verified from the installed GGUF, not assumed from a language picker: **701 tensors, zero prompts, empty prompt dictionary, no `prompt_kernel.0.weight`**. In the pinned NeMo-Speech.cpp source, `Recognizer::recognize` applies a language-conditioned prompt only when `model_->has_prompt()` is true; `RnntModel` disables fusion when that kernel is absent. Language options can still guide native postprocessing, so supported codes continue to be forwarded. They cannot constrain this model's joint multilingual acoustic decoder. This is different from a separate language detector switching the application to English.

The model's multilingual transcription and native formatting are documented in [NVIDIA's official model card](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3). The observed English words are consistent with an ambiguous joint-decoder lexical choice; **that remains an inference for this user's unretained recording**, not a reproduced acoustic diagnosis. Selecting German cannot fix that limitation by itself. Token bans, forced translation or global English-to-German replacements would damage intentional technical English and were not introduced.

## Repeated input, raw output and cleanup comparison

Two **synthetic** 16 kHz mono fixtures were produced silently with the already installed German Microsoft Hedda voice. No microphone recording or model download. Each engine was warmed once, then called once with `auto` and once with `de`. Direct calls deliberately bypass routing. Whisper used CPU/two threads; Parakeet uses its existing native CPU configuration. These are single observations with cache/first-inference effects, not representative natural-speech accuracy, insertion latency or median/P95 results.

| Fixture / engine / option | Raw output result | Recognition ms | Cleanup ms |
| --- | --- | ---: | ---: |
| Short German / Parakeet / auto | Ja, ja, ja, ich teste es. | 789 | 8.28 |
| Short German / Parakeet / de | Identical | 300 | 0.84 |
| Short German / Whisper Small / auto | Ja. Ja. Ja. Ich teste es. | 7,612 | 0.85 |
| Short German / Whisper Small / de | Identical | 3,884 | 0.51 |
| Technical German / Parakeet / auto | GitHub, PowerShell, Unreal Engine retained; Build heard as Bild | 604 | 8.41 |
| Technical German / Parakeet / de | Identical | 394 | 1.31 |
| Technical German / Whisper Small / auto | Same words; Github casing restored by approved vocabulary | 7,729 | 0.86 |
| Technical German / Whisper Small / de | Identical words | 3,995 | 0.51 |

Processed text matched raw text except approved GitHub capitalization in the Whisper technical fixture. Neither engine reproduced the reported short-sentence substitutions on the synthetic voice. Both heard its English “Build” as German “Bild”; a German TTS pronunciation is not a valid natural technical-term accuracy test. No automatic Bild/Build correction was added. Parakeet `auto` and `de` gave identical strings, consistent with the metadata/source evidence. Changing the requested language did not supply language-ID evidence: Parakeet returned none; Whisper reported German.

Raw reports: `artifacts/v2/language-{german,mixed}.json`; metadata: `parakeet-language-metadata.json`. They contain only scripted test sentences. No new CPU/RAM/VRAM comparison or real insertion measurement was performed; previous resource results remain in SPEECH_MILESTONE.md.

## Changes

- Removed **all automatic Ollama calls from ordinary dictation**, including when a legacy settings file has `LocalGrammarEnabled=true`. Removed the corresponding checkbox. Qwen grammar/spelling is now explicit review only. Existing explicit translation/rewrite commands remain explicit model operations. No selected speech model or personal language preference was changed.
- Ordinary cleanup retains native punctuation/capitalization, bounded deterministic cleanup, approved dictionary casing and explicit personal replacements. It does not run a general grammar model, infer missing words or translate technical English. This is a fast, limited correction path, **not** a full grammar/spelling solution. Windows spellchecking or a compact language-aware correction engine remains an evaluation option; an unverified heuristic was not substituted for reliable grammar.
- Parakeet's language picker is disabled with an explanation of the actual limitation. Supported language codes remain available internally for postprocessing, and the stored choice is preserved for engines that use language conditioning. Installed Whisper remains a manually selectable German-hinted comparison option; no silent switch or general accuracy recommendation follows from these tiny synthetic fixtures.
- Removed fabricated language evidence: Parakeet no longer reports the requested language as though detected when the native result supplies none. Your voice labels unknown language metadata as “Not reported by engine”; old aggregates cannot be reconstructed and may reflect earlier selected-language metadata.
- Added **Style → Compare last recognition…**: latest in-memory raw ASR versus processed output, requested/reported language and model. It does not retain audio, enable history, invoke a model, submit text or access unrelated fields. Manually loaded results clear stale ASR metadata. Diagnostics log language/model identifiers only, never transcript text.

## Verification and next test

Full suite: **329/329 passed**, zero skipped, retaining existing assertions. Nine new cases check German/English/mixed technical content, deliberate repetitions and zero grammar-service HTTP calls on the real ordinary-dictation controller path even with the legacy automatic preference enabled. Existing language-routing tests remain unchanged. An initial new test incorrectly treated timing callbacks as model invocations; its instrumentation was replaced by a rejecting HTTP handler to verify actual I/O rather than a timing implementation detail.

Actual published-app smoke and full-window light/dark screenshots passed, including the disabled Parakeet language control and the comparison dialog. Evidence: `artifacts/v2/language-qa/`, including `language-controls-check.json`, `full-parakeet-language-{Light,Dark}.png`, `full-recognition-comparison-{Light,Dark}.png`, `full-Writing-{Light,Dark}.png`. The comparison screenshot is an empty state, not a claimed real speech capture. The existing BAWA/native Windows and Astryx dialog guidance was applied to the current WPF stack.

After a normal intentional dictation, open Style → Compare last recognition. If “Yeah”/“it” already appear in Raw recognition, cleanup did not introduce them. If only Processed output differs, inspect that stage. This can be done with history disabled and no audio retention. Pairing the same approved real recording across engines remains necessary to choose a better acoustic model. No fresh microphone test was performed in this pass.

The updated executable uses `dist/Klang-2-Timing/Klang.App.exe`. This diagnostic hotfix does not rebuild ZIP/installer packages; those still represent `0a796a1`.
