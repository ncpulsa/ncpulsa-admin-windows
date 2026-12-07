$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "NcPulsa.Admin.Windows\NcPulsa.Admin.Windows.csproj"
$publishDir = Join-Path $PSScriptRoot "artifacts\win-x64"
Write-Host "Memeriksa .NET SDK..."
$sdks = dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not $sdks) { throw ".NET SDK tidak ditemukan. Pasang .NET 10 SDK terlebih dahulu." }
$sdks | Write-Host
if (-not ($sdks -match "^10\\.")) { throw "Project ini membutuhkan .NET 10 SDK. SDK yang terdeteksi belum memuat versi 10.x." }
Write-Host "Restore project..."
dotnet restore $project
if ($LASTEXITCODE -ne 0) { throw "Restore gagal." }
Write-Host "Build dan publish aplikasi WPF untuk Windows x64..."
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Publish gagal." }
$exe = Join-Path $publishDir "NcPulsa.Admin.Windows.exe"
if (!(Test-Path $exe)) { throw "EXE tidak ditemukan pada output publish." }
Write-Host ""
Write-Host "Selesai: $exe" -ForegroundColor Green
Write-Host "Jalankan EXE lalu pilih Buka Mode Demo (Tanpa Server) untuk uji tampilan."