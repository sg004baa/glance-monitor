$ErrorActionPreference = "Stop"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path -LiteralPath $csc)) { throw ".NET Framework x64 C# compiler not found." }
Push-Location $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot "bin\tests"
    New-Item -ItemType Directory -Path $out -Force | Out-Null
    $tests = @(
        @{ Name = "TestReadouts"; Source = "Readouts.cs" },
        @{ Name = "TestAppearance"; Source = "Appearance.cs" },
        @{ Name = "TestResize"; Source = "ResizeGeometry.cs" },
        @{ Name = "TestStartup"; Source = "Startup.cs" },
        @{ Name = "TestPosition"; Source = "Position.cs" }
    )
    foreach ($test in $tests) {
        $exe = Join-Path $out ($test.Name + ".exe")
        & $csc /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ "/out:$exe" /reference:System.Drawing.dll ($test.Name + ".cs") $test.Source
        if ($LASTEXITCODE -ne 0) { throw "Test build failed: $($test.Name)" }
        & $exe
        if ($LASTEXITCODE -ne 0) { throw "Test failed: $($test.Name)" }
    }
} finally { Pop-Location }
