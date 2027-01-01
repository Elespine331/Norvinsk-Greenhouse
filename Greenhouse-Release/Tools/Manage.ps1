#requires -Version 5.1
<#
.SYNOPSIS
  Norvinsk Greenhouse 1.0.0. Offline verification and reversible first install.
  From an extracted folder use -Action Check or Install -SptRoot 'D:\SPT'.
  From the installed Tools folder use -Action Verify or Uninstall.
#>
[CmdletBinding()]
param(
 [ValidateSet('Check','Install','Verify','Uninstall')][string]$Action='Check',
 [string]$SptRoot
)
Set-StrictMode -Version 2.0
$ErrorActionPreference='Stop'
$docs=Split-Path -Parent $PSScriptRoot
$source=Split-Path -Parent $docs
if (!$SptRoot) { $SptRoot=$source }
$game=(Get-Item -LiteralPath $SptRoot -Force).FullName.TrimEnd('\')
$client='BepInEx\plugins\NorvinskGreenhouse'
$server='SPT_Runtime\user\mods\Norvinsk-Harvest'
$parts=@($client,$server)
$contents='NorvinskGreenhouse'
$profile='SPT_Runtime\user\profiles'
function Confirm-PlainPath([string]$Name) {
    $p=[IO.Path]::GetFullPath($Name)
    while ($p) {
        $item=Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "不处理链接或联接目录 $p"}
        $p=[IO.Path]::GetDirectoryName($p)
    }
}
function Get-PlainFiles([string]$Directory) {
    Confirm-PlainPath $Directory
    foreach ($element in Get-ChildItem -Force -LiteralPath $Directory) {
        if ($element.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "请先检查链接 $($element.FullName)"}
        if ($element.PSIsContainer) { Get-PlainFiles $element.FullName } else { $element }
    }
}
function Confirm-Idle {
    foreach ($process in Get-Process -Name 'SPT.Server','SPT.Launcher','EscapeFromTarkov' -ErrorAction SilentlyContinue) {
        if (!$process.Path -or $process.Path.StartsWith(($game+'\'),[StringComparison]::OrdinalIgnoreCase)) {
            throw "请先正常退出目标游戏、启动器和服务端。$($process.ProcessName)"
        }
    }
}
function Test-Files([string]$Root,[bool]$AllowSettings) {
    $seen=@{}
    foreach ($line in Get-Content -LiteralPath "$docs\Runtime.sha256" -Encoding ASCII) {
        if ($line -notmatch '^([0-9a-fA-F]{64})  ([a-zA-Z0-9_./-]+)$'){ throw '清单格式不正确。' }
        $hash=$Matches[1]
        $relative=$Matches[2].Replace('/','\')
        if ($relative.Contains('..') -or !($relative.StartsWith($client+'\') -or $relative.StartsWith($server+'\')) -or $seen.ContainsKey($relative)) { throw '清单路径无效。' }
        $seen[$relative]=$true
        $f=Join-Path $Root $relative
        Confirm-PlainPath $f
        $config=$relative -in @("$server\G02-loot.json","$server\Harvest-market.json")
        if ($AllowSettings -and $config) {
            if (Test-Path -LiteralPath $f -PathType Leaf) {
                $null=Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json
                if ((Get-FileHash -LiteralPath $f).Hash -ne $hash){Write-Host "保留自定义配置 $relative"}
            } else {Write-Warning "缺少 $relative，将使用内置默认值。"}
        } elseif (!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f).Hash -ne $hash) { throw "缺少文件或内容不匹配 $relative" }
    }
    if ($seen.Count -ne 462 -or !$seen.ContainsKey("$client\NorvinskGreenhouse.dll") -or !$seen.ContainsKey("$server\Norvinsk.Harvest.dll")) {throw '清单不完整。'}
    foreach($part in $parts) {
        foreach($f in Get-PlainFiles "$Root\$part") {
            if(!$seen.ContainsKey($f.FullName.Substring($Root.Length+1))) { throw "模组目录存在清单外文件，请人工确认 $($f.Name)" }
        }
    }
    Write-Host "1.0.0 客户端、服务端、授权、模型和贴图核对通过。"
}
function Copy-ExactTree([string]$From,[string]$To) {
    if(Test-Path -LiteralPath $To) {throw "目标已存在 $To"}
    Confirm-PlainPath $To
    $files=@(Get-PlainFiles $From)
    [void][IO.Directory]::CreateDirectory($To)
    foreach ($f in $files) {
        $target=$To+$f.FullName.Substring($From.Length)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($f.FullName,$target,$false)
        if((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $f.FullName).Hash){throw '复制校验失败。'}
    }
}
function Move-Package([string]$From,[string]$To,[string[]]$Folders) {
    $done=New-Object System.Collections.Stack
    try {
        foreach($part in $Folders) {
            $a=Join-Path $From $part
            $b=Join-Path $To $part
            Confirm-PlainPath $a
            Confirm-PlainPath $b
            if(!(Test-Path -LiteralPath $a -PathType Container) -or (Test-Path -LiteralPath $b)) {throw "目录状态已变化 $part"}
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($b))
            [IO.Directory]::Move($a,$b)
            $done.Push($part)
        }
    } catch {
        while($done.Count) {
            $part=$done.Pop()
            [IO.Directory]::Move((Join-Path $To $part),(Join-Path $From $part))
        }
        throw
    }
}

try {
    Confirm-PlainPath $game
    Confirm-PlainPath $docs
    if(!$game -or $game.Length -lt 3) {throw '请选择具体 SPT 安装目录。'}
    foreach($f in 'EscapeFromTarkov.exe','SPT_Runtime\SPT.Server.exe','BepInEx\plugins\sptushonka\SPTushonka.Common.dll','EscapeFromTarkov_Data\sharedassets161.assets','EscapeFromTarkov_Data\sharedassets161.assets.resS') {
        if(!(Test-Path -LiteralPath "$game\$f" -PathType Leaf)) {throw "SPT 根目录缺少 $f"}
    }
    $eft=(Get-Item -LiteralPath "$game\EscapeFromTarkov.exe").VersionInfo.ProductVersion
    $spt=(Get-Item -LiteralPath "$game\SPT_Runtime\SPT.Server.exe").VersionInfo.ProductVersion
    Write-Host "EFT $eft | SPT $spt"
    if($Action -ne 'Uninstall' -and ($eft -notmatch '^1\.3\.5\.1-48982(?:-|$)' -or $spt -notmatch '^5\.0\.[01](?:[-+.]|$)')){throw '请检查安装目录。本工具只接受 EFT 48982 搭配 SPT 5.0.0 或 5.0.1。'}
    if($Action -in 'Install','Uninstall') { Confirm-Idle }
    $present=@($parts | Where-Object {Test-Path -LiteralPath "$game\$_"})
    if($Action -ne 'Uninstall') {
        foreach($dir in 'BepInEx\plugins','SPT_Runtime\user\mods'){
            foreach($dll in Get-PlainFiles "$game\$dir"){
                if($dll.Extension -ne '.dll'){continue}
                $rel=$dll.FullName.Substring($game.Length+1)
                if($rel -in "$client\NorvinskGreenhouse.dll","$server\Norvinsk.Harvest.dll"){continue}
                $name=$dll.BaseName
                try { $name=[Reflection.AssemblyName]::GetAssemblyName($dll.FullName).Name }
                catch [BadImageFormatException] { }
                if($name -in 'HideoutExtensions','HideoutExtensions.Server'){
                    Write-Warning "检测到 $name。请核对 SPT 5.0 移植版 79ac54e。建成 Far Room 后可使用扩建入口。"
                }
                if($name -in 'NorvinskGreenhouse','Greenhouse.Lab','Norvinsk.Harvest'){
                    throw "检测到温室重复安装，请先核对 $rel"
                }
                if($name -in 'HideoutInteriors','K9Companion','K9Companion.Server'){ Write-Warning "检查 $name 的 SPT 版本、扩建依赖和健身区布置。" }
            }
        }
    }
    if ($present.Count -eq 1) {throw '只发现温室的一端，请先备份并检查旧版本。'}
    if ($present.Count -eq 2) {
        Test-Files $game $true
        if ($Action -eq 'Install') {throw '已安装，拒绝覆盖。请使用 Verify。'}
    } elseif($Action -in 'Verify','Uninstall') {throw '没有找到成套的温室安装。'}
    else { Test-Files $source $false }
    if ($Action -in 'Check','Verify') {Write-Output '检查通过。没有写入文件。';exit 0}
    if ($Action -eq 'Install') {
        if (Test-Path -LiteralPath "$game\$contents") {throw '已有说明目录，请先移出旧副本。'}
        $extra=@((Get-PlainFiles $docs) | Where-Object {$_.FullName.Substring($docs.Length+1) -notin 'README.md','README-en.md','LICENSE.md','NOTICES.md','Tools\Manage.ps1','Tools\Check-Saves.ps1','Runtime.sha256'})
        if($extra.Count){throw '解压目录存在额外文件，请从原包重新解压。'}
        foreach ($file in 'Tools\Manage.ps1','Tools\Check-Saves.ps1','README.md','README-en.md','LICENSE.md','NOTICES.md') {
            if(!(Test-Path -LiteralPath "$docs\$file" -PathType Leaf)){throw '缺少安装说明或工具。'}
        }
    } else {
        & "$PSScriptRoot\Check-Saves.ps1" -SptRoot $game
        if($LASTEXITCODE -ne 0){throw '已停止卸载。请按说明保留温室或恢复安装前整套备份。'}
    }
    $backup=Join-Path $game ("NorvinskGreenhouse-Backups\"+$Action+'-'+[DateTime]::Now.ToString('yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6))
    Confirm-PlainPath $backup
    if(Test-Path -LiteralPath $backup){throw '备份目录冲突。'}
    Confirm-Idle
    [void][IO.Directory]::CreateDirectory($backup)
    if(Test-Path -LiteralPath "$game\$profile" -PathType Container) {Copy-ExactTree "$game\$profile" "$backup\profiles"}
    else { [IO.File]::WriteAllText("$backup\no-profiles.txt",'No profiles directory before installation.') }
    Write-Host "备份 $backup"
    if($Action -eq 'Install'){
        $all=@($client,$server,$contents)
        foreach($part in $all){Copy-ExactTree "$source\$part" "$backup\stage\$part"}
        Test-Files "$backup\stage" $false
        Confirm-Idle
        Move-Package "$backup\stage" $game $all
        Write-Output '安装成功。请先启动服务端，再通过启动器进入游戏。'
    }else{
        Confirm-Idle
        Move-Package $game "$backup\retired" $parts
        Write-Output '客户端与服务端已一起移出加载目录，原文件、说明和备份已保留。'
    }
    exit 0
} catch {
    Write-Warning $_.Exception.Message
    exit 1
}
