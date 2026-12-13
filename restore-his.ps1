# Khôi phục CSDL từ bản sao lưu.
#   .\restore-his.ps1 -File backups\his_....dump          chỉ THỬ khôi phục vào CSDL tạm rồi xóa (không đụng dữ liệu thật)
#   .\restore-his.ps1 -File backups\his_....dump -Apply   THAY THẾ CSDL đang dùng (có hỏi xác nhận, tự sao lưu trước)
param(
    [Parameter(Mandatory)][string]$File,
    [switch]$Apply,
    [string]$DbContainer = 'his-db',
    [string]$WebContainer = 'his-web',
    [string]$Database = 'his_db',
    [string]$User = 'his_app',
    [string]$AppUser = 'his_web'
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $File).Path

function Invoke-Db { docker exec $DbContainer @args; if ($LASTEXITCODE -ne 0) { throw "Lệnh thất bại: $($args -join ' ')" } }

# Mật khẩu mã hóa bản sao lưu: biến môi trường, rồi .env, cuối cùng hỏi người dùng
function Get-Passphrase {
    if ($env:HIS_BACKUP_PASSPHRASE) { return $env:HIS_BACKUP_PASSPHRASE }
    $envFile = Join-Path $PSScriptRoot '.env'
    if (Test-Path $envFile) {
        foreach ($line in Get-Content -Encoding UTF8 $envFile) {
            if ($line -match '^\s*HIS_BACKUP_PASSPHRASE\s*=\s*(.+?)\s*$') { return $Matches[1].Trim('"', "'") }
        }
    }
    return $null
}

$encrypted = $source.EndsWith('.gpg')
$passphrase = Get-Passphrase
if ($encrypted -and -not $passphrase) {
    $secure = Read-Host 'Mật khẩu mã hóa bản sao lưu' -AsSecureString
    $passphrase = (New-Object System.Net.NetworkCredential('', $secure)).Password
}
$env:BACKUP_PASSPHRASE = $passphrase

docker cp $source "${DbContainer}:/tmp/restore.dump$(if ($encrypted) { '.gpg' })"
if ($LASTEXITCODE -ne 0) { throw "Không chép được bản sao lưu vào container $DbContainer (container đang chạy chưa?)" }
docker cp (Join-Path $PSScriptRoot 'ops\backup.sh') "${DbContainer}:/tmp/backup.sh"
if ($LASTEXITCODE -ne 0) { throw 'Không chép được ops\backup.sh vào container.' }
try {
    if ($encrypted) {
        docker exec -e BACKUP_PASSPHRASE $DbContainer bash /tmp/backup.sh decrypt /tmp/restore.dump.gpg /tmp/restore.dump
        if ($LASTEXITCODE -ne 0) { throw 'Không giải mã được: sai mật khẩu hoặc tệp hỏng. Dữ liệu chưa bị thay đổi.' }
    }
    # Luôn khôi phục thử trước: bản hỏng thì dừng ở đây, dữ liệu thật chưa bị đụng
    Invoke-Db dropdb -U $User --if-exists his_restore_check
    Invoke-Db createdb -U $User his_restore_check
    try {
        Invoke-Db pg_restore -U $User -d his_restore_check --no-owner --exit-on-error /tmp/restore.dump
        Write-Host 'Khôi phục thử thành công. Số dòng trong bản sao lưu:' -ForegroundColor Green
        'select ''Bệnh nhân'', count(*) from "Patients" union all select ''Hồ sơ'', count(*) from "Encounters" union all select ''Phiếu thu'', count(*) from "Payments" union all select ''Hồ sơ mới nhất'' || '': '' || coalesce(max("ReceivedAt")::text, ''-''), 0 from "Encounters";' |
            docker exec -i $DbContainer psql -U $User -d his_restore_check -A -F ' = ' -t
    }
    finally { Invoke-Db dropdb -U $User --if-exists his_restore_check }

    if (-not $Apply) { return }
    Write-Host "`nSẽ THAY THẾ toàn bộ CSDL '$Database' bằng bản $source." -ForegroundColor Yellow
    Write-Host 'Mọi dữ liệu nhập sau thời điểm sao lưu sẽ mất.' -ForegroundColor Yellow
    if ((Read-Host 'Gõ KHOI PHUC để tiếp tục') -cne 'KHOI PHUC') { Write-Host 'Đã hủy.'; return }

    docker stop $WebContainer | Out-Null
    $safety = "truoc_khoi_phuc_$(Get-Date -Format yyyyMMdd_HHmmss).dump"
    Invoke-Db pg_dump -U $User -Fc -f "/tmp/$safety" $Database
    New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'backups') | Out-Null
    if ($passphrase) {
        docker exec -e BACKUP_PASSPHRASE $DbContainer bash /tmp/backup.sh encrypt "/tmp/$safety" "/tmp/$safety.gpg"
        if ($LASTEXITCODE -ne 0) { throw 'Không mã hóa được bản sao an toàn – dừng, chưa thay đổi gì.' }
        $safety = "$safety.gpg"
    }
    docker cp "${DbContainer}:/tmp/$safety" (Join-Path $PSScriptRoot "backups\$safety")
    if ($LASTEXITCODE -ne 0) { throw 'Không lưu được bản sao an toàn – dừng, chưa thay đổi gì.' }
    Write-Host "Đã lưu dữ liệu hiện tại vào backups\$safety"

    Invoke-Db dropdb -U $User --force $Database
    Invoke-Db createdb -U $User $Database
    Invoke-Db pg_restore -U $User -d $Database --no-owner --exit-on-error /tmp/restore.dump
    # Bản khôi phục thuộc tài khoản quản trị: trả quyền sở hữu cho tài khoản ứng dụng
    docker cp (Join-Path $PSScriptRoot 'ops\db-app-role.sql') "${DbContainer}:/tmp/db-app-role.sql"
    if ($LASTEXITCODE -ne 0) { throw 'Không chép được ops\db-app-role.sql; chưa cấp lại quyền cho ứng dụng.' }
    docker exec -e HIS_APP_USER=$AppUser $DbContainer psql -q -U $User -d $Database -f /tmp/db-app-role.sql | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Không cấp lại được quyền cho $AppUser. Chạy lại: docker compose up -d" }
    docker start $WebContainer | Out-Null
    Write-Host 'Khôi phục xong.' -ForegroundColor Green
}
finally {
    $env:BACKUP_PASSPHRASE = $null
    docker exec $DbContainer sh -c 'rm -rf /tmp/restore.dump /tmp/restore.dump.gpg /tmp/db-app-role.sql /tmp/backup.sh /tmp/gnupg /tmp/truoc_khoi_phuc_*' | Out-Null
}
