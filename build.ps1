# Build the complete, installation-ready Easy Mode package from this source tree.
# Uses the official compiler and local references only. No post-build transforms.
param(
    [Parameter(Mandatory = $true)]
    [string] $SptRoot,
    [string] $DotNet = "dotnet",
    [string] $OutputDir = (Join-Path $PSScriptRoot "release")
)
$ErrorActionPreference = "Stop"
$version = "0.3.4"
$root = $PSScriptRoot
$SptRoot = (Resolve-Path -LiteralPath $SptRoot).Path
if (!(Test-Path (Join-Path $SptRoot "SPT_Runtime\SPTarkov.Server.Core.dll"))) {
    throw "SptRoot must point to an existing SPT 5.0.1 installation."
}
if (!(Test-Path (Join-Path $SptRoot "BepInEx\interop\Assembly-CSharp.dll"))) {
    throw "Required IL2CPP interop assemblies are missing. Initialize your own SPT 5.0.1 installation before building."
}
Push-Location $root
try {
    $sdkVersion = & $DotNet --version
    if ($LASTEXITCODE -ne 0 -or $sdkVersion -ne "10.0.405") {
        throw "This release is built with .NET SDK 10.0.405."
    }
    foreach ($project in @("server\Quartermaster.csproj", "client\Quartermaster.Client.csproj")) {
        & $DotNet build $project -c Release --no-incremental --configfile "$root\NuGet.Config" "-p:SptRoot=$SptRoot"
        if ($LASTEXITCODE -ne 0) {
            throw "Build failed: $project"
        }
    }
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
    $archive = Join-Path $OutputDir "Quartermaster-$version-Forge.zip"
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    # Archive only project-owned installation files, never game or SDK binaries.
    $files = [ordered]@{
        "BepInEx/plugins/Quartermaster/Quartermaster.Client.dll" = "$root\client\bin\Release\net10.0\Quartermaster.Client.dll"
        "LICENSE" = "$root\LICENSE"
        "SPT_Runtime/user/mods/Quartermaster/Quartermaster.dll" = "$root\server\bin\Release\net10.0\Quartermaster.dll"
        "SPT_Runtime/user/mods/Quartermaster/document-position.json" = "$root\assets\document-position.json"
        "SPT_Runtime/user/mods/Quartermaster/factory-positions.json" = "$root\assets\factory-positions.json"
        "SPT_Runtime/user/mods/Quartermaster/quartermaster.png" = "$root\assets\quartermaster.png"
        "SPT_Runtime/user/mods/Quartermaster/quest-locales.json" = "$root\assets\quest-locales.json"
        "SPT_Runtime/user/mods/Quartermaster/quest.json" = "$root\assets\quest.json"
    }
    $stream = [IO.File]::Open($archive, [IO.FileMode]::Create)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entryName in $files.Keys) {
                $entry = $zip.CreateEntry($entryName, [IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
                $inputFile = [IO.File]::OpenRead($files[$entryName])
                try {
                    $outputFile = $entry.Open()
                    try {
                        $inputFile.CopyTo($outputFile)
                    }
                    finally {
                        $outputFile.Dispose()
                    }
                }
                finally {
                    $inputFile.Dispose()
                }
            }
        }
        finally {
            $zip.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
    "$hash  $(Split-Path $archive -Leaf)" | Set-Content (Join-Path $OutputDir "SHA256SUMS.txt") -Encoding ascii
    Write-Output "Built $archive"
    Write-Output "SHA-256 $hash"
}
finally {
    Pop-Location
}
