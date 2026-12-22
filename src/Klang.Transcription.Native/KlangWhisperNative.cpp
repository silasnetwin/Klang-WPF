#include <windows.h>
#include <objbase.h>
#include <atomic>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <mutex>
#include <sstream>
#include <string>
#include <whisper.h>
#include <ggml-backend.h>

struct sf_whisper_context { whisper_context* context = nullptr; std::atomic<unsigned long long> cancel_generation{0}; std::mutex gate; };
static std::atomic<bool> fast_decoding{false};
extern "C" __declspec(dllexport) void sf_whisper_set_fast(int fast) { fast_decoding.store(fast != 0); }
struct sf_abort_data { sf_whisper_context* handle; unsigned long long generation; };

static void set_error(char** error, const char* message) { if (!error) return; const auto length = std::strlen(message) + 1; *error = static_cast<char*>(CoTaskMemAlloc(length)); if (*error) std::memcpy(*error, message, length); }
static bool should_abort(void* user_data) { auto* data = static_cast<sf_abort_data*>(user_data); return data->handle->cancel_generation.load() != data->generation; }
static std::wstring utf8_to_wide(const char* value) {
    if (!value || !*value) return {};
    const int length = MultiByteToWideChar(CP_UTF8, 0, value, -1, nullptr, 0);
    if (length <= 1) return {};
    std::wstring result(static_cast<size_t>(length - 1), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, value, -1, result.data(), length);
    return result;
}

