@echo off
chcp 65001 >nul
cd /d "%~dp0"

echo.
echo   RIS Web Demo  -  http://localhost:5018
echo   关闭本窗口即停止服务
echo.

dotnet run --urls http://localhost:5018

echo.
echo 服务已退出，按任意键关闭窗口。
pause >nul
