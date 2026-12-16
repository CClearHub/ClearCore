@echo off
echo Removing ClearCore Tasks...
schtasks.exe /delete /tn "ClearCore_Startup" /f >nul 2>&1
schtasks.exe /delete /tn "ClearCore_Shutdown" /f >nul 2>&1
schtasks.exe /delete /tn "Savero_Startup" /f >nul 2>&1
schtasks.exe /delete /tn "Savero_Shutdown" /f >nul 2>&1
schtasks.exe /delete /tn "Backuper_Startup" /f >nul 2>&1
schtasks.exe /delete /tn "Backuper_Shutdown" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ClearCore" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ClearCore_Startup" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Savero" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Savero_Startup" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Backuper" /f >nul 2>&1
reg.exe delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Backuper_Startup" /f >nul 2>&1
echo Done.
pause
