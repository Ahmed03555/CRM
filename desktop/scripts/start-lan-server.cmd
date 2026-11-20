@echo off
setlocal
if not exist "%LOCALAPPDATA%\MizanCRM\ServerData" mkdir "%LOCALAPPDATA%\MizanCRM\ServerData"
"%~dp0server\Crm.Retail.Server.exe" --data-dir "%LOCALAPPDATA%\MizanCRM\ServerData" --urls "http://0.0.0.0:5271"
pause
