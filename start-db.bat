@echo off
setlocal
set PG_BIN=Z:\pgsqllegit\bin
set PG_DATA=%~dp0.pgdata
set PG_LOG=%~dp0postgres.log

if not exist "%PG_DATA%\PG_VERSION" (
  echo [!] Initializing local PostgreSQL cluster in %PG_DATA%...
  echo postgres> "%~dp0.pgpass.tmp"
  "%PG_BIN%\initdb.exe" -D "%PG_DATA%" -U postgres -A scram-sha-256 --pwfile="%~dp0.pgpass.tmp" -E UTF8 --locale=C
  del "%~dp0.pgpass.tmp"
)

echo [*] Starting PostgreSQL on localhost:5432...
"%PG_BIN%\pg_ctl.exe" -D "%PG_DATA%" -l "%PG_LOG%" -o "-p 5432" start

set PGPASSWORD=postgres
"%PG_BIN%\psql.exe" -h localhost -p 5432 -U postgres -d postgres -tc "SELECT 1 FROM pg_database WHERE datname='admissions_db'" | findstr /r "1" >nul
if errorlevel 1 (
  "%PG_BIN%\psql.exe" -h localhost -p 5432 -U postgres -d postgres -c "CREATE DATABASE admissions_db;"
)

echo [OK] PostgreSQL is running on localhost:5432 (DB: admissions_db, user: postgres, pass: postgres).
echo Now you can press F5 in Visual Studio (Admissions.Api).
pause
