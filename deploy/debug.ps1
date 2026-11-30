<#
.SYNOPSIS
    Builds a debug version of StoryBox for the Raspberry Pi, copies it via SSH and runs it in the foreground,
    so Rider can attach to it (Run > Attach to Remote Process).

.DESCRIPTION
    1. dotnet publish (Debug, linux-arm64, self-contained)
    2. pack and copy to the Pi (scp), extract to ~/storybox-debug
    3. run deploy/debug-remote.sh on the Pi: stops the service, runs the debug build with the production
       data, and restarts the service after Ctrl+C

    Requirements: StoryBox installed on the Pi (deploy/install.sh), SSH access (key recommended),
    the SSH user is allowed to use sudo and is member of the groups gpio, spi and audio.

.EXAMPLE
    ./deploy/debug.ps1

.EXAMPLE
    ./deploy/debug.ps1 -HostName omabox.local -User omabox -Port 5000 -SkipBuild
#>
param(
    [string]$HostName = "omabox.local",
    [string]$User = "omabox",
    [int]$Port = 5000,
    # Reuse the last debug build.
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$repo = Split-Path $PSScriptRoot -Parent
$publishDir = Join-Path $repo "StoryBox.NET/bin/publish/debug-linux-arm64"
$archive = Join-Path ([IO.Path]::GetTempPath()) "storybox-debug.tar.gz"
$target = "$User@$HostName"

function Invoke-Native([string]$description, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) {
        throw "$description failed (exit code $LASTEXITCODE)."
    }
}

if (-not $SkipBuild) {
    Write-Host "==> Building debug version (linux-arm64)" -ForegroundColor Cyan
    Invoke-Native "dotnet publish" {
        dotnet publish (Join-Path $repo "StoryBox.NET") -c Debug -r linux-arm64 --self-contained -o $publishDir -nologo
    }
}

if (-not (Test-Path (Join-Path $publishDir "StoryBox.NET"))) {
    throw "No debug build found in $publishDir. Run without -SkipBuild."
}

Write-Host "==> Packing" -ForegroundColor Cyan
Invoke-Native "tar" { tar -czf $archive -C $publishDir . }

Write-Host "==> Copying to $target" -ForegroundColor Cyan
Invoke-Native "scp" { scp $archive (Join-Path $PSScriptRoot "debug-remote.sh") "${target}:/tmp/" }
Invoke-Native "ssh (extract)" {
    ssh $target "rm -rf ~/storybox-debug && mkdir -p ~/storybox-debug && tar -xzf /tmp/storybox-debug.tar.gz -C ~/storybox-debug && mv /tmp/debug-remote.sh ~/storybox-debug/ && rm /tmp/storybox-debug.tar.gz"
}
Remove-Item $archive -ErrorAction SilentlyContinue

Write-Host "==> Starting on $HostName (Ctrl+C stops the debug run and restarts the service)" -ForegroundColor Cyan
ssh -t $target "bash ~/storybox-debug/debug-remote.sh $Port"
