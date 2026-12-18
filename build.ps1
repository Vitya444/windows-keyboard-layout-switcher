param([string]$OutputPath = (Join-Path $PSScriptRoot 'LayoutSwitch.exe'))

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}

$sourceFiles = @('App.cs', 'Clipboard.cs', 'Layout.cs', 'Selection.cs', 'Startup.cs', 'WindowsInput.cs') |
    ForEach-Object { Join-Path $PSScriptRoot $_ }
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$icon = Join-Path $PSScriptRoot 'LayoutSwitch.ico'
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)

& $compiler /nologo /target:winexe /optimize+ /utf8output /codepage:65001 /warnaserror+ `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    "/win32manifest:$manifest" "/win32icon:$icon" "/resource:$icon,LayoutSwitch.Icon" "/out:$output" @sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'LayoutSwitch build failed.' }
