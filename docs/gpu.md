# GPU acceleration for Whisper (whisper.cpp)

Klang's Whisper path runs the pinned whisper.cpp v1.9.4 through
`src/Klang.Transcription.Native/KlangWhisperNative.cpp`. This document records how the
NVIDIA GeForce RTX 4060 is used without installing a CUDA or Vulkan SDK, and how the CPU
path stays the safe fallback.

## Findings (checked 2026-12-17)

- **whisper.cpp v1.9.4 publishes no binaries.** The GitHub release for the pinned tag has
  an empty asset list. The pinned source lives in `third_party/whisper.cpp`.
- **The b5130 nightly is the same code.** Its release targets commit `927cfce`, exactly the
  commit the v1.9.4 tag points at, and it does ship Windows x64 binaries:
  - `whisper-bin-x64.zip` (CPU)
  - `whisper-cublas-11.8.0-bin-x64.zip` (260 MiB)
  - `whisper-cublas-12.4.0-bin-x64.zip` (643 MiB / 674,539,285 bytes) - used by Klang
  - There is **no** Windows x64 Vulkan asset, so no prebuilt Vulkan runtime exists.
- **The ABI matches.** `whisper.dll` from the b5130 CUDA package exports the same 134
  `whisper_*` C functions as the locally built v1.9.4 `whisper.dll` (checked with
  `dumpbin /exports`). `ggml.dll` exports `ggml_backend_load_all_from_path` plus
  `ggml_backend_dev_count`/`dev_get`; `ggml-base.dll` exports `ggml_backend_dev_type`,
  `ggml_backend_dev_name` and `ggml_backend_dev_description`.
- **The RTX 4060 is covered.** ggml's default CUDA architecture list includes `89-real`
  (RTX 4000), so `ggml-cuda.dll` contains native Ada kernels.

## What build.ps1 does

`build.ps1` still builds the CPU runtime exactly as before into `artifacts/native`.
When an NVIDIA GPU is present (`nvidia-smi -L` returns a device) it additionally:

1. Downloads `whisper-cublas-12.4.0-bin-x64.zip` from the b5130 release into
   `artifacts/cuda/` (cached; not tracked by git).
2. Verifies the archive against the pinned SHA-256
   `af520ddd034d985b55dfeea3e465ed93653ba2aee1a55e865033edc548c272a7` before using it.
3. Extracts only the runtime files Klang needs into `artifacts/native-cuda` together with a
   copy of `KlangWhisperNative.dll`:

   | File | Size |
   | --- | --- |
   | `ggml-cuda.dll` | 519.7 MiB |
   | `cublasLt64_12.dll` | 451.6 MiB |
   | `cublas64_12.dll` | 95.4 MiB |
   | `ggml-cpu-*.dll` (9 variants) | 7.4 MiB |
   | `whisper.dll`, `ggml.dll`, `ggml-base.dll`, `cudart64_12.dll` | 2.5 MiB |
   | **Total** | **about 1.08 GiB** |

   `nvrtc64_120_0.dll` and the example executables in the archive are not needed:
   `ggml-cuda.dll` imports only `cudart64_12.dll`, `cublas64_12.dll` (which imports
   `cublasLt64_12.dll`), `ggml-base.dll` and the NVIDIA driver `nvcuda.dll`.
4. Copies `artifacts/native-cuda` into `dist/Klang/native-cuda`, so the portable zip and the
   installer payload grow by about 1.1 GiB unpacked.

Switches: `-SkipNvidiaCuda` keeps the build CPU-only, `-NvidiaCuda` forces the CUDA payload
on a machine where `nvidia-smi` is not on `PATH`. Without a GPU the CPU build is unchanged.

## Runtime selection

- `WhisperEngine` resolves `KlangWhisperNative` through a `DllImportResolver`. It tries, in
  order: `KLANG_NATIVE_RUNTIME_DIR` (development override), `native-cuda`,
  `native-vulkan`, then the CPU runtime next to the app.
- A GPU runtime directory must contain `KlangWhisperNative.dll`, `whisper.dll`, `ggml.dll`
  and `ggml-base.dll`, otherwise it is skipped. If the directory is complete but the DLL set
  cannot load, the CPU runtime is used (reported as `gpu_runtime_load_failed` when a GPU was
  requested).
- The GPU package registers its ggml backends dynamically, so Klang calls
  `sf_whisper_load_backends` (which runs `ggml_backend_load_all_from_path`) and preloads the
  CUDA runtime DLLs before `ggml-cuda.dll` is loaded. The CPU build is statically linked and
  never takes this path.
