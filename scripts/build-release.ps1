param(
    [ValidateSet('Release','Debug')][string]$Configuration='Release',
    [string]$Runtime='win-x64',
    [switch]$SkipTests,
    [switch]$SkipInstaller
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$dotnet=(Get-Command dotnet -ErrorAction Stop).Source
$output=Join-Path $root "dist/release/Klang"
$dist=Join-Path $root 'dist'

Write-Host "Klang release build ($Configuration, $Runtime, self-contained)"
if(Test-Path -LiteralPath $output){Remove-Item -LiteralPath $output -Recurse -Force}
New-Item -ItemType Directory -Force $output | Out-Null

if(!$SkipTests)
{
    & $dotnet test Klang.slnx -c $Configuration -v minimal
    if($LASTEXITCODE -ne 0){throw 'Tests failed. The release was not packaged.'}
}

# Self-contained publish: WPF runtime, embedded branding/seasonal resources, app content.
& $dotnet publish src/Klang.App -c $Configuration -r $Runtime --self-contained true -o $output '-p:PublishTrimmed=false' '-p:DebugType=None' '-p:DebugSymbols=false'
if($LASTEXITCODE -ne 0){throw 'dotnet publish failed.'}

# Native / third-party runtime files that are produced by build.ps1.
$native=Join-Path $root 'artifacts/native'
if(Test-Path -LiteralPath $native){Copy-Item -Path (Join-Path $native '*.dll') -Destination $output -Force}
else {Write-Warning "No native runtime in $native; run build.ps1 first for a complete speech build."}

if(Test-Path -LiteralPath 'scripts/package-dependencies.ps1')
{
    try { & 'scripts/package-dependencies.ps1' -Destination $output }
    catch { Write-Warning "Third-party dependency packaging skipped: $($_.Exception.Message)" }
}
if(Test-Path -LiteralPath 'scripts/package-qwen.ps1')
{
    try { & 'scripts/package-qwen.ps1' -Destination (Join-Path $output 'qwen') }
    catch { Write-Warning "Qwen sidecar packaging skipped: $($_.Exception.Message)" }
}

Copy-Item -LiteralPath 'THIRD-PARTY-NOTICES.md' -Destination $output -Force
if(Test-Path -LiteralPath 'resources/licenses'){Copy-Item -LiteralPath 'resources/licenses' -Destination (Join-Path $output 'licenses') -Recurse -Force}

foreach($required in @('Klang.App.exe','Klang.App.dll','THIRD-PARTY-NOTICES.md'))
{
    if(!(Test-Path -LiteralPath (Join-Path $output $required))){throw "Release package is missing $required."}
}

$zip=Join-Path $dist 'Klang-Portable-x64.zip'
if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip -Force}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($output,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
Write-Host "Portable package: $zip"

if(!$SkipInstaller)
{
    $props=[xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)
    $version=$props.Project.PropertyGroup.Version
    if([string]::IsNullOrWhiteSpace($version)){$version='0.1.3'}
    $iscc=(Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    if(!$iscc)
    {
        foreach($candidate in @('C:\Program Files (x86)\Inno Setup 6\ISCC.exe','C:\Program Files\Inno Setup 6\ISCC.exe'))
        { if(Test-Path -LiteralPath $candidate){$iscc=$candidate;break} }
    }
    if($iscc)
    {
        & $iscc "/DAppVersion=$version" (Join-Path $root 'installer/Klang.iss')
        if($LASTEXITCODE -ne 0){throw 'Inno Setup failed.'}
        Write-Host "Installer: $(Join-Path $dist 'Klang-Setup.exe')"
    }
    else { Write-Warning 'Inno Setup (ISCC.exe) is not installed; the portable package is ready but Klang-Setup.exe was not compiled.' }
}
