[CmdletBinding()]
param([switch]$Uninstall, [ValidateRange(1,65535)][int]$ProxyPort)
$ErrorActionPreference = 'Stop'
$base = Join-Path $env:LOCALAPPDATA 'SumatraPDF'
$settings = Join-Path $base 'SumatraPDF-settings.txt'
$dest = Join-Path $base 'PaperTranslate'
$exe = Join-Path $dest 'PaperTranslate.exe'
$tokenFile = Join-Path $dest 'token.txt'
$portFile = Join-Path $dest 'port.txt'
$themeFile = Join-Path $dest 'theme.txt'
$reg = 'HKCU:\Software\Classes\sumatra-paper-cn'
$cmd = '"' + $exe + '" "%1"'
$token = if (Test-Path -LiteralPath $tokenFile) { [IO.File]::ReadAllText($tokenFile).Trim() }

if ($token -and $token -cnotmatch '^[0-9a-f]{32}$') { throw '安装标识无效，已停止。' }
if (Test-Path -LiteralPath $reg) {
    $commandKey = Get-Item -LiteralPath "$reg\shell\open\command" -ErrorAction SilentlyContinue
    if (!$token -or !$commandKey -or $commandKey.GetValue('') -ne $cmd -or
        (Get-Item -LiteralPath $reg).GetValue('PaperTranslateId') -cne $token) {
        throw '同名协议已被占用或修改，已保留原有注册表。'
    }
} elseif (!$Uninstall -and (Test-Path -LiteralPath 'HKLM:\Software\Classes\sumatra-paper-cn')) {
    throw '系统中已存在同名协议，安装已停止。'
}
if (Test-Path -LiteralPath $dest) {
    if ((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw '安装目录是链接，操作已停止。'
    }
    if (!$token -and (Get-ChildItem -LiteralPath $dest -Force | Where-Object { $_.Name -notmatch '^SumatraPDF-settings\.\d{8}-\d{6}-\d{3}\.bak$' })) {
        throw '安装目录已被其他文件占用。'
    }
}
if (!$token) {
    if ($Uninstall) { Write-Output '未发现本插件。'; return }
    $token = [Guid]::NewGuid().ToString('N')
}

# SumatraPDF uses UTF-8. Decode the BOM as U+FEFF so writing without a new BOM preserves both variants.
if (!(Test-Path -LiteralPath $settings -PathType Leaf)) { throw '未找到设置文件，请先运行已安装的 SumatraPDF。' }
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$original = $utf8.GetString([IO.File]::ReadAllBytes($settings))
$header = [regex]::Match($original, '(?m)^SelectionHandlers[ \t]*\[[ \t]*(\r?\n)')
if (!$header.Success) { throw '找不到 SelectionHandlers 设置块，已停止。' }
$nl = $header.Groups[1].Value
$prefix = 'sumatra-paper-cn://translate/' + $token + '/?q='
$uri = $prefix + '$' + '{selection}'
# The reader doubles dollar signs when it saves the settings.
$uriPattern = [regex]::Escape($prefix) + '\${1,2}\{selection\}'
$fields = '(?:[ \t]*\w+[ \t]*=[^\r\n]*\r?\n)*'
$item = [regex]::new('(?im)^[ \t]*\[[ \t]*\r?\n' + $fields + '[ \t]*URL[ \t]*=[ \t]*' +
    $uriPattern + '[ \t]*\r?\n' + $fields + '[ \t]*\][ \t]*(?:\r?\n|$)')
$updated = $item.Replace($original, '')
if ($updated -match '(?im)^[ \t]*URL[ \t]*=[ \t]*sumatra-paper-cn://') {
    throw '发现格式不同的同名菜单项，为避免重复或误删，已停止。'
}
if (!$Uninstall) {
    $entries = @("`t[", "`t`tURL = $uri", "`t`tName = Google 翻译（弹窗）", "`t`tKey = Ctrl + X", "`t]", '')
    $existing = $item.Match($original)
    $keyLine = [regex]::new('(?im)^([ \t]*Key[ \t]*=[ \t]*)[^\r\n]*')
    if ($item.Matches($original).Count -eq 1 -and $keyLine.IsMatch($existing.Value)) {
        $entry = $keyLine.Replace($existing.Value, '$1Ctrl + X', 1)
        $updated = $original.Remove($existing.Index, $existing.Length).Insert($existing.Index, $entry)
    } else { $updated = $updated.Insert($header.Index + $header.Length, ($entries -join $nl)) }
    $buildFile = Join-Path $PSScriptRoot 'src\Build.ps1'
    if (![IO.File]::Exists($buildFile)) { throw '缺少构建脚本。请解压完整源码包后重试。' }
    & $buildFile
    $compiledExe = Join-Path $PSScriptRoot 'build\PaperTranslate.exe'
    if (![IO.File]::Exists($compiledExe)) { throw '没有找到构建好的翻译程序。' }
    [void][IO.Directory]::CreateDirectory($dest)
    foreach ($name in 'PaperTranslate.exe', 'Setup.ps1') {
        $src = if ($name -eq 'PaperTranslate.exe') { $compiledExe } else { Join-Path $PSScriptRoot $name }
        $dst = Join-Path $dest $name
        if ($src -ne $dst -and (![IO.File]::Exists($dst) -or
            (Get-FileHash -LiteralPath $src).Hash -ne (Get-FileHash -LiteralPath $dst).Hash)) {
            [IO.File]::Copy($src, $dst, $true)
        }
        if (![IO.File]::Exists($dst)) { throw "缺少文件 $name" }
    }
    [IO.File]::WriteAllText($tokenFile, $token, $utf8)
    # By default the first popup asks for the user's local HTTP proxy port.
    if ($PSBoundParameters.ContainsKey('ProxyPort')) { [IO.File]::WriteAllText($portFile, [string]$ProxyPort, $utf8) }
    if (![IO.File]::Exists($themeFile)) { [IO.File]::WriteAllText($themeFile, 'dark', $utf8) }
    # Only this user gets the protocol. Windows passes one quoted argument directly to the EXE.
    if (!(Test-Path -LiteralPath $reg)) {
        [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Classes\sumatra-paper-cn\shell\open\command').Dispose()
    }
    Set-Item -LiteralPath $reg -Value 'URL:Sumatra Paper Translate'
    Set-ItemProperty -LiteralPath $reg -Name 'URL Protocol' -Value ''
    Set-ItemProperty -LiteralPath $reg -Name 'PaperTranslateId' -Value $token
    Set-Item -LiteralPath "$reg\shell\open\command" -Value $cmd
}

# Keep the backup local. Avoid replacing concurrent changes made by a running reader.
if ($updated -cne $original) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $backup = Join-Path $dest "SumatraPDF-settings.$stamp.bak"
    $temp = Join-Path $dest ([Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::WriteAllText($temp, $updated, $utf8)
        if ($original -cne $utf8.GetString([IO.File]::ReadAllBytes($settings))) {
            throw '阅读器刚刚更新了配置，请重试。'
        }
        [IO.File]::Replace($temp, $settings, $backup)
        Write-Output '已备份设置到 %LOCALAPPDATA%\SumatraPDF\PaperTranslate。'
    } finally {
        if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
    }
}
if ($Uninstall) {
    if (Test-Path -LiteralPath $reg) {
        foreach ($key in "$reg\shell\open\command", "$reg\shell\open", "$reg\shell", $reg) {
            if ((Get-Item -LiteralPath $key).SubKeyCount) { throw "保留含额外子项的注册表项 $key" }
            Remove-Item -LiteralPath $key
        }
    }
    foreach ($file in $exe, $portFile, $tokenFile, $themeFile, (Join-Path $dest 'Setup.ps1')) {
        if ([IO.File]::Exists($file)) { Remove-Item -LiteralPath $file }
    }
    Write-Output '已卸载。配置备份保留在 %LOCALAPPDATA%\SumatraPDF\PaperTranslate。'
} else {
    Write-Output '安装完成。在 PDF 中选中英文，按 Ctrl + X 开始翻译。'
    if (![IO.File]::Exists($portFile)) { Write-Output '首次翻译时，请在小窗中填写本机 HTTP 或混合代理端口。' }
}
