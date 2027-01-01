#requires -Version 5.1
<#
.SYNOPSIS
    离线只读检查温室卸载风险。请先关闭游戏、启动器和服务端。
.DESCRIPTION
    默认位于 <SPT>\NorvinskGreenhouse\Tools，扫描 <SPT>\SPT_Runtime\user\profiles\*.json。
    不输出文件名、角色名、路径或原始内容。不会删除或修复记录。
    返回 0 表示未发现已知记录，1 表示发现记录，2 表示检查不完整或存档异常。
.EXAMPLE
    powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Check-Saves.ps1 -SptRoot 'D:\SPT'
#>
[CmdletBinding()]
param([string]$SptRoot)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

# Match complete property names and string values only. The three sets are disjoint.
function New-GreenhouseIndex {
    $index = @{}
    $base = '6767000000000000000000'
    $crop = '676800000000000000000'
    $food = '676900000000000000000'
    foreach ($n in 71,72,73,75) { $index[$base + $n] = 'Item' }
    foreach ($n in 74,76)      { $index[$base + $n] = 'Trade' }
    foreach ($n in 1..8) { $index['676a0000000000000000000' + $n] = 'Trade' }
    # Item suffixes follow FarmSpecies.ArtKey. The 09x range is reserved for nutrient.
    foreach ($stem in '01','02','03','04','05','06','07','08','20','21','22','23') {
        foreach ($k in 1..3) { $index[$crop + $stem + $k] = 'Item' }
        $index[$crop + $stem + '4'] = 'Trade'
    }
    $index[$crop + '091'] = 'Item'
    $index[$crop + '094'] = 'Trade'
    foreach ($n in (101..111) + @(501,502)) { $index[$food + $n] = 'Item' }

    # Beds.cs uses three legacy tomato IDs on the first plot. Only soil has gold variants.
    foreach ($slot in 0..3) {
        foreach ($plant in (0..6) + @(9,10,11)) {
            $last = if ($plant -in 0,11) { 3 } else { 1 }
            foreach ($batch in 1..$last) {
                $tail = [string]$slot + $plant.ToString('D2', [Globalization.CultureInfo]::InvariantCulture) + $batch
                if ($slot -eq 0 -and $plant -eq 0) { $id = $base + '8' + $batch }
                else { $id = '67670000000000000008' + $tail }
                $index[$id] = 'Recipe'
                $index['67670000000000000009' + $tail] = 'Recipe'
            }
        }
    }
    # H1 lettuce and strawberries, H2 cucumbers.
    foreach ($tail in '4071','4121','4122','4123','5081','5082') { $index['67670000000000000008' + $tail] = 'Recipe' }
    foreach ($n in (201..211) + @(302,303,304,306) + (401..416) + (601..603)) {
        $index[$food + $n] = 'Recipe'
    }
    if ($index.Count -ne 229 -or @($index.Keys | Where-Object { $_.Length -ne 24 }).Count) {
        throw 'Index'
    }
    return $index
}

function Get-ProfileSnapshot([string]$Folder) {
    $snapshot = @{}
    foreach ($file in [IO.Directory]::GetFiles($Folder, '*.json', [IO.SearchOption]::TopDirectoryOnly)) {
        $entry = [IO.FileInfo]::new($file)
        if ($entry.Extension -ine '.json') { continue }
        $snapshot.Add($file, ('{0}/{1}' -f $entry.Length, $entry.LastWriteTimeUtc.Ticks))
    }
    return $snapshot
}

