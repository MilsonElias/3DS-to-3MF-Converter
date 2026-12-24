@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319

echo Compilando 3DForge_PrintConverter.exe (e 3DSto3MFConverter.exe)...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /utf8output ^
  /win32icon:"%~dp0assets\app.ico" ^
  /out:"%~dp03DSto3MFConverter.exe" ^
  /r:"%FX%\WPF\PresentationFramework.dll" ^
  /r:"%FX%\WPF\PresentationCore.dll" ^
  /r:"%FX%\WPF\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Xml.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /r:"%FX%\System.IO.Compression.dll" ^
  /r:"%FX%\System.IO.Compression.FileSystem.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  "%~dp0src\Models\MeshData.cs" ^
  "%~dp0src\Formats\TextureLoader.cs" ^
  "%~dp0src\Formats\ThreeDsReader.cs" ^
  "%~dp0src\Formats\ThreeDsWriter.cs" ^
  "%~dp0src\Formats\ThreeMfReader.cs" ^
  "%~dp0src\Formats\ThreeMfWriter.cs" ^
  "%~dp0src\Formats\StlFormat.cs" ^
  "%~dp0src\Formats\ObjFormat.cs" ^
  "%~dp0src\Formats\PlyReader.cs" ^
  "%~dp0src\Processing\MeshProcessor.cs" ^
  "%~dp0src\Processing\ThumbnailRenderer.cs" ^
  "%~dp0src\Services\ConversionService.cs" ^
  "%~dp0src\UI\ModernTheme.cs" ^
  "%~dp0src\UI\UrlInputDialog.cs" ^
  "%~dp0src\UI\MainWindow.cs" ^
  "%~dp0src\Program.cs"

if %ERRORLEVEL% NEQ 0 (
    echo ERRO na compilacao!
    exit /b %ERRORLEVEL%
)
echo Compilado com sucesso: %~dp03DSto3MFConverter.exe
endlocal
