# Menjalankan ERP Klinik Multi-Cabang untuk demo:
#   - Portal pusat SimFaskes (landing utama, halaman klinik dan apotek): http://localhost:4200
#     Data setiap cabang diambil dari server lokal cabang itu.
#   - Server lokal SimFaskes per outlet (petugas): Klinik Utama 5181, Klinik Pratama 5182, Apotek 5183,
#     masing-masing dengan SERVER DATABASE (MariaDB) sendiri, seperti di lapangan tiap cabang punya server lokal:
#       Cloud ERP/VPS 3310, Klinik Utama 3311, Klinik Pratama 3312, Apotek 3313 (data di folder .erp-db, TIDAK ikut git).
#     Saat pertama kali, data lama dari MariaDB Laragon (3306) dipindahkan otomatis (database lama dibiarkan sebagai cadangan).
#   - Panel manajemen (owner, HR, keuangan, akunting, ...) di aplikasi SimFaskes: http://localhost:4200/dashboard/ringkasan-seluruh-outlet
#     Data dan aturannya dari sistem ERP repo ERPKLINIKV1 (server cloud, API port 5180).
#
# Pakai:  .\jalankan-erp.ps1                (build lalu jalankan semuanya)
#         .\jalankan-erp.ps1 -TanpaBuild    (langsung jalankan hasil build sebelumnya)
# Syarat: MariaDB Laragon terpasang (dipakai programnya saja); repo ERPKLINIKV1 ada di folder $ErpFolder.
#         MariaDB Laragon (3306) hanya perlu menyala SEKALI, saat data lama dipindahkan ke server database cabang.
#
# Token sinkron cabang (dibuat Super Admin di ERP: Manajemen Outlet > Daftar Outlet > Token sinkron / Ganti token)
# diisi di file token-sinkron.json (di folder ini, TIDAK ikut git). Cabang yang tokennya kosong jalan tanpa token.

