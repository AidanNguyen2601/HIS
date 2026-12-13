#!/usr/bin/env bash
# Sao lưu PostgreSQL định kỳ. "backup.sh once" để sao lưu ngay một bản.
# Biến: PGHOST, PGUSER, PGPASSWORD, PGDATABASE, KEEP_DAYS, BACKUP_DIR
set -u
dir="${BACKUP_DIR:-/backups}"
keep="${KEEP_DAYS:-14}"

backup() {
  local file="$dir/his_$(date +%Y%m%d_%H%M%S).dump"
  if pg_dump -Fc -f "$file.tmp" && pg_restore -l "$file.tmp" > /dev/null; then
    mv "$file.tmp" "$file"
    echo "$(date '+%F %T') Đã sao lưu $file ($(du -h "$file" | cut -f1))"
    # Chỉ dọn bản cũ sau khi đã có bản mới tốt
    find "$dir" -name 'his_*.dump' -type f -mtime "+$keep" -delete
    return 0
  fi
  rm -f "$file.tmp"
  echo "$(date '+%F %T') LỖI: sao lưu thất bại" >&2
  return 1
}

if [ "${1:-}" = "once" ]; then backup; exit $?; fi
while true; do
  if backup; then sleep 86400; else sleep 900; fi
done
