# Stops the local portable PostgreSQL server cleanly. Do this before shutting down for the day.
& 'D:\DeeSuitcase\pgsql\bin\pg_ctl.exe' -D 'D:\DeeSuitcase\pgdata' -m fast stop
