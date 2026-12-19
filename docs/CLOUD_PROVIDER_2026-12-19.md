# Optional Groq transcription provider — 19 December 2026

The local engine stays the default. Groq is an explicit, key-gated cloud choice; the
name used throughout the project is **Groq** ("CROQ" does not exist in the codebase).

## Abstraction

`src/Klang.Core/Providers.cs` defines `ITranscriptionProvider` and
`ICloudTranscriptionProvider`, the `TranscriptionJob`/`ProviderResult` records and
`ProviderFallback`. Two implementations exist:

- `src/Klang.App/LocalTranscriptionProvider.cs` wraps the installed
  Whisper/Parakeet/Qwen models through the existing `ITranscriptionEngine`.
- `src/Klang.Transcription/GroqTranscriptionProvider.cs` speaks the
  OpenAI-compatible Groq endpoint `https://api.groq.com/openai/v1/audio/transcriptions`.

`ProviderFallback.RunAsync` is the only selection point: it tries Groq when it was
chosen and a key exists, and falls back to local for every recoverable cloud error.
Cancellation is never turned into a fallback.

## Models

The catalog is deliberately small and bounded:

| Model | Recommended | Why |
| --- | --- | --- |
| `whisper-large-v3-turbo` | yes (default) | fastest and cheapest multilingual model |
| `whisper-large-v3` | no | higher accuracy, slower and more expensive |

An empty or retired id resolves to the recommended model. `response_format=verbose_json`
returns segments, so file export (SRT/VTT) and history keep their structure.

## Key storage

`DpapiCredentialStore` (`src/Klang.WindowsIntegration/CredentialStore.cs`) protects the
key with Windows DPAPI, `CurrentUser` scope, and writes only the protected bytes to
`%LOCALAPPDATA%\SilasNet\Klang\credentials\groq-api-key.bin`. The key is never part of
`settings.json`, never written into a control (the UI uses a `PasswordBox` that is
always empty after loading), and never logged. A damaged file reads as "no key".

## Errors and fallback

| Condition | Category | Behaviour |
| --- | --- | --- |
| 401/403 | `InvalidKey` | message, local fallback |
| 429 | `RateLimit` | message, local fallback |
| network failure | `Offline` | message, local fallback |
| 404 / 400 | `ModelUnavailable` | message, local fallback |
| deadline | `Timeout` | message, local fallback |
| 413 or > 24 MB | `AudioTooLarge` | message, local fallback |
| 5xx | `Server` | message, local fallback |

If no local model is installed, the cloud message is shown as a normal error instead of
a crash. The API key is not part of any message.

## Privacy

Audio leaves the PC only when Groq is selected *and* a key is stored. The prepared
recording is trimmed of leading/trailing silence before upload. The Privacy, Help and
README texts now state this explicitly instead of claiming that cloud transcription
never exists.

## Verification

`dotnet build Klang.slnx -c Release` and `dotnet test Klang.slnx -c Release` pass
(892 tests). New coverage: the official endpoint and multipart request, segment
parsing, every HTTP error category, timeout, offline, key validation, DPAPI round-trip
with a ciphertext check, provider fallback matrix, and settings round-trip. A real
transcription with a live Groq key was not performed in this environment.
