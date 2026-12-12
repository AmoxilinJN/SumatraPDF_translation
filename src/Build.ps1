param([switch]$Check)
$ErrorActionPreference = 'Stop'
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path -LiteralPath "$net\csc.exe" -PathType Leaf)) { throw '需要 Windows 64 位系统和 .NET Framework 4.8 编译器。' }
$output = Join-Path (Split-Path -Parent $PSScriptRoot) 'build'
if ((Test-Path -LiteralPath $output) -and ((Get-Item -LiteralPath $output).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw '构建目录是链接，已停止。' }
[void][IO.Directory]::CreateDirectory($output)
$refs = 'System.Net.Http','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\UIAutomationClient','WPF\UIAutomationTypes'
$opts = @('/nologo','/codepage:65001','/optimize+','/resource:Panel.xaml,Panel.xaml')
foreach ($ref in $refs) { $opts += '/r:' + (Join-Path $net "$ref.dll") }
$src = @('Selection.cs','Translate.cs','PaperTranslate.cs')
Push-Location -LiteralPath $PSScriptRoot
try {
    & "$net\csc.exe" @opts /target:winexe "/out:$output\PaperTranslate.exe" @src
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Check) {
        & "$net\csc.exe" @opts /target:exe "/out:$output\Check.exe" /main:Check @src Check.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        Push-Location -LiteralPath $output
        try {
            & .\Check.exe
            if ($LASTEXITCODE) { throw 'Test failed' }
        } finally { Pop-Location }
    }
} finally { Pop-Location }
