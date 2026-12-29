$ErrorActionPreference = "Stop"
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $framework "csc.exe"
if (!(Test-Path -LiteralPath $csc)) { throw ".NET Framework x64 C# compiler not found." }
Push-Location $PSScriptRoot
try {
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /win32icon:assets\glance-monitor-blue.ico /out:GlanceMonitor.exe /reference:System.Windows.Forms.dll,System.Drawing.dll Monitor.cs Metrics.cs Readouts.cs Appearance.cs AppearanceDialog.cs LayerSurface.cs ResizeGeometry.cs Position.cs Startup.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
} finally { Pop-Location }
