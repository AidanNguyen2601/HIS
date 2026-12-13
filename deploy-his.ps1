<#
  Triển khai HIS bằng Docker (giống cách chạy HRM/ERP/DMS):
   - tạo .env với mật khẩu PostgreSQL ngẫu nhiên (lần đầu), giữ nguyên ở các lần sau
   - chọn cổng trống cho web (mặc định 8150) và PostgreSQL (mặc định 5433)
   - docker compose up -d --build, chờ web sẵn sàng, mở trình duyệt
   - ghi nhật ký vào deploy.log
  Tham số: -Rebuild (build lại image không dùng cache), -Reset (XÓA dữ liệu và tạo lại từ đầu), -NoBrowser
#>
param([switch]$Rebuild, [switch]$Reset, [switch]$NoBrowser)

# 'Continue': docker ghi tiến trình ra stderr – không coi là lỗi (PowerShell 5.1)
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$log = Join-Path $root 'deploy.log'

function Log([string]$msg, [string]$color = 'Gray') {
    $line = "[{0:yyyy-MM-dd HH:mm:ss}] {1}" -f (Get-Date), $msg
    Write-Host $line -ForegroundColor $color
    Add-Content -Path $log -Value $line -Encoding UTF8
}

function Test-PortFree([int]$port) {
    $l = $null
    try { $l = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Any, $port); $l.Start(); return $true }
    catch { return $false }
    finally { if ($l) { $l.Stop() } }
}

function Get-FreePort([int]$preferred) {
    for ($p = $preferred; $p -lt $preferred + 50; $p++) { if (Test-PortFree $p) { return $p } }
    throw "Không tìm được cổng trống từ $preferred"
}

function Read-Env {
    $h = @{}
    if (Test-Path .env) {
        Get-Content .env -Encoding UTF8 | Where-Object { $_ -match '^\s*([A-Z_]+)\s*=\s*(.*)$' } | ForEach-Object { $h[$Matches[1]] = $Matches[2].Trim() }
    }
    return $h
}

Log "===== Triển khai HIS =====" 'Cyan'

# 1. Docker
$dv = docker version --format '{{.Server.Version}}' 2>$null
if ($LASTEXITCODE -ne 0 -or -not $dv) { Log "Docker chưa chạy. Mở Docker Desktop rồi chạy lại." 'Red'; exit 1 }
Log "Docker: $dv"

# 2. Cấu hình .env
$envs = Read-Env
$running = (docker ps --format '{{.Names}}') -contains 'his-web'
$chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
# HIS_DB_PASSWORD: tài khoản quản trị (sao lưu, khôi phục); HIS_DB_APP_PASSWORD: tài khoản ứng dụng
foreach ($key in 'HIS_DB_PASSWORD', 'HIS_DB_APP_PASSWORD') {
    if (-not $envs[$key]) {
        $envs[$key] = -join (1..24 | ForEach-Object { $chars | Get-Random })
        Log "Tạo $key ngẫu nhiên (lưu trong .env)"
    }
}
if (-not $running) {
    $envs['HIS_WEB_PORT'] = Get-FreePort ([int]($(if ($envs['HIS_WEB_PORT']) { $envs['HIS_WEB_PORT'] } else { 8150 })))
    $envs['HIS_DB_PORT'] = Get-FreePort ([int]($(if ($envs['HIS_DB_PORT']) { $envs['HIS_DB_PORT'] } else { 5433 })))
}
# Giữ lại các khóa người vận hành tự thêm (API key, tài khoản ngân hàng, cổng người bệnh…)
$managed = 'HIS_DB_PASSWORD', 'HIS_DB_APP_PASSWORD', 'HIS_WEB_PORT', 'HIS_DB_PORT'
$lines = @("# Tạo bởi deploy-his.ps1 – KHÔNG chia sẻ file này") + ($managed | ForEach-Object { "$_=$($envs[$_])" })
$lines += $envs.Keys | Where-Object { $managed -notcontains $_ } | Sort-Object | ForEach-Object { "$_=$($envs[$_])" }
# UTF-8 không BOM để docker compose đọc đúng
[IO.File]::WriteAllLines((Join-Path (Get-Location).Path '.env'), [string[]]$lines)
Log "Cổng web: $($envs['HIS_WEB_PORT']) · cổng PostgreSQL: $($envs['HIS_DB_PORT'])"

# 3. Reset dữ liệu nếu yêu cầu
if ($Reset) {
    $ans = Read-Host "XÓA toàn bộ dữ liệu HIS (volume his_pgdata)? Gõ YES để xác nhận"
    if ($ans -ne 'YES') { Log "Hủy reset."; exit 0 }
    docker compose down -v 2>&1 | Tee-Object -Append -FilePath $log | Out-Null
    Log "Đã xóa dữ liệu cũ." 'Yellow'
}

# 4. Build & chạy
if ($Rebuild) { Log "Build lại image (không cache)…"; docker compose build --no-cache 2>&1 | Tee-Object -Append -FilePath $log }
Log "docker compose up -d --build …"
docker compose up -d --build 2>&1 | Tee-Object -Append -FilePath $log
if ($LASTEXITCODE -ne 0) { Log "docker compose lỗi – xem deploy.log" 'Red'; exit 1 }

# 5. Chờ web sẵn sàng
$url = "http://localhost:$($envs['HIS_WEB_PORT'])"
# Kiểm tra bằng địa chỉ IPv4 vì mặc định cổng chỉ mở trên 127.0.0.1
$probe = "http://127.0.0.1:$($envs['HIS_WEB_PORT'])"
if ($envs['HIS_WEB_BIND'] -and $envs['HIS_WEB_BIND'] -ne '0.0.0.0') { $probe = "http://$($envs['HIS_WEB_BIND']):$($envs['HIS_WEB_PORT'])" }
Log "Chờ HIS khởi động tại $url …"
$ok = $false
for ($i = 0; $i -lt 60; $i++) {
    try { $r = Invoke-WebRequest "$probe/Account/Login" -UseBasicParsing -TimeoutSec 3; if ($r.StatusCode -eq 200) { $ok = $true; break } } catch { }
    Start-Sleep -Seconds 2
}
if (-not $ok) {
    Log "HIS chưa phản hồi sau 2 phút. Nhật ký container:" 'Red'
    docker logs --tail 60 his-web 2>&1 | Tee-Object -Append -FilePath $log
    exit 1
}
Log "HIS đã chạy: $url  (tài khoản admin / Abc@123 – đổi mật khẩu sau khi đăng nhập)" 'Green'
if (-not $envs['HIS_WEB_BIND'] -and $envs['COMPOSE_PROFILES'] -notmatch 'https') {
    Log "Lưu ý: cổng HTTP chỉ mở cho máy này. Để máy khác truy cập, bật HTTPS (khuyên dùng) hoặc đặt HIS_WEB_BIND=0.0.0.0 trong .env – xem README." 'Yellow'
}
if (-not $NoBrowser) { Start-Process $url }
