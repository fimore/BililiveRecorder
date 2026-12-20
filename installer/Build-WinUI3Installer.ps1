[CmdletBinding()]
param(
    [Parameter()]
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string] $Version = '2.18.1.2'
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.TrimEnd([IO.Path]::DirectorySeparatorChar)
$projectPath = Join-Path $repositoryRoot 'BililiveRecorder.WinUI\BililiveRecorder.WinUI.csproj'
$publishDirectory = Join-Path $repositoryRoot 'artifacts\publish\win-x64'
$installerDirectory = Join-Path $repositoryRoot 'artifacts\installer'
$portablePath = Join-Path $installerDirectory "BililiveRecorder-WinUI3-$Version-win-x64-portable.zip"
$setupPath = Join-Path $installerDirectory "BililiveRecorder-WinUI3-$Version-win-x64-setup.exe"
$checksumsPath = Join-Path $installerDirectory 'SHA256SUMS.txt'
$expectedPrefix = $repositoryRoot + [IO.Path]::DirectorySeparatorChar

if (-not $publishDirectory.StartsWith($expectedPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Unsafe publish directory: $publishDirectory"
}

if (Test-Path -LiteralPath $publishDirectory) {
    Remove-Item -LiteralPath $publishDirectory -Recurse -Force
}

New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $installerDirectory -Force | Out-Null

$dotnetHome = Join-Path $repositoryRoot '.dotnet_home'
$env:DOTNET_CLI_HOME = $dotnetHome
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

dotnet restore $projectPath `
    -r win-x64 `
    -p:BililiveRecorderModernOnly=true `
    -p:RestoreBuildInParallel=false `
    -m:1
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed with exit code $LASTEXITCODE" }

dotnet clean $projectPath `
    -c Release `
    -r win-x64 `
    -p:BililiveRecorderModernOnly=true `
    -p:UpdateAssemblyInfo=false `
    -p:BuildInParallel=false `
    -m:1
if ($LASTEXITCODE -ne 0) { throw "dotnet clean failed with exit code $LASTEXITCODE" }

dotnet publish $projectPath `
    -c Release `
    -r win-x64 `
    --self-contained true `
    --no-restore `
    -o $publishDirectory `
    -p:BililiveRecorderModernOnly=true `
    -p:WindowsAppSDKSelfContained=true `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -p:UpdateAssemblyInfo=false `
    -p:UpdateVersionProperties=false `
    -p:Version=$Version `
    -p:FileVersion=$Version `
    -p:AssemblyVersion=$Version `
    -p:InformationalVersion="$Version-winui3" `
    -p:IncludeSourceRevisionInInformationalVersion=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:BuildInParallel=false `
    -p:UseSharedCompilation=false `
    -m:1
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Copy-Item -LiteralPath (Join-Path $repositoryRoot 'LICENSE') -Destination $publishDirectory
Copy-Item -LiteralPath (Join-Path $repositoryRoot 'NOTICE-WINUI3.md') -Destination $publishDirectory
Copy-Item -LiteralPath (Join-Path $repositoryRoot 'BililiveRecorder.WinUI\README.md') -Destination (Join-Path $publishDirectory 'README-WINUI3.md')

foreach ($requiredFile in 'BililiveRecorder.WinUI.exe', 'BililiveRecorder.WinUI.pri', 'App.xbf', 'MainWindow.xbf', 'coreclr.dll', 'hostfxr.dll', 'Microsoft.WindowsAppRuntime.dll', 'Microsoft.ui.xaml.dll', 'Microsoft.UI.pri', 'lib\miniffmpeg', 'LICENSE', 'NOTICE-WINUI3.md') {
    if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory $requiredFile))) {
        throw "Self-contained publish output is missing required file: $requiredFile"
    }
}

$compiledXamlCount = @(Get-ChildItem -LiteralPath $publishDirectory -Recurse -File -Filter '*.xbf').Count
if ($compiledXamlCount -lt 16) {
    throw "Self-contained publish output contains only $compiledXamlCount compiled XAML resource files; expected at least 16."
}

$publishedExecutable = Join-Path $publishDirectory 'BililiveRecorder.WinUI.exe'
$publishedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($publishedExecutable)
if ($publishedVersion.FileVersion -ne $Version) {
    throw "Published executable FileVersion '$($publishedVersion.FileVersion)' does not match release version '$Version'."
}
if ($publishedVersion.ProductVersion -ne "$Version-winui3") {
    throw "Published executable ProductVersion '$($publishedVersion.ProductVersion)' does not match release version '$Version-winui3'."
}

foreach ($target in $portablePath, $setupPath, $checksumsPath) {
    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Force
    }
}

Compress-Archive -Path (Join-Path $publishDirectory '*') -DestinationPath $portablePath -CompressionLevel Optimal

$isccCandidates = @(
    (Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }

$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) {
    throw 'Inno Setup 6 compiler (ISCC.exe) was not found.'
}

& $iscc "/DMyAppVersion=$Version" (Join-Path $PSScriptRoot 'BililiveRecorder.WinUI.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE" }

if (-not (Test-Path -LiteralPath $setupPath)) {
    throw "Installer was not generated: $setupPath"
}

$hashLines = foreach ($file in $setupPath, $portablePath) {
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($file))"
}
Set-Content -LiteralPath $checksumsPath -Value $hashLines -Encoding ascii

Write-Host "Release artifacts:"
Get-Item -LiteralPath $setupPath, $portablePath, $checksumsPath | Select-Object FullName, Length
