$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "NcPulsa.Admin.Windows\NcPulsa.Admin.Windows.csproj"
$projectDir = Split-Path $project -Parent
$publishDir = Join-Path $PSScriptRoot "artifacts\win-x64"

function Assert-ReleaseSource {
    Write-Host "Memeriksa struktur source dan XAML..." -ForegroundColor Cyan
    if (!(Test-Path $project)) { throw "File project tidak ditemukan: $project" }

    $xamlFiles = Get-ChildItem -Path $projectDir -Filter "*.xaml" -Recurse
    foreach ($xaml in $xamlFiles) {
        try {
            [xml]$document = Get-Content -LiteralPath $xaml.FullName -Raw
        }
        catch {
            throw "XAML tidak valid: $($xaml.FullName) — $($_.Exception.Message)"
        }

        $names = @{}
        $handlers = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        $eventNames = @("Click", "Loaded", "Unloaded", "SelectionChanged", "Checked", "Unchecked", "TextChanged", "PasswordChanged", "Closing", "Closed", "KeyDown", "KeyUp", "MouseDoubleClick")

        foreach ($element in $document.SelectNodes("//*")) {
            foreach ($attribute in $element.Attributes) {
                if ($attribute.LocalName -eq "Name" -and $attribute.NamespaceURI -eq "http://schemas.microsoft.com/winfx/2006/xaml") {
                    if ($names.ContainsKey($attribute.Value)) {
                        throw "x:Name ganda '$($attribute.Value)' pada $($xaml.Name)"
                    }
                    $names[$attribute.Value] = $true
                }
                if ($eventNames -contains $attribute.LocalName -and -not [string]::IsNullOrWhiteSpace($attribute.Value)) {
                    [void]$handlers.Add($attribute.Value.Trim())
                }
            }
        }

        if ($handlers.Count -gt 0) {
            $codeBehind = Join-Path $xaml.DirectoryName ($xaml.BaseName + ".xaml.cs")
            if (!(Test-Path $codeBehind)) {
                throw "Code-behind tidak ditemukan untuk $($xaml.Name)"
            }
            $source = Get-Content -LiteralPath $codeBehind -Raw
            foreach ($handler in $handlers) {
                if ($source -notmatch ([regex]::Escape($handler) + '\s*\(')) {
                    throw "Event handler '$handler' tidak ditemukan pada $codeBehind"
                }
            }
        }

        Write-Host ("  OK {0} — {1} kontrol bernama, {2} event handler" -f $xaml.Name, $names.Count, $handlers.Count)
    }
}

Write-Host "Memeriksa .NET SDK..."
$sdks = dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not $sdks) { throw ".NET SDK tidak ditemukan. Pasang .NET 10 SDK terlebih dahulu." }
$sdks | Write-Host
if (-not ($sdks -match '^10\.')) { throw "Project ini membutuhkan .NET 10 SDK. SDK yang terdeteksi belum memuat versi 10.x." }

Assert-ReleaseSource

Write-Host "Restore project..."
dotnet restore $project
if ($LASTEXITCODE -ne 0) { throw "Restore gagal." }

Write-Host "Build dan publish aplikasi WPF untuk Windows x64..."
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Publish gagal." }

$exe = Join-Path $publishDir "NcPulsa.Admin.Windows.exe"
if (!(Test-Path $exe)) { throw "EXE tidak ditemukan pada output publish." }
$file = Get-Item -LiteralPath $exe
if ($file.Length -lt 1000000) { throw "Ukuran EXE tidak wajar (< 1 MB); periksa hasil publish." }

Write-Host ""
Write-Host "BUILD RELEASE BERHASIL" -ForegroundColor Green
Write-Host ("EXE : {0}" -f $exe)
Write-Host ("Size: {0:N2} MB" -f ($file.Length / 1MB))
Write-Host ("Waktu: {0}" -f $file.LastWriteTime)
Write-Host "Catatan: uji login server, hak akses admin/kasir, riwayat, cetak struk, dan printer sebelum dipakai operasional."