- `sf_whisper_gpu_device_count` reports GPU devices registered by the backends.
  `WhisperEngine.Load` passes `use_gpu = true` only when at least one GPU device exists and
  the user did not select CPU. `WhisperEngine.UsingGpu` is therefore true only after a GPU
  context actually loaded; a CPU fallback is never reported as GPU.
- If the GPU context fails to load, the model is retried with `use_gpu = false` on the same
  runtime (which still contains the ggml CPU backend) and `BackendNotice` reports the
  fallback.
- Vulkan: `build.ps1` builds Vulkan support when the Vulkan SDK is installed (unchanged).
  Since no prebuilt Windows x64 Vulkan runtime exists, there is no `native-vulkan` payload
  by default. A locally built one can be dropped into `native-vulkan` (or pointed at with
  `KLANG_NATIVE_RUNTIME_DIR`) and is picked automatically.

## Logging

Every backend decision writes one structured line, for example:

```
event=Speech stage=backend backend=cuda gpu_devices=1 device=NVIDIA GeForce RTX 4060
```

`backend` is `cuda`, `vulkan`, `gpu` or `cpu`; `reason` is added when the GPU was skipped
(`no_gpu_device`, `cpu_selected`, `gpu_load_failed`, `gpu_runtime_load_failed`). The record is
written to `%LOCALAPPDATA%\SilasNet\Klang\Logs\diagnostics.log` in the same format as
`SafeLog`. `Klang.Transcription` deliberately does not reference `Klang.Storage`, so the
record is written by a small internal writer (`SpeechDiagnostics`) instead of pulling the
persistence layer into the speech layer. Only identifiers are written, never audio or text.
`BackendNotice` additionally reports the first successful GPU activation and any CPU
fallback to the UI.

## Requirements and caveats

- CUDA 12.4 GA needs an NVIDIA Windows driver of at least 551.61 (528.33 with CUDA minor
  version compatibility). The RTX 4060 machine runs 610.88. An older driver makes the CUDA
  backend fail to initialize and Klang falls back to the CPU.
- The CUDA runtime DLLs, the VC++ runtime and `vcomp140.dll` must be resolvable. The release
  package already ships the CRT and OpenMP files in the app directory.
- **Licensing:** whisper.cpp is MIT (`third_party/whisper.cpp/LICENSE`). The NVIDIA CUDA
  runtime and cuBLAS DLLs are redistributed under the NVIDIA CUDA Toolkit EULA; they are
  fetched at build time and never committed. `THIRD-PARTY-NOTICES.md` should list the NVIDIA
  runtime before a public release (not changed here).
- The b5130 nightly asset can be pruned upstream. The archive stays usable from
  `artifacts/cuda/` after the first download; the SHA-256 pin then makes it reproducible.

## Verification

Verified without building the solution:

- archive SHA-256 matches the pin (`af520ddd...c272a7`);
- the 16-file payload selection was run against the real archive;
- `whisper_*` export parity (134 vs 134) and DLL dependencies checked with `dumpbin`;
- `KlangWhisperNative.cpp` compiles with MSVC (C++20) against the pinned headers;
- `WhisperEngine.cs` and `SpeechDiagnostics.cs` type-check with Roslyn against the net10
  reference assemblies;
- `build.ps1` parses with the PowerShell parser;
- **runtime check on the RTX 4060**: a throw-away harness preloaded the CUDA payload,
  loaded the freshly built wrapper, registered the backends and transcribed the 11 s JFK
  reference with the small model. `ggml_cuda_init` reported the RTX 4060 (compute
  capability 8.9), `sf_whisper_gpu_device_count` returned 1 (device `CUDA0`, description
  `NVIDIA GeForce RTX 4060`), and transcription took 174 ms cold / 112 ms warm on the GPU
  versus 629 ms / 598 ms on the CPU backend of the same runtime. The existing CPU runtime
  (no `native-cuda`) reported 0 GPU devices and transcribes normally.

Remaining end-to-end checks (need a full build on the RTX 4060 machine):

1. `./build.ps1` - confirm `artifacts/native-cuda` is produced, `dist/Klang/native-cuda`
   contains the payload, and the app still starts.
2. Run the app, dictate once, check `diagnostics.log` for `backend=cuda gpu_devices=1` and
   compare the warm JFK timing with the ~665 ms CPU baseline.
3. Select CPU in Settings and confirm the log switches to `backend=cpu reason=cpu_selected`
   with unchanged CPU latency.
4. Rename `native-cuda` away and confirm the app falls back to the CPU notice and still
   transcribes.
