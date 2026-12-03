<#
.SYNOPSIS
  SalesPulse WebUI — Tailwind CSS v3.4 Standalone CLI: indir · derle · izle. Node.js / npm GEREKMEZ.

.EXAMPLE
  ./tools/tailwind/tailwind.ps1 -Install     # CLI'ı indirir, SHA-256'yı yayıncının sha256sums.txt'iyle doğrular
  ./tools/tailwind/tailwind.ps1              # Production derlemesi (minify) → wwwroot/css/app.css
  ./tools/tailwind/tailwind.ps1 -Watch       # Development: dosya değiştikçe yeniden derler (minify yok)

.NOTES
  Sürüm ve özet SABİTTİR (docs/frontend.md §3). Değiştirmek karar gerektirir (docs/decisions.md).
  İkili dosya depoya girmez (.gitignore: tools/tailwind/*.exe). Derlenmiş app.css depoya girer:
  CLI olmayan makinede de uygulama aynı CSS ile çalışır.
#>
param(
    [switch]$Install,
    [switch]$Watch
)

$ErrorActionPreference = 'Stop'

$Version  = 'v3.4.19'
$Asset    = 'tailwindcss-windows-x64.exe'
$Sha256   = 'a15158c4c5e0e7a75f7229bfe4986fe7710d2edc468b6f96c8981f78ab211347'  # sha256sums.txt, v3.4.19
$ToolDir  = $PSScriptRoot
$Exe      = Join-Path $ToolDir $Asset
$WebUi    = Resolve-Path (Join-Path $ToolDir '..\..\src\ZoeNurAnalytics.WebUI')

function Test-Cli {
    if (-not (Test-Path $Exe)) { return $false }
    return ((Get-FileHash $Exe -Algorithm SHA256).Hash.ToLowerInvariant() -eq $Sha256)
}

if ($Install -or -not (Test-Path $Exe)) {
    $url = "https://github.com/tailwindlabs/tailwindcss/releases/download/$Version/$Asset"
    Write-Host "Tailwind $Version indiriliyor: $url"
    Invoke-WebRequest -Uri $url -OutFile $Exe -UseBasicParsing
}

if (-not (Test-Cli)) {
    Remove-Item $Exe -Force -ErrorAction SilentlyContinue
    throw "Tailwind CLI SHA-256 doğrulaması başarısız; dosya silindi. Beklenen: $Sha256"
}

$cliArgs = @('-c', (Join-Path $WebUi 'tailwind.config.js'),
          '-i', (Join-Path $WebUi 'Styles\app.css'),
          '-o', (Join-Path $WebUi 'wwwroot\css\app.css'))

# Browserslist'in "caniuse-lite eski" bilgi notu derlemeyi etkilemez; gizlenir.
$env:BROWSERSLIST_IGNORE_OLD_DATA = '1'

Push-Location $WebUi
try {
    # Tailwind ilerleme mesajlarını stderr'e yazar: hata sayılmaz, başarı çıkış kodundan anlaşılır.
    $ErrorActionPreference = 'Continue'
    if ($Watch) { & $Exe @cliArgs --watch }
    else {
        & $Exe @cliArgs --minify 2>&1 | ForEach-Object { "$_".Trim() } | Where-Object { $_ -and $_ -ne 'System.Management.Automation.RemoteException' }
        if ($LASTEXITCODE -ne 0) { throw "Tailwind derlemesi başarısız ($LASTEXITCODE)." }
    }
}
finally { Pop-Location }