function Test-GreenhouseProfile([string]$File, [hashtable]$Index, [hashtable]$Hit) {
    if ([IO.File]::GetAttributes($File) -band [IO.FileAttributes]::ReparsePoint) { throw 'Link' }
    $bytes = [IO.File]::ReadAllBytes($File)
    $skip = 0
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 239 -and $bytes[1] -eq 187 -and $bytes[2] -eq 191) { $skip = 3 }
    $size = $bytes.Length - $skip
    $utf8 = [Text.UTF8Encoding]::new($false,$true)
    $text = $utf8.GetString($bytes, $skip, $size)
    # The framework JSON reader accepts trailing commas. Strip legal strings only for syntax checks.
    $shape = [regex]::Replace($text, '"(?>[^"\\\x00-\x1f]+|\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4}))*"', 'S')
    if ($shape -match '["\x00-\x08\x0b\x0c\x0e-\x1f]|,\s*[\]}]' -or $shape -notmatch '^\s*\{') {
        throw 'Syntax'
    }
    $shape = $null
    $text = $null
    # Built-in framework reader works on Windows PowerShell 5.1 and PowerShell 7.
    # Preserve case-sensitive sibling keys and decode escaped IDs before matching.
    $reader = [System.Runtime.Serialization.Json.JsonReaderWriterFactory]::CreateJsonReader(
        $bytes, $skip, $size, [Xml.XmlDictionaryReaderQuotas]::Max)
    $path = [string[]]::new(257)
    $seen = [object[]]::new(257)
    $market = [bool[]]::new(257)
    $inventory = $areas = $production = $false
    $areaType = $null
    $areaFlags = @{}
    try {
        [void]$reader.Read()
        while (!$reader.EOF) {
            $d = $reader.Depth
            if ($d -gt 256) { throw 'Depth' }
            $isPmc = $d -gt 3 -and $path[1] -eq 'characters' -and $path[2] -eq 'pmc'
            $inInventory = $isPmc -and $d -gt 4 -and $path[3] -eq 'Inventory' -and $path[4] -eq 'items'
            $inAreas = $isPmc -and $d -gt 4 -and $path[3] -eq 'Hideout' -and $path[4] -eq 'Areas'
            $inProduction = $isPmc -and $d -gt 4 -and $path[3] -eq 'Hideout' -and $path[4] -eq 'Production'
            if ($reader.NodeType -eq [Xml.XmlNodeType]::EndElement) {
                if ($d -eq 5 -and $inInventory -and !$seen[$d].Contains('_tpl')) { throw 'Item' }
                if ($d -eq 5 -and $inAreas) {
                    if ([string]::IsNullOrEmpty($areaType)) { throw 'Area' }
                    if ($areaType -eq '23' -and $areaFlags.Count) {
                        $Hit.Progress = $true
                        foreach ($field in $areaFlags.Keys) {
                            $value = $areaFlags[$field]
                            if ($null -eq $value) { throw 'Area marker' }
                            if ($field -eq 'gh10Level' -and $value -notmatch '^[0-3]$') { throw 'Level' }
                            if ($field -match '^gh(10Finish|08Picked[0-5])$') {
                                $stamp = 0L
                                if (![long]::TryParse($value, [ref]$stamp) -or $stamp -lt 0) { throw 'Timestamp' }
                                if ($field -eq 'gh10Finish' -and $stamp -gt 0) {
                                    $Hit.Timer = $true
                                    if ($areaFlags['gh10Level'] -eq '3') { throw 'Finished' }
                                }
                            }
                            if ($field -match '^gh08Last[0-5]$' -and $value -and $Index[$value] -ne 'Recipe') {
                                throw 'Continuation'
                            }
                        }
                    }
                }
                [void]$reader.Read()
                continue
            }
            if ($reader.NodeType -ne [Xml.XmlNodeType]::Element) { throw 'Token' }
            $kind = $reader.GetAttribute('type')
            $name = $reader.GetAttribute('item')
            if ($null -eq $name) { $name = $reader.LocalName }
            if ($d -and $null -ne $seen[$d-1] -and !$seen[$d-1].Add($name)) { throw 'Duplicate' }
            $seen[$d] = $null
            if ($kind -eq 'object') { $seen[$d] = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal) }
            $path[$d] = $name
            $market[$d] = ($d -gt 0 -and $market[$d-1]) -or $name -in 'RagfairInfo','traderPurchases'
            if ($d -eq 4 -and $isPmc) {
                if ($path[3] -eq 'Inventory' -and $name -eq 'items') { $inventory = $kind -eq 'array' }
                if ($path[3] -eq 'Hideout' -and $name -eq 'Areas') { $areas = $kind -eq 'array' }
                if ($path[3] -eq 'Hideout' -and $name -eq 'Production') { $production = $kind -eq 'object' }
            }
            if ($d -eq 5) {
                if (($inAreas -or $inInventory) -and $kind -ne 'object') { throw 'Invalid row' }
                if ($inProduction -and $kind -notin 'object','null') { throw 'Invalid production' }
                if ($inAreas) {
                    $areaType = $null
                    $areaFlags = @{}
                }
            }
            if ($d -eq 6 -and $inInventory -and $name -eq '_tpl' -and $kind -ne 'string') { throw 'Template' }
            if ($d -eq 6 -and $inAreas -and $name -cmatch '^gh(?:08(?:Last|Picked)[0-5]|10(?:Level|Finish))$') {
                $areaFlags[$name] = $null
            }
            if ($name.Length -eq 24 -and $Index.ContainsKey($name)) {
                $category = $Index[$name]
                $Hit[$category] = $true
                if ($market[$d]) { $Hit.Trade = $true }
                if ($category -eq 'Recipe' -and $inProduction -and $kind -eq 'object') { $Hit.Order = $true }
            }
            if ($inProduction -and $d -eq 6 -and $name -cin 'gh07Care','gh07Seeds','gh09RawPotato','ghClockThrough') {
                $Hit.Progress = $true
                if ($name -eq 'ghClockThrough') {
                    if ($kind -notin 'number','string') { throw 'Clock' }
                } elseif ($kind -ne 'boolean') { throw 'Production flag' }
            }
            if ($kind -in 'object','array') {
                [void]$reader.Read()
                continue
            }
            $value = $reader.ReadElementContentAsString()
            if ($kind -eq 'number' -and $value -cnotmatch '^-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$') {
                throw 'Number'
            }
            if ($kind -eq 'string' -and $value.Length -eq 24 -and $Index.ContainsKey($value)) {
                $category = $Index[$value]
                $Hit[$category] = $true
                if ($market[$d]) { $Hit.Trade = $true }
                if ($category -eq 'Recipe' -and $inProduction -and $name -eq 'RecipeId') { $Hit.Order = $true }
            }
            if ($d -eq 6 -and $inInventory -and $name -eq '_tpl' -and !$value) { throw 'Empty template' }
            if ($d -eq 6 -and $inProduction -and $name -ceq 'ghClockThrough') {
                $cursor = 0L
                if (![long]::TryParse($value,[ref]$cursor) -or $cursor -lt 0) { throw 'Clock' }
            }
            if ($d -eq 6 -and $inAreas) {
                if ($name -eq 'type') { $areaType = $value }
                if ($areaFlags.ContainsKey($name) -and $kind -in 'string','number') { $areaFlags[$name] = $value }
            }
        }
        if (!$inventory -or !$areas -or !$production) { throw 'Shape' }
    }
    finally { $reader.Close() }
}