// A dynamically linked runtime (the prebuilt CUDA package) ships its ggml backends as
// separate DLLs and does not register them by itself; the host application has to.
// ggml loads those DLLs with a plain LoadLibraryW, which resolves their own runtime
// dependencies through the application directory, so the CUDA runtime DLLs next to
// them are loaded explicitly first and then reused by module name.
static void preload_runtime_dependencies(const std::wstring& directory) {
    for (const wchar_t* pattern : {L"cublasLt*.dll", L"cublas*.dll", L"cudart*.dll"}) {
        WIN32_FIND_DATAW entry{};
        const auto search = FindFirstFileW((directory + L"\\" + pattern).c_str(), &entry);
        if (search == INVALID_HANDLE_VALUE) continue;
        do {
            if (entry.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
            LoadLibraryExW((directory + L"\\" + entry.cFileName).c_str(), nullptr, LOAD_WITH_ALTERED_SEARCH_PATH);
        } while (FindNextFileW(search, &entry));
        FindClose(search);
    }
}

extern "C" __declspec(dllexport) void sf_whisper_load_backends(const char* directory) {
    if (!directory || !*directory) { ggml_backend_load_all(); return; }
    preload_runtime_dependencies(utf8_to_wide(directory));
    ggml_backend_load_all_from_path(directory);
}

static ggml_backend_dev_t gpu_device() {
    for (size_t index = 0; index < ggml_backend_dev_count(); ++index) {
        auto* device = ggml_backend_dev_get(index);
        const auto type = ggml_backend_dev_type(device);
        if (type == GGML_BACKEND_DEVICE_TYPE_GPU || type == GGML_BACKEND_DEVICE_TYPE_IGPU) return device;
    }
    return nullptr;
}

extern "C" __declspec(dllexport) int sf_whisper_gpu_device_count() {
    int count = 0;
    for (size_t index = 0; index < ggml_backend_dev_count(); ++index) {
        const auto type = ggml_backend_dev_type(ggml_backend_dev_get(index));
        if (type == GGML_BACKEND_DEVICE_TYPE_GPU || type == GGML_BACKEND_DEVICE_TYPE_IGPU) ++count;
    }
    return count;
}

extern "C" __declspec(dllexport) const char* sf_whisper_gpu_device_description() {
    auto* device = gpu_device();
    return device ? ggml_backend_dev_description(device) : "";
}

static std::string escape_json(const char* value) {
    std::ostringstream escaped;
    for (const unsigned char c : std::string(value ? value : "")) {
        switch (c) { case '\\': escaped << "\\\\"; break; case '"': escaped << "\\\""; break; case '\n': escaped << "\\n"; break; case '\r': escaped << "\\r"; break; case '\t': escaped << "\\t"; break;
        default: if (c < 0x20) { char buffer[7]; std::snprintf(buffer, sizeof(buffer), "\\u%04x", c); escaped << buffer; } else escaped << c; }
    }
    return escaped.str();
}

extern "C" __declspec(dllexport) sf_whisper_context* sf_whisper_load(const char* model_path, bool use_gpu, char** error) {
    try { auto parameters = whisper_context_default_params(); parameters.use_gpu = use_gpu; auto* context = whisper_init_from_file_with_params(model_path, parameters); if (!context) { set_error(error, "whisper.cpp could not load the selected model."); return nullptr; } auto* handle = new sf_whisper_context(); handle->context = context; return handle; }
    catch (const std::exception& exception) { set_error(error, exception.what()); return nullptr; } catch (...) { set_error(error, "whisper.cpp failed while loading the selected model."); return nullptr; }
}
extern "C" __declspec(dllexport) void sf_whisper_unload(sf_whisper_context* handle) { if (!handle) return; whisper_free(handle->context); delete handle; }
extern "C" __declspec(dllexport) void sf_whisper_cancel(sf_whisper_context* handle) { if (handle) handle->cancel_generation.fetch_add(1); }
extern "C" __declspec(dllexport) void sf_whisper_free_string(char* value) { CoTaskMemFree(value); }
extern "C" __declspec(dllexport) int sf_whisper_transcribe(sf_whisper_context* handle, const float* samples, int sample_count, const char* language, const char* prompt, int threads, char** result_json, char** error) {
    if (!handle || !samples || sample_count <= 0 || !result_json) { set_error(error, "Invalid whisper.cpp transcription request."); return -1; }
    std::lock_guard lock(handle->gate);
    // A generation counter instead of a boolean: a cancel arriving between lock and reset
    // is no longer swallowed.
    const auto generation = handle->cancel_generation.load();
    sf_abort_data abort_data{handle, generation};
    // Greedy with a small best-of keeps the decoder near beam-search quality but needs
    // far fewer decoder passes (the default greedy best_of and beam search both run 5).
    auto parameters = whisper_full_default_params(WHISPER_SAMPLING_GREEDY);
    // Fast decoding trades a second greedy candidate and most temperature retries for
    // a 4x shorter worst case. The fallback still runs at 0, 0.5 and 1.0 temperature.
    const bool fast = fast_decoding.load();
    parameters.greedy.best_of = fast ? 1 : 2;
    parameters.temperature_inc = fast ? 0.5f : 0.2f;
    parameters.n_threads = threads > 0 ? threads : 1;
    // Only encode the audio that is there (plus two seconds of margin) instead of always
    // padding to the full 30 second window. Short dictations get a much smaller encoder.
    parameters.audio_ctx = std::min(1500, std::max(256, sample_count / 320 + 100));
    parameters.initial_prompt = prompt && *prompt ? prompt : nullptr; parameters.suppress_nst = true; parameters.no_speech_thold = 0.6f; parameters.entropy_thold = 2.4f; parameters.temperature = 0.0f; parameters.temperature_inc = 0.2f; parameters.print_progress = false; parameters.print_realtime = false; parameters.print_timestamps = false; parameters.abort_callback = should_abort; parameters.abort_callback_user_data = &abort_data;
    std::string resolved_language;
    if (language && std::strcmp(language, "auto") != 0) resolved_language = language;
    else resolved_language = "auto";
    // whisper.cpp runs its language detection inside the same call when the language is
    // "auto". Setting detect_language would make it return right after the detection and
    // skip the transcription completely, so it stays off.
    parameters.language = resolved_language.c_str();
    parameters.detect_language = false;
    const int status = whisper_full(handle->context, parameters, samples, sample_count);
    if (handle->cancel_generation.load() != generation) return 1;
    if (status != 0) { set_error(error, "whisper.cpp could not transcribe this audio."); return status; }
    std::ostringstream json; const char* detected = whisper_lang_str(whisper_full_lang_id(handle->context));
    const int count = whisper_full_n_segments(handle->context);
    // Mean token probability over ordinary tokens: a real confidence, not an accuracy.
    double log_sum = 0; long long token_count = 0; const int eot = whisper_token_eot(handle->context);
    for (int index = 0; index < count; ++index)
    {
        const int tokens = whisper_full_n_tokens(handle->context, index);
        for (int token = 0; token < tokens; ++token)
        {
            if (whisper_full_get_token_id(handle->context, index, token) >= eot) continue;
            const float probability = whisper_full_get_token_p(handle->context, index, token);
            if (probability > 0) { log_sum += std::log((double)probability); ++token_count; }
        }
    }
    const double confidence = token_count > 0 ? std::exp(log_sum / (double)token_count) : 0.0;
    json << "{\"language\":\"" << escape_json(detected) << "\",\"confidence\":" << confidence << ",\"segments\":[";
    for (int index = 0; index < count; ++index) { if (index) json << ','; json << "{\"startMs\":" << whisper_full_get_segment_t0(handle->context, index) * 10 << ",\"endMs\":" << whisper_full_get_segment_t1(handle->context, index) * 10 << ",\"text\":\"" << escape_json(whisper_full_get_segment_text(handle->context, index)) << "\"}"; }
    json << "]}"; const auto output = json.str(); *result_json = static_cast<char*>(CoTaskMemAlloc(output.size() + 1)); if (!*result_json) { set_error(error, "Klang could not allocate the transcription result."); return -2; } std::memcpy(*result_json, output.c_str(), output.size() + 1); return 0;
}
