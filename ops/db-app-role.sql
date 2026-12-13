-- Tài khoản CSDL riêng cho ứng dụng: sở hữu CSDL HIS (để tự chạy migration) nhưng KHÔNG phải superuser,
-- nên lộ ứng dụng không kéo theo quyền trên máy chủ PostgreSQL (đọc ghi tệp, chạy lệnh, CSDL khác).
-- Chạy bằng tài khoản quản trị trên đúng CSDL HIS, chạy lại nhiều lần được.
--   HIS_APP_USER      tên tài khoản (mặc định his_web)
--   HIS_APP_PASSWORD  mật khẩu; để trống thì giữ nguyên mật khẩu đang có
\set ON_ERROR_STOP on
\set app_user his_web
\getenv app_user HIS_APP_USER
\set app_password ''
\getenv app_password HIS_APP_PASSWORD

SELECT format('CREATE ROLE %I', :'app_user') WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'app_user') \gexec
ALTER ROLE :"app_user" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
SELECT format('ALTER ROLE %I PASSWORD %L', :'app_user', :'app_password') WHERE :'app_password' <> '' \gexec

ALTER DATABASE :"DBNAME" OWNER TO :"app_user";
ALTER SCHEMA public OWNER TO :"app_user";
-- Sequence của cột identity đổi chủ theo bảng
SELECT format('ALTER TABLE public.%I OWNER TO %I', tablename, :'app_user') FROM pg_tables WHERE schemaname = 'public' \gexec