$stats = @{ Item = 0; Recipe = 0; Order = 0; Trade = 0; Progress = 0; Timer = 0 }
$total = $found = $failed = 0
$incomplete = $false
$issue = '请用 -SptRoot 指向包含 SPT_Runtime 的本机根目录。请检查存档目录是否存在且可读，未使用网络路径或目录链接。'
try {
    if (!$PSBoundParameters.ContainsKey('SptRoot')) {
        $SptRoot = [IO.Directory]::GetParent($PSScriptRoot).Parent.FullName
    }
    if ([string]::IsNullOrWhiteSpace($SptRoot) -or $SptRoot -match '^[\\/]{2}') { throw 'Root' }
    $root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SptRoot)
    if ($root -notmatch '^[A-Za-z]:[\\/]' -or
        [IO.DriveInfo]::new([IO.Path]::GetPathRoot($root)).DriveType -eq [IO.DriveType]::Network) { throw 'Drive' }
    $folder = [IO.Path]::Combine($root,'SPT_Runtime','user','profiles')
    $directory = [IO.DirectoryInfo]::new($folder)
    while ($null -ne $directory) {
        if (!$directory.Exists -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Folder' }
        $directory = $directory.Parent
    }
    $issue = '无法加载解析组件或读取存档目录。'
    Add-Type -AssemblyName System.Runtime.Serialization
    $catalog = New-GreenhouseIndex
    $files = Get-ProfileSnapshot $folder
    $total = $files.Count
    if (!$total) {
        $issue = '存档目录中没有可检查的 JSON 文件。请核对游戏根目录和存档位置。'
        throw 'Empty'
    }
    foreach ($file in $files.Keys) {
        $hit = @{ Item = $false; Recipe = $false; Order = $false; Trade = $false; Progress = $false; Timer = $false }
        try { Test-GreenhouseProfile $file $catalog $hit }
        catch { $failed++ }
        if ($hit.Values -contains $true) {
            $found++
            foreach ($key in $hit.Keys) { if ($hit[$key]) { $stats[$key]++ } }
        }
    }
    $issue = '检查期间存档文件发生变化，或目录已无法读取。请停服后重新检查。'
    $after = Get-ProfileSnapshot $folder
    if ($after.Count -ne $total) { throw 'Changed' }
    foreach ($file in $files.Keys) {
        if ($files[$file] -ne $after[$file]) { throw 'Changed' }
    }
}
catch { $incomplete = $true }

if ($incomplete) {
    Write-Output ('温室只读检查 | ' + $issue)
} else {
    Write-Output ('温室只读检查 | 存档 {0} 份，发现温室记录 {1} 份，无法完整检查 {2} 份。' -f $total,$found,$failed)
}
if ($found) {
    Write-Output ('按存档计，可重叠 | 物品引用 {0}，配方引用 {1}，其中生产订单 {2}，交易记录 {3}，进度字段 {4}，其中施工时间戳 {5}。' -f
        $stats.Item,$stats.Recipe,$stats.Order,$stats.Trade,$stats.Progress,$stats.Timer)
    Write-Output '记录可能包括历史交易、上次配方和零值进度，不等于当前持有量或在制数量。'
}
if ($incomplete -or $failed) {
    Write-Output '检查不完整（退出码 2）。请确认已停服、根目录正确、存档存在且可读，文件未变化，格式完整且受支持。'
    Write-Output '无法保证卸载安全。请勿直接删除模组。建议整套恢复安装前备份，保留当前存档副本。'
    exit 2
}
if ($found) {
    Write-Output '发现温室记录（退出码 1）。直接卸载可能造成引用失效或进度丢失。建议保留当前副本并整套恢复安装前备份。'
    exit 1
}
Write-Output '未发现当前版本已知的温室记录（退出码 0）。只检查本机存档目录顶层 JSON，不保证卸载安全。'
Write-Output '卸载前请另存当前副本。最稳妥的做法是整套恢复安装前备份。'
exit 0
