@echo off
echo Removing ClearCore Tasks...
schtasks.exe /delete /tn "ClearCore_Startup" /f >nul 2>&1
schtasks.exe /delete /tn "ClearCore_Shutdown" /f >nul 2>&1
schtasks.exe /delete /tn "Backuper_Startup" /f >nul 2>&1
schtasks.exe /delete /tn "Backuper_Shutdown" /f >nul 2>&1
echo Done.
pause
