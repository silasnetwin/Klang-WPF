param([ValidateSet('Debug','Release')][string]$Configuration='Release',[string]$UpdateFeed='',[ValidatePattern('^[a-z0-9-]+$')][string]$UpdateChannel='stable',[switch]$SkipClean,[switch]$SkipNvidiaCuda,[switch]$NvidiaCuda)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$root=$PSScriptRoot
Set-Location -LiteralPath $root
$dotnet=Join-Path $root '.tools/dotnet/dotnet.exe'
if(!(Test-Path -LiteralPath $dotnet)) {
    $installed=Get-Command dotnet -ErrorAction SilentlyContinue
    if($installed -and ((& $installed.Source --list-sdks) -match '^10\.')) { $dotnet=$installed.Source }
    else {
        New-Item -ItemType Directory -Force '.tools' | Out-Null
        Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile '.tools/dotnet-install.ps1'
        & '.tools/dotnet-install.ps1' -Channel 10.0 -InstallDir (Join-Path $root '.tools/dotnet') -NoPath
    }
}
function Dotnet { & $dotnet @args; if($LASTEXITCODE -ne 0){throw "dotnet failed: $args"} }
$cmake=Get-Command cmake -ErrorAction SilentlyContinue
if(!$cmake) {
    $visualStudioCmake='C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
    if(Test-Path -LiteralPath $visualStudioCmake) { $cmake=Get-Item -LiteralPath $visualStudioCmake }
}
if(!$cmake) { throw 'CMake 3.21 or newer is required to build the pinned whisper.cpp native runtime. Install CMake, then rerun build.ps1.' }
$cmakePath=if($cmake -is [System.Management.Automation.CommandInfo]) { $cmake.Source } else { $cmake.FullName }
$parakeetBuild=Join-Path $root 'artifacts/parakeet-build'
$parakeetOut=Join-Path $root 'artifacts/parakeet-native'
$vcpkg=$null
if($env:VCPKG_ROOT -and (Test-Path -LiteralPath (Join-Path $env:VCPKG_ROOT 'vcpkg.exe'))) {
    $vcpkg=Join-Path $env:VCPKG_ROOT 'vcpkg.exe'
}
if(!$vcpkg) {
    $vcpkg=Get-ChildItem 'C:\Program Files\Microsoft Visual Studio\2022\*\VC\vcpkg\vcpkg.exe' -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if(!$vcpkg) {
    $command=Get-Command vcpkg -ErrorAction SilentlyContinue
    if($command) { $vcpkg=$command.Source }
}
if(!$vcpkg -or !(Test-Path -LiteralPath $vcpkg)) { throw 'vcpkg is required to build the pinned NeMo-Speech.cpp ASR runtime. Install the Visual Studio C++ workload or set VCPKG_ROOT.' }
& $vcpkg install '--triplet=x64-windows' '--x-feature=asr' '--feature-flags=manifests' '--x-manifest-root=third_party/NeMo-Speech.cpp' '--x-install-root=artifacts/vcpkg'
if($LASTEXITCODE -ne 0){throw 'vcpkg could not install the pinned NeMo-Speech.cpp ASR dependencies.'}
$vcpkgRoot=Split-Path -Parent $vcpkg
$parakeetToolchain=Join-Path $vcpkgRoot 'scripts/buildsystems/vcpkg.cmake'
$parakeetGenerator=@('-S','src/Klang.Parakeet.Native','-B',$parakeetBuild,'-A','x64',"-DCMAKE_TOOLCHAIN_FILE=$parakeetToolchain",'-DVCPKG_TARGET_TRIPLET=x64-windows',"-DVCPKG_INSTALLED_DIR=$(Join-Path $root 'artifacts/vcpkg')")
& $cmakePath @parakeetGenerator
if($LASTEXITCODE -ne 0){throw 'CMake configuration failed for KlangParakeetNative.'}
& $cmakePath --build $parakeetBuild --config $Configuration --target nemo_speech_asr_c
if($LASTEXITCODE -ne 0){throw 'CMake build failed for nemo_speech_asr_c.'}
New-Item -ItemType Directory -Force $parakeetOut | Out-Null
$parakeetDlls=@(
    Get-ChildItem -LiteralPath (Join-Path $parakeetBuild "bin/$Configuration") -Filter '*.dll' -ErrorAction SilentlyContinue
    Get-ChildItem -LiteralPath (Join-Path $root 'artifacts/vcpkg/x64-windows/bin') -Filter '*.dll' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^(abseil_dll|libprotobuf)\.dll$' }
) | Sort-Object FullName -Unique
if(!$parakeetDlls){throw 'NeMo-Speech.cpp build did not produce runtime DLLs.'}
Copy-Item -LiteralPath $parakeetDlls.FullName -Destination $parakeetOut -Force
$nativeBuild=Join-Path $root 'artifacts/native-build'
$nativeOut=Join-Path $root 'artifacts/native'
$enableVulkan = 'OFF'
if($env:VULKAN_SDK -or (Test-Path 'C:\VulkanSDK') -or (Get-Command glslc -ErrorAction SilentlyContinue)){
    $enableVulkan = 'ON'
    Write-Host "Vulkan SDK detected: building Whisper native with Vulkan GPU support."
} else {
    Write-Host "Vulkan SDK not found: building Whisper native CPU-only (install Vulkan SDK for GPU acceleration)."
}
$generator=@('-S','src/Klang.Transcription.Native','-B',$nativeBuild,'-A','x64',"-DKLANG_ENABLE_VULKAN=$enableVulkan")
& $cmakePath @generator
if($LASTEXITCODE -ne 0 -and $enableVulkan -eq 'ON'){
    Write-Host 'Vulkan Whisper build failed; retrying CPU-only.'
    if(Test-Path -LiteralPath $nativeBuild){ Remove-Item -LiteralPath $nativeBuild -Recurse -Force -ErrorAction SilentlyContinue }
    $enableVulkan = 'OFF'
    $generator=@('-S','src/Klang.Transcription.Native','-B',$nativeBuild,'-A','x64','-DKLANG_ENABLE_VULKAN=OFF')
    & $cmakePath @generator
}
if($LASTEXITCODE -ne 0){throw 'CMake configuration failed for KlangWhisperNative.'}
& $cmakePath --build $nativeBuild --config $Configuration --target KlangWhisperNative
if($LASTEXITCODE -ne 0){throw 'CMake build failed for KlangWhisperNative.'}
New-Item -ItemType Directory -Force $nativeOut | Out-Null
$nativeDlls=Get-ChildItem -LiteralPath $nativeBuild -Recurse -Filter '*.dll' | Where-Object { $_.Name -match '^(KlangWhisperNative|whisper|ggml)' }
if(!$nativeDlls){throw 'Native whisper.cpp build did not produce runtime DLLs.'}
Copy-Item -LiteralPath $nativeDlls.FullName -Destination $nativeOut -Force
# CUDA Whisper runtime. whisper.cpp v1.9.4 publishes no release binaries, but the b5130
# nightly was built from the exact v1.9.4 commit (927cfce) and ships the official cuBLAS
# 12.4 Windows x64 package. It is fetched instead of tracked (about 1.1 GB unpacked) and
# verified against the pinned SHA-256 before use. Without an NVIDIA GPU, or with
# -SkipNvidiaCuda, the CPU runtime above is the only one and nothing changes.
$cudaRuntime='12.4.0'
$cudaSha256='af520ddd034d985b55dfeea3e465ed93653ba2aee1a55e865033edc548c272a7'
$cudaCache=Join-Path $root 'artifacts/cuda'
$cudaArchive=Join-Path $cudaCache "whisper-cublas-$cudaRuntime-bin-x64.zip"
$cudaOut=Join-Path $root 'artifacts/native-cuda'
$hasNvidiaGpu=$false
$smi=Get-Command nvidia-smi -ErrorAction SilentlyContinue
if($smi){ try { $hasNvidiaGpu=[bool](& $smi.Source -L 2>$null) } catch { $hasNvidiaGpu=$false } }
if(!$SkipNvidiaCuda -and ($NvidiaCuda -or $hasNvidiaGpu)) {
    New-Item -ItemType Directory -Force $cudaCache | Out-Null
    if(!(Test-Path -LiteralPath $cudaArchive) -or (Get-FileHash -LiteralPath $cudaArchive -Algorithm SHA256).Hash -ne $cudaSha256) {
        Write-Host "Downloading the pinned whisper.cpp CUDA runtime $cudaRuntime (about 640 MiB)..."
        if(Test-Path -LiteralPath $cudaArchive){ Remove-Item -LiteralPath $cudaArchive -Force }
        try { Invoke-WebRequest "https://github.com/ggml-org/whisper.cpp/releases/download/b5130/whisper-cublas-$cudaRuntime-bin-x64.zip" -OutFile $cudaArchive }
        catch { throw "Could not download the pinned whisper.cpp CUDA runtime. Rerun with -SkipNvidiaCuda to build the CPU runtime only. $($_.Exception.Message)" }
    }
    if((Get-FileHash -LiteralPath $cudaArchive -Algorithm SHA256).Hash -ne $cudaSha256) { throw 'The whisper.cpp CUDA runtime archive does not match the pinned SHA-256.' }
    $cudaExtract=Join-Path $cudaCache "extract-$cudaRuntime"
    if(!(Test-Path -LiteralPath (Join-Path $cudaExtract '.complete'))) {
        if(Test-Path -LiteralPath $cudaExtract){ Remove-Item -LiteralPath $cudaExtract -Recurse -Force }
        Expand-Archive -LiteralPath $cudaArchive -DestinationPath $cudaExtract
        New-Item -ItemType File -Path (Join-Path $cudaExtract '.complete') -Force | Out-Null
    }
    $cudaIdentity="$cudaRuntime $cudaSha256"
    $cudaMarker=Join-Path $cudaOut '.runtime'
    if(!(Test-Path -LiteralPath $cudaMarker) -or (Get-Content -LiteralPath $cudaMarker -Raw).Trim() -ne $cudaIdentity) {
        $cudaRelease=Get-ChildItem -LiteralPath $cudaExtract -Directory -Recurse | Where-Object { $_.Name -eq 'Release' } | Select-Object -First 1
        if(!$cudaRelease){ throw 'The whisper.cpp CUDA runtime archive has no Release directory.' }
        $cudaPattern='^(whisper\.dll|ggml\.dll|ggml-base\.dll|ggml-cuda\.dll|ggml-cpu-.*\.dll|cudart64_.*\.dll|cublas64_.*\.dll|cublasLt64_.*\.dll)$'
        $cudaFiles=Get-ChildItem -LiteralPath $cudaRelease.FullName -File | Where-Object { $_.Name -match $cudaPattern }
        foreach($name in @('whisper.dll','ggml.dll','ggml-base.dll','ggml-cuda.dll','cudart64_12.dll','cublas64_12.dll','cublasLt64_12.dll')) {
            if(@($cudaFiles.Name) -notcontains $name) { throw "The whisper.cpp CUDA runtime is missing $name." }
        }
        if(Test-Path -LiteralPath $cudaOut){ Remove-Item -LiteralPath $cudaOut -Recurse -Force }
        New-Item -ItemType Directory -Force $cudaOut | Out-Null
        Copy-Item -LiteralPath $cudaFiles.FullName -Destination $cudaOut -Force
        Set-Content -LiteralPath $cudaMarker -Value $cudaIdentity
    }
    # The wrapper is rebuilt every time, so it is refreshed even when the CUDA payload is cached.
    Copy-Item -LiteralPath (Join-Path $nativeOut 'KlangWhisperNative.dll') -Destination $cudaOut -Force
    Write-Host "NVIDIA CUDA Whisper runtime ready: $cudaOut"
} else {
    if(Test-Path -LiteralPath $cudaOut){ Remove-Item -LiteralPath $cudaOut -Recurse -Force }
    Write-Host 'No NVIDIA GPU selected: packaging the CPU-only Whisper runtime.'
}
$dist=Join-Path $root 'dist'
if(!$SkipClean) {
    Dotnet clean Klang.slnx -c $Configuration -v quiet
    if(Test-Path -LiteralPath $dist) {
        if([IO.Path]::GetFullPath($dist) -ne [IO.Path]::Combine([IO.Path]::GetFullPath($root),'dist')) { throw 'Invalid dist path' }
        Remove-Item -LiteralPath $dist -Recurse -Force
    }
}
New-Item -ItemType Directory -Force $dist,'artifacts' | Out-Null
Dotnet restore Klang.slnx
Dotnet build Klang.slnx -c $Configuration --no-restore
Dotnet test Klang.slnx -c $Configuration --no-build --logger 'trx;LogFileName=tests.trx' --results-directory artifacts
Dotnet publish src/Klang.App -c $Configuration -r win-x64 --self-contained true -o (Join-Path $dist 'Klang') '-p:PublishTrimmed=false'
Dotnet publish src/Klang.Mcp -c $Configuration -r win-x64 --self-contained true -o (Join-Path $dist 'Klang') '-p:PublishTrimmed=false'
Copy-Item -LiteralPath $nativeDlls.FullName -Destination (Join-Path $dist 'Klang') -Force
if(Test-Path -LiteralPath $cudaOut) { Copy-Item -LiteralPath $cudaOut -Destination (Join-Path $dist 'Klang') -Recurse -Force }
Copy-Item -LiteralPath $parakeetDlls.FullName -Destination (Join-Path $dist 'Klang') -Force
if($UpdateFeed) {
    $feedUri=[Uri]$UpdateFeed
    if($feedUri.Scheme -ne 'https') { throw 'UpdateFeed must use HTTPS.' }
    @{ feed=$feedUri.AbsoluteUri; channel=$UpdateChannel } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dist 'Klang/klang-update.json') -Encoding utf8
}
& (Join-Path $root 'scripts/package-dependencies.ps1') -Destination (Join-Path $dist 'Klang')
& (Join-Path $root 'scripts/package-qwen.ps1') -Destination (Join-Path (Join-Path $dist 'Klang') 'qwen')
Copy-Item -LiteralPath 'THIRD-PARTY-NOTICES.md' -Destination (Join-Path $dist 'Klang')
Copy-Item -LiteralPath 'resources/licenses' -Destination (Join-Path $dist 'Klang') -Recurse -Force
Copy-Item -LiteralPath 'third_party/NeMo-Speech.cpp/THIRD_PARTY_NOTICES.md' -Destination (Join-Path $dist 'Klang/NeMo-Speech-THIRD_PARTY_NOTICES.md') -Force
$requiredRuntime=@('nemo_speech_asr_c.dll','nemo_speech_asr.dll','ggml.dll','ggml-base.dll','ggml-cpu.dll','abseil_dll.dll','libprotobuf.dll','vcomp140.dll')
foreach($name in $requiredRuntime) {
    if(!(Test-Path -LiteralPath (Join-Path (Join-Path $dist 'Klang') $name))) { throw "Release package is missing required runtime file $name." }
}
$cudaDist=Join-Path $dist 'Klang/native-cuda'
if(Test-Path -LiteralPath $cudaDist) {
    foreach($name in @('KlangWhisperNative.dll','whisper.dll','ggml.dll','ggml-base.dll','ggml-cuda.dll','cudart64_12.dll','cublas64_12.dll','cublasLt64_12.dll')) {
        if(!(Test-Path -LiteralPath (Join-Path $cudaDist $name))) { throw "Release package is missing CUDA runtime file native-cuda/$name." }
    }
}
$requiredQwen=@('python.exe','qwen_sidecar.py','Lib/site-packages/torch/__init__.py','Lib/site-packages/transformers/__init__.py','runtime-info.json')
foreach($name in $requiredQwen) {
    if(!(Test-Path -LiteralPath (Join-Path (Join-Path (Join-Path $dist 'Klang') 'qwen') $name))) { throw "Release package is missing required Qwen runtime file $name." }
}
$zip=Join-Path $dist 'Klang-Portable-x64.zip'
if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip -Force}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $dist 'Klang'),$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
Dotnet publish installer/Klang.Setup -c $Configuration -r win-x64 --self-contained true '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' -o (Join-Path $root 'artifacts/installer')
Copy-Item -LiteralPath 'artifacts/installer/Klang-Setup-x64.exe' -Destination $dist
Get-FileHash -LiteralPath $zip,(Join-Path $dist 'Klang-Setup-x64.exe') -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt')
Write-Host "Release artifacts: $dist"
