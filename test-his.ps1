# Chạy kiểm thử tự động. Tự tạo một PostgreSQL tạm trong Docker rồi xóa khi xong; không đụng tới CSDL đang dùng.
param([int]$Port = 5498)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$name = "his-test-db-$PID"
$password = [guid]::NewGuid().ToString('N')
docker run -d --rm --name $name -e POSTGRES_PASSWORD=$password -p "127.0.0.1:${Port}:5432" postgres:19 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Không khởi động được PostgreSQL tạm (Docker đang chạy chưa? cổng đã bị chiếm chưa?)' }
try {
    # Kiểm tra qua TCP: lúc khởi tạo, máy chủ tạm chỉ mở socket nội bộ
    foreach ($i in 1..60) { docker exec $name pg_isready -h 127.0.0.1 -U postgres | Out-Null; if ($LASTEXITCODE -eq 0) { break }; Start-Sleep -Seconds 1 }
    $env:HIS_TEST_DB = "Host=127.0.0.1;Port=$Port;Username=postgres;Password=$password;Database=postgres"
    dotnet test tests/HIS.Tests --nologo
    $code = $LASTEXITCODE
}
finally {
    Remove-Item Env:HIS_TEST_DB -ErrorAction SilentlyContinue
    docker stop $name | Out-Null
}
exit $code
