# Starts the local portable PostgreSQL server (data in D:\DeeSuitcase\pgdata).
$bin = 'D:\DeeSuitcase\pgsql\bin'
$data = 'D:\DeeSuitcase\pgdata'

& "$bin\pg_ctl.exe" -D $data status *> $null
if ($LASTEXITCODE -eq 0) { Write-Host 'PostgreSQL is already running.'; return }

Start-Process "$bin\pg_ctl.exe" -ArgumentList '-D', $data, '-l', "$data\server.log", 'start' -WindowStyle Hidden
Write-Host 'Starting PostgreSQL on localhost:5432 (the first start after a crash can take a minute)...'
