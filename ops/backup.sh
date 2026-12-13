#!/usr/bin/env bash
# Sao lưu PostgreSQL định kỳ. "backup.sh once" để sao lưu ngay một bản.
# "backup.sh encrypt|decrypt <vào> <ra>" mã hóa/giải mã một tệp bằng BACKUP_PASSPHRASE.
# "backup.sh check" báo lỗi nếu 26 giờ qua không có bản sao lưu nào (dùng cho healthcheck).
# Biến: PGHOST, PGUSER, PGPASSWORD, PGDATABASE, KEEP_DAYS, BACKUP_DIR,
#       BACKUP_PASSPHRASE (có thì mã hóa AES-256), BACKUP_COPY_DIR (thư mục chép bản thứ hai)
set -u
dir="${BACKUP_DIR:-/backups}"
keep="${KEEP_DAYS:-14}"
pass="${BACKUP_PASSPHRASE:-}"
copy="${BACKUP_COPY_DIR:-}"

gpg_run() {
  export GNUPGHOME=/tmp/gnupg
  mkdir -p -m 700 "$GNUPGHOME"
  gpg --batch --quiet --yes --no-symkey-cache --pinentry-mode loopback --passphrase-fd 3 "$@" 3<<<"$pass"
}
encrypt() { gpg_run --symmetric --cipher-algo AES256 -o "$2" "$1"; }
decrypt() { gpg_run -o "$2" --decrypt "$1"; }

# Chỉ dọn bản cũ sau khi đã có bản mới tốt
prune() { find "$1" \( -name 'his_*.dump' -o -name 'his_*.dump.gpg' \) -type f -mtime "+$keep" -delete; }

# Báo kết quả vào CSDL để ứng dụng gửi cảnh báo. Lỗi ở đây không làm hỏng việc sao lưu.
report() {
  [ -n "${PGDATABASE:-}" ] || return 0
  psql -q -v ON_ERROR_STOP=1 -v kind="$1" -v msg="$2" >/dev/null 2>&1 <<'SQL' || true
insert into "SystemEvents" ("At", "Kind", "Key", "Message", "Attempts") values (localtimestamp, :'kind', 'backup', :'msg', 0);
SQL
}

fail() { echo "$(date '+%F %T') LỖI: $1" >&2; report backup-failed "Sao lưu: $1"; return 1; }

backup() {
  local file="$dir/his_$(date +%Y%m%d_%H%M%S).dump"
  if ! { pg_dump -Fc -f "$file.tmp" && pg_restore -l "$file.tmp" > /dev/null; }; then
    rm -f "$file.tmp"; fail "sao lưu thất bại"; return 1
  fi
  if [ -n "$pass" ]; then
    # Mã hóa xong phải giải mã đọc lại được thì mới giữ bản này
    if encrypt "$file.tmp" "$file.gpg.tmp" && decrypt "$file.gpg.tmp" "$file.check" && cmp -s "$file.tmp" "$file.check"; then
      mv "$file.gpg.tmp" "$file.gpg"; rm -f "$file.tmp" "$file.check"; file="$file.gpg"
    else
      rm -f "$file.tmp" "$file.gpg.tmp" "$file.check"; fail "mã hóa bản sao lưu thất bại"; return 1
    fi
  else
    mv "$file.tmp" "$file"
  fi
  echo "$(date '+%F %T') Đã sao lưu $file ($(du -h "$file" | cut -f1))"
  prune "$dir"
  if [ -n "$copy" ]; then
    local target="/backup-copy/$(basename "$file")"
    if cp "$file" "$target" && cmp -s "$file" "$target"; then
      echo "$(date '+%F %T') Đã chép bản thứ hai vào $copy"; prune /backup-copy
    else
      rm -f "$target"; fail "không chép được bản thứ hai vào $copy"; return 1
    fi
  fi
  touch "$dir/.last-success"
  report backup-ok "Đã sao lưu $(basename "$file")"
}

case "${1:-}" in
  once) backup; exit $? ;;
  encrypt) encrypt "$2" "$3"; exit $? ;;
  decrypt) decrypt "$2" "$3"; exit $? ;;
  check) [ -n "$(find "$dir/.last-success" -mmin -1560 2>/dev/null)" ]; exit $? ;;
esac
while true; do
  if backup; then sleep 86400; else sleep 900; fi
done
