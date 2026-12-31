$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Cache = Join-Path $Root ".patchover"
$ExeCache = Join-Path $Cache "Patchover.exe"
$Repo = "Torres999/Patchover"

function Say([string]$Text) {
    Write-Host $Text
}

function Get-ArchName {
    $arch = $env:PROCESSOR_ARCHITECTURE
    if ($env:PROCESSOR_ARCHITEW6432) {
        $arch = $env:PROCESSOR_ARCHITEW6432
    }
    switch ($arch.ToUpperInvariant()) {
        "ARM64" { return "arm64" }
        "AMD64" { return "x64" }
        default { throw "当前 Windows 架构暂不支持：$arch" }
    }
}

function Get-LocalExe {
    $candidates = @(
        (Join-Path $Root "src\Patchover.App\bin\Release\net10.0\Patchover.exe"),
        (Join-Path $Root "src\Patchover.App\bin\Debug\net10.0\Patchover.exe")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) {
            return $candidate
        }
    }
    return $null
}

function Start-Patchover([string]$Path) {
    if ($env:PATCHOVER_DRY_RUN -eq "1") {
        Say "DRY_RUN $Path"
        return
    }
    Start-Process -FilePath $Path -WorkingDirectory (Split-Path -Parent $Path)
}

function Save-ReleaseApp {
    $arch = Get-ArchName
    $asset = "Patchover-Windows-$arch.zip"
    $url = "https://github.com/$Repo/releases/latest/download/$asset"
    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("patchover-" + [guid]::NewGuid().ToString("N"))
    $zip = Join-Path $tmp $asset
    New-Item -ItemType Directory -Path $tmp | Out-Null

    Say "正在下载 Patchover（$arch）…"
    Say "Downloading Patchover ($arch)…"
    try {
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    }
    catch {
        Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
        throw "还没有可下载的安装包。请稍后重试，或到 https://github.com/$Repo/releases 查看。"
    }

    if (Test-Path $Cache) {
        Remove-Item -Recurse -Force $Cache
    }
    New-Item -ItemType Directory -Path $Cache | Out-Null
    Expand-Archive -Path $zip -DestinationPath $Cache -Force
    Remove-Item -Recurse -Force $tmp

    if (-not (Test-Path $ExeCache)) {
        $found = Get-ChildItem -Path $Cache -Filter "Patchover.exe" -Recurse | Select-Object -First 1
        if ($found) {
            Copy-Item $found.FullName $ExeCache -Force
        }
    }

    if (-not (Test-Path $ExeCache)) {
        throw "下载完成，但没有找到 Patchover.exe。"
    }
}

try {
    $local = Get-LocalExe
    if ($local) {
        Say "正在打开本机已构建的 Patchover…"
        Start-Patchover $local
        exit 0
    }

    if (Test-Path $ExeCache) {
        Say "正在打开 Patchover…"
        Start-Patchover $ExeCache
        exit 0
    }

    Save-ReleaseApp
    Say "正在打开 Patchover…"
    Start-Patchover $ExeCache
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