param(
    [string]$ErpFolder = "C:\laragon\www\ERPKLINIKV1",
    [switch]$TanpaBuild,
    [switch]$Restart,
    [int]$PortPortal = 4200
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$run = Join-Path $root ".erp-run"
$api = Join-Path $run "api"
$web = Join-Path $root "frontend-angular\dist\frontend-angular\browser"

$mariadb = Get-ChildItem "C:\laragon\bin\mysql\mariadb-*\bin\mariadb.exe" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -First 1
if (-not $mariadb) { throw "MariaDB Laragon tidak ditemukan (C:\laragon\bin\mysql\mariadb-*)." }
$binDb = Split-Path $mariadb.FullName
$folderDb = Join-Path $root ".erp-db"

$portErp = @($PortPortal, 5180, 5181, 5182, 5183)
# Proses Angular/.NET yang baru berhenti kadang masih melepas socket beberapa detik.
# Cek ulang sebentar supaya tidak gagal karena listener transien, lalu tampilkan proses pemiliknya bila memang bentrok.
$pendengar = @()
for ($coba = 0; $coba -lt 4; $coba++) {
    # Get-NetTCPConnection bisa tidak menampilkan proses dari sesi non-elevated.
    # netstat tetap melihat listener sebenarnya, termasuk proses yang dibuat jendela launcher lain.
    $pendengar = @(netstat -ano -p tcp | ForEach-Object {
        if ($_ -match '^\s*TCP\s+\S+:(\d+)\s+\S+\s+LISTENING\s+(\d+)\s*$') {
            $port = [int]$matches[1]
            $pidProses = [int]$matches[2]
            if ($portErp -contains $port) {
                $proses = Get-Process -Id $pidProses -ErrorAction SilentlyContinue
                [PSCustomObject]@{ Port = $port; Pid = $pidProses; Proses = $proses.ProcessName }
            }
        }
    })
    if (-not $pendengar) { break }
    if ($coba -lt 3) { Start-Sleep -Seconds 1 }
}
if ($pendengar) {
    $unik = @($pendengar | Sort-Object Port, Pid -Unique)
    $rincian = $unik | ForEach-Object { "port $($_.Port) (PID $($_.Pid), $($_.Proses))" }
    if (-not $Restart) {
        Write-Host "ERP sudah berjalan: $($rincian -join '; ')." -ForegroundColor Yellow
        Write-Host "  Portal pusat  : http://localhost:$PortPortal" -ForegroundColor Yellow
        Write-Host "  Klinik Utama  : http://localhost:5181/staff/login" -ForegroundColor Yellow
        Write-Host "  Klinik Pratama: http://localhost:5182/staff/login" -ForegroundColor Yellow
        Write-Host "  Apotek        : http://localhost:5183/staff/login" -ForegroundColor Yellow
        Write-Host "Untuk menjalankan ulang layanan web/API tanpa mematikan database: .\jalankan-erp.ps1 -Restart -TanpaBuild" -ForegroundColor DarkGray
        return
    }
    Write-Host "Memulai ulang layanan ERP web/API..." -ForegroundColor Yellow
    foreach ($p in $unik) { Stop-Process -Id $p.Pid -Force -ErrorAction Stop }
    Start-Sleep -Seconds 2
}

 $cloudBe = Join-Path $ErpFolder "servercloud\backend"
if (-not (Test-Path (Join-Path $cloudBe "ServerCloud.Api.csproj"))) {
    throw "Repo ERP tidak ditemukan di $ErpFolder. Clone: git clone https://github.com/juraganjengkol99/ERPKLINIKV1.git $ErpFolder"
}

if (-not $TanpaBuild) {
    Write-Host "1/3 Build web SimFaskes..." -ForegroundColor Cyan
    Push-Location (Join-Path $root "frontend-angular")
    npx ng build --configuration development
    if ($LASTEXITCODE -ne 0) { Pop-Location; throw "Build web gagal." }
    Pop-Location

    Write-Host "2/3 Build API SimFaskes..." -ForegroundColor Cyan
    # Menjalankan ERP tidak perlu mengunduh paket lagi. Dependensi dipulihkan saat setup/update,
    # sehingga server lokal tetap bisa hidup ketika internet atau VPS sedang putus.
    dotnet build (Join-Path $root "backend\SimFaskes.Api") -c Release -o $api --no-restore --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Build API gagal." }
    Copy-Item (Join-Path $root "backend\SimFaskes.Api\appsettings*.json") $api -Force

    Write-Host "3/3 Build Cloud ERP C#..." -ForegroundColor Cyan
    dotnet build (Join-Path $cloudBe "ServerCloud.Api.csproj") -c Release --no-restore --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Build Cloud ERP C# gagal." }
}

function Jalankan($judul, $folder, $perintah) {
    $folderLog = Join-Path $run "logs"
    New-Item -ItemType Directory -Force $folderLog | Out-Null
    $namaLog = ($judul -replace '[^A-Za-z0-9._-]', '_')
    $fileLog = Join-Path $folderLog "$namaLog.log"
    $fileMulai = Join-Path $folderLog "$namaLog.ps1"
    # Jalankan melalui file .ps1 kecil agar tanda titik-koma di connection string dan token
    # tidak rusak oleh parsing Start-Process. Semua output juga disimpan untuk diagnosis.
    $isi = @"
`$host.UI.RawUI.WindowTitle = '$judul'
Set-Location '$folder'
& {
    $perintah
} *>&1 | Tee-Object -FilePath '$fileLog' -Append
"@
    Set-Content -Path $fileMulai -Value $isi -Encoding utf8
    Start-Process powershell.exe -ArgumentList @("-NoExit", "-ExecutionPolicy", "Bypass", "-File", $fileMulai) | Out-Null
}

# ---- Server database per cabang (MariaDB terpisah: folder data, port, dan jendela sendiri) ----
$serverDb = @(
    @{ Kunci = "cloud"; Judul = "Cloud ERP"; Port = 3310; Db = "erpklinik_cloud" },
    @{ Kunci = "klinikutama"; Judul = "Klinik Utama"; Port = 3311; Db = "erp_klinikutama" },
    @{ Kunci = "klinikpratama"; Judul = "Klinik Pratama"; Port = 3312; Db = "erp_klinikpratama" },
    @{ Kunci = "apotek"; Judul = "Apotek"; Port = 3313; Db = "erp_apotek" }
)

function Tunggu-Port($port, $detik) {
    for ($i = 0; $i -lt $detik * 2; $i++) {
        # Get-NetTCPConnection kadang tidak melihat listener MariaDB dari sesi non-elevated.
        # Tes TCP langsung bekerja untuk server lokal dan tidak bergantung pada izin inspeksi proses.
        if (Test-NetConnection -ComputerName 127.0.0.1 -Port $port -InformationLevel Quiet -WarningAction SilentlyContinue) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

function Sql($port, $perintah) {
    $hasil = & $mariadb.FullName --user=root --host=127.0.0.1 "--port=$port" --skip-ssl --default-character-set=utf8mb4 -N -B -e $perintah
    if ($LASTEXITCODE -ne 0) { throw "Perintah SQL gagal di port ${port}: $perintah" }
    return $hasil
}

# Jumlah baris tiap tabel (untuk memastikan data lama terpindah utuh).
function Hitung-Baris($port, $db) {
    $tabel = @(Sql $port "SELECT table_name FROM information_schema.tables WHERE table_schema='$db' AND table_type='BASE TABLE' ORDER BY table_name")
    if ($tabel.Count -eq 0) { return "" }
    return (Sql $port (($tabel | ForEach-Object { "SELECT '$_', COUNT(*) FROM ``$db``.``$_``" }) -join " UNION ALL ")) -join "`n"
}

function Siapkan-ServerDb($s) {
    $dir = Join-Path $folderDb $s.Kunci
    $ini = Join-Path $dir "my.ini"
    if (-not (Test-Path (Join-Path $dir "mysql"))) {
        Write-Host "  membuat server database $($s.Judul) (port $($s.Port))..." -ForegroundColor DarkGray
        New-Item -ItemType Directory -Force $dir | Out-Null
        & (Join-Path $binDb "mariadb-install-db.exe") "--datadir=$dir" "--port=$($s.Port)" --silent | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Gagal membuat server database $($s.Judul) di $dir." }
        # Pengaturan server disisipkan di bagian [mysqld] (sebelum [client]); hanya bisa diakses dari komputer ini.
        $isiIni = (Get-Content $ini -Raw) -replace '\[client\]', "bind-address=127.0.0.1`r`ncharacter-set-server=utf8mb4`r`ncollation-server=utf8mb4_unicode_ci`r`n[client]"
        Set-Content -Path $ini -Value $isiIni -Encoding ascii
    }
    if (-not (Test-NetConnection -ComputerName 127.0.0.1 -Port $s.Port -InformationLevel Quiet -WarningAction SilentlyContinue)) {
        Jalankan "DB $($s.Judul) :$($s.Port)" $dir "& '$(Join-Path $binDb 'mariadbd.exe')' '--defaults-file=$ini' --console"
        if (-not (Tunggu-Port $s.Port 40)) { throw "Server database $($s.Judul) (port $($s.Port)) tidak menyala. Lihat jendela 'DB $($s.Judul)'." }
    }
    # Sekali saja: pindahkan database lama cabang ini dari MariaDB Laragon (3306). Database lama tidak dihapus.
    $penanda = Join-Path $dir ".data-lama-dipindah"
    if (-not (Test-Path $penanda)) {
        if (-not (Test-NetConnection -ComputerName 127.0.0.1 -Port 3306 -InformationLevel Quiet -WarningAction SilentlyContinue)) {
            throw "Data lama $($s.Judul) ada di MariaDB Laragon (port 3306) yang sedang mati. Nyalakan Laragon (Start All) sekali ini saja supaya data dipindahkan, lalu jalankan ulang skrip ini."
        }
        if (Sql 3306 "SHOW DATABASES LIKE '$($s.Db)'") {
            Write-Host "  memindahkan data lama $($s.Db) ke server database $($s.Judul)..." -ForegroundColor DarkGray
            $file = Join-Path $folderDb "pindah-$($s.Kunci).sql"
            & (Join-Path $binDb "mariadb-dump.exe") --user=root --host=127.0.0.1 --port=3306 --skip-ssl --single-transaction --routines --triggers --events --default-character-set=utf8mb4 "--result-file=$file" --databases $s.Db
            if ($LASTEXITCODE -ne 0) { throw "Gagal mengambil data lama $($s.Db) dari port 3306." }
            Sql $s.Port "DROP DATABASE IF EXISTS ``$($s.Db)``" | Out-Null
            Sql $s.Port ("source " + ($file -replace '\\', '/')) | Out-Null
            if ((Hitung-Baris 3306 $s.Db) -ne (Hitung-Baris $s.Port $s.Db)) { throw "Jumlah data $($s.Db) di server baru berbeda dengan data lama. Pemindahan dibatalkan; cek $file." }
            Remove-Item $file
            Write-Host "  data $($s.Db) terpindah utuh (database lama di 3306 tetap ada sebagai cadangan)" -ForegroundColor DarkGray
        }
        Set-Content -Path $penanda -Value "Data lama dipindahkan dari MariaDB Laragon 3306 pada $(Get-Date -Format 'yyyy-MM-dd HH:mm')" -Encoding utf8
    }
    Sql $s.Port "CREATE DATABASE IF NOT EXISTS ``$($s.Db)`` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci" | Out-Null
}

Write-Host "Menyalakan server database tiap cabang..." -ForegroundColor Green
foreach ($s in $serverDb) { Siapkan-ServerDb $s }
$portDb = @{}; foreach ($s in $serverDb) { $portDb[$s.Kunci] = $s.Port }

Write-Host "Menyalakan server cloud ERP..." -ForegroundColor Green
$stateCloudRuntime = Join-Path $run "cloud_state.dotnet.json"
if (-not (Test-Path $stateCloudRuntime)) {
    # Snapshot awal tetap berasal dari ERP Cloud; sesudah itu runtime menulis salinan
    # lokalnya agar tidak berbenturan dengan izin folder repo Cloud.
    Copy-Item (Join-Path $cloudBe "Data\cloud_state.dotnet.json") $stateCloudRuntime -Force
}
Jalankan "Cloud ERP API C# :5180" $cloudBe "`$env:ASPNETCORE_ENVIRONMENT='Development'; `$env:CloudState__Path='$stateCloudRuntime'; dotnet .\bin\Release\net10.0\ServerCloud.Api.dll --urls http://localhost:5180"

$outlet = @(
    @{ Judul = "Klinik Utama :5181"; Port = 5181; Db = "erp_klinikutama"; Kode = "KLINIK01"; Erp = "klinikutama"; Nama = "Klinik Utama" },
    @{ Judul = "Klinik Pratama :5182"; Port = 5182; Db = "erp_klinikpratama"; Kode = "KLINIK02"; Erp = "klinikpratama"; Nama = "Klinik Pratama" },
    @{ Judul = "Apotek :5183"; Port = 5183; Db = "erp_apotek"; Kode = "APOTEK01"; Erp = "apotek"; Nama = "Apotek" }
)
# Token sinkron per cabang dari file lokal (kunci = id outlet di ERP: klinikutama, klinikpratama, apotek).
$fileToken = Join-Path $root "token-sinkron.json"
$token = @{}
if (Test-Path $fileToken) {
    $isiToken = Get-Content $fileToken -Raw | ConvertFrom-Json
    foreach ($p in $isiToken.PSObject.Properties) { $token[$p.Name] = [string]$p.Value }
}
# Bridging SATUSEHAT per cabang dari file lokal satusehat.json (TIDAK ikut git; contoh: satusehat.example.json).
$fileSatuSehat = Join-Path $root "satusehat.json"
$satuSehat = @{}
if (Test-Path $fileSatuSehat) {
    $isiSs = Get-Content $fileSatuSehat -Raw | ConvertFrom-Json
    foreach ($p in $isiSs.PSObject.Properties) { if ($p.Name -notlike '_*') { $satuSehat[$p.Name] = $p.Value } }
}
$urlSatuSehat = @{
    production = @{ Auth = "https://api-satusehat.kemkes.go.id/oauth2/v1"; Base = "https://api-satusehat.kemkes.go.id/fhir-r4/v1" }
    sandbox    = @{ Auth = "https://api-satusehat-stg.dto.kemkes.go.id/oauth2/v1"; Base = "https://api-satusehat-stg.dto.kemkes.go.id/fhir-r4/v1" }
}
function Env-SatuSehat($kunci) {
    $c = $satuSehat[$kunci]
    if (-not $c -or -not $c.clientId -or -not $c.clientSecret -or -not $c.organizationId) { return "" }
    $u = $urlSatuSehat[[string]$c.lingkungan]
    if (-not $u) { throw "satusehat.json ($kunci): lingkungan harus 'sandbox' atau 'production'." }
    foreach ($v in @($c.clientId, $c.clientSecret, $c.organizationId)) {
        if ([string]$v -notmatch '^[A-Za-z0-9._-]+$') { throw "satusehat.json ($kunci): client ID/secret/organization ID berisi karakter tidak valid (salin ulang tanpa spasi)." }
    }
    Write-Host "  bridging SATUSEHAT: $($c.lingkungan) (organization $($c.organizationId))" -ForegroundColor DarkGray
    return "`$env:SatuSehat__AuthUrl='$($u.Auth)'; `$env:SatuSehat__BaseUrl='$($u.Base)'; `$env:SatuSehat__ClientId='$($c.clientId)'; " +
        "`$env:SatuSehat__ClientSecret='$($c.clientSecret)'; `$env:SatuSehat__OrganizationId='$($c.organizationId)'; "
}

foreach ($o in $outlet) {
    Write-Host "Menyalakan server lokal $($o.Nama)..." -ForegroundColor Green
    $t = $token[$o.Erp]
    if ($t -and $t -notmatch '^[A-Za-z0-9_-]+$') { throw "Token $($o.Erp) di token-sinkron.json tidak valid (salin ulang dari ERP)." }
    if ($t) { Write-Host "  memakai token sinkron" -ForegroundColor DarkGray } else { Write-Host "  tanpa token sinkron (isi token-sinkron.json)" -ForegroundColor DarkYellow }
    $env_ = "`$env:ASPNETCORE_ENVIRONMENT='Development'; " +
        # Instance MariaDB Laragon per outlet hanya menerima koneksi loopback lokal;
        # nonaktifkan negosiasi TLS supaya MySqlConnector tidak mencoba kredensial Windows.
        "`$env:ConnectionStrings__Default='Server=127.0.0.1;Port=$($portDb[$o.Erp]);Database=$($o.Db);User=root;Password=;SslMode=None;'; " +
        "`$env:Outlet__Kode='$($o.Kode)'; `$env:Outlet__ErpId='$($o.Erp)'; `$env:Outlet__ErpNama='$($o.Nama)'; " +
        "`$env:Outlet__CloudUrl='http://localhost:5180/api'; `$env:Outlet__PortalUrl='http://localhost:$PortPortal'; `$env:Outlet__WebRoot='$web'; " +
        "`$env:Outlet__SyncToken='$t'; " + (Env-SatuSehat $o.Erp)
    Jalankan $o.Judul $api ($env_ + "dotnet SimFaskes.Api.dll --urls http://localhost:$($o.Port)")
}

Write-Host "Menyalakan portal pusat (landing utama)..." -ForegroundColor Green
$portal = "`$env:ASPNETCORE_ENVIRONMENT='Development'; `$env:Outlet__Portal='true'; " +
    "`$env:Outlet__Tujuan__KLINIK01='http://localhost:5181'; `$env:Outlet__Tujuan__KLINIK02='http://localhost:5182'; " +
    "`$env:Outlet__Tujuan__APOTEK01='http://localhost:5183'; `$env:Outlet__CloudWeb='http://localhost:4280'; " +
    "`$env:Outlet__WebRoot='$web'; "
Jalankan "Portal pusat :$PortPortal" $api ($portal + "dotnet SimFaskes.Api.dll --urls http://localhost:$PortPortal")

Write-Host ""
Write-Host "Semua server dinyalakan di jendela masing-masing (tunggu sekitar 30 detik):" -ForegroundColor Yellow
Write-Host "  Landing utama (pasien) : http://localhost:$PortPortal"
Write-Host "  Petugas Klinik Utama   : http://localhost:5181/staff/login"
Write-Host "  Petugas Klinik Pratama : http://localhost:5182/staff/login"
Write-Host "  Petugas Apotek         : http://localhost:5183/staff/login"
Write-Host "  Owner / manajemen      : http://localhost:$PortPortal/dashboard/ringkasan-seluruh-outlet"
Write-Host "Database per cabang : Cloud 3310, Klinik Utama 3311, Klinik Pratama 3312, Apotek 3313 (jendela 'DB ...')"
Write-Host "Untuk mematikan, tutup jendela-jendela tersebut (jendela DB paling akhir)."
