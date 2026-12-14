# Future local diagnostics integration

No MCP server or network listener is implemented by this checkpoint.

The existing controller, model manager, repositories and sanitized timing diagnostics already own the useful data. A future read-only adapter should assemble immutable status snapshots from those services. Avoid adding duplicate service layers before an actual consumer exists.

| Proposed tool | Default response |
| --- | --- |
| klang_get_status | Application version, operation state, model readiness and selected engine |
| klang_get_metrics | Aggregate latency summaries and measured process resource samples with scope and timestamps |
| klang_get_statistics | Aggregate counts, duration and daily activity, without transcript text or application titles |
| klang_list_models | Catalog identifiers, installed status, license and verified local availability |
| klang_get_settings | Explicit allowlist of theme, processing profile, language and retention policy |
| klang_run_diagnostics | Read-only configuration/storage/model checks, with per-check results |

Transport should be opt-in local stdio or an authenticated Windows named pipe restricted to the current user. No TCP listener. Every request needs cancellation and a bounded deadline. Database snapshots should run off the UI thread. Report unavailable and unmeasured fields explicitly.

Never expose raw microphone audio, clipboard contents, dictation history, window titles, editable-field names, tokens, custom dictionary/snippet contents, user paths or unfiltered settings by default. Do not start recording, send keys, insert text, download a model or alter settings from these read-only tools. Future write operations require a separate, explicitly authorized design.

Before implementation, test response schemas, allowlist enforcement, concurrency, cancellation, absence of network listeners and empty-data behavior. The current quality pass only removes editable names from new insertion logs and improves existing probe failure handling. No speculative abstraction was added.

## Implemented Milestone D — 29 November 2026

The earlier text above is a historical proposal. D now implements optional official-SDK2.4.0 local stdio with current-user pipe to the running desktop. Actual tools: get_status, get_version, get_statistics, get_performance, list_models, get_settings_summary, get_diagnostics, get_workspace_status (all prefixed klang_); approved notes: list_notes/search_notes/get_note/get_summary/get_action_items. Proposed old get_metrics/get_settings/run_diagnostics names were superseded, not advertised as working tools.

Master off by default; note permissions off by default and per-note revision approval mandatory. No raw dictation/audio/clipboard/dictionary/credentials or arbitrary filesystem/command/recording tools. Revocation closes future desktop access and clears note approvals. Local transport does not prevent external AI-provider processing by a client. Actual Codex discovery, all13 protocol calls and access denial passed. See NOTETAKER_MCP_MILESTONE.md for setup, limits and evidence. Remote gateways, connectors and homeserver remain future milestones; no public listener was added.
