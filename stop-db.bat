@echo off
setlocal
set PG_BIN=Z:\pgsqllegit\bin
set PG_DATA=%~dp0.pgdata
echo [*] Stopping local PostgreSQL...
"%PG_BIN%\pg_ctl.exe" -D "%PG_DATA%" stop -m fast
pause
