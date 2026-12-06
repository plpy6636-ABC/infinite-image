@echo off
setlocal
rem ==========================================================
rem  重新编译 无限作图.exe（带图标）
rem  需要: Windows 自带 .NET Framework 4.x (无需安装)
rem ==========================================================

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [错误] 找不到 csc.exe
    pause
    exit /b 1
)

set OUT=D:\ai\InfiniteImage\无限作图.exe
set ICON=
if exist "%~dp0icon.ico" set ICON=/win32icon:"%~dp0icon.ico"

"%CSC%" /nologo /target:winexe /platform:anycpu /codepage:65001 /utf8output /optimize+ %ICON% ^
  /out:"%OUT%" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  "%~dp0ImageGen.cs"

if errorlevel 1 (
    echo.
    echo [失败] 编译出错, 请看上面的错误信息
    pause
    exit /b 1
)

echo.
echo [成功] 已生成: %OUT%
echo [提示] 重新编译会丢掉数字签名, 需要的话请重新签名
pause