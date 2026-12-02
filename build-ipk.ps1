# 构建 luci-app-harmonypush 的 ipk（不依赖 OpenWrt buildroot / git / 第三方 tar）
# 用 .NET 的 System.Formats.Tar 写入，能正确写 Unix 权限位（Windows 自带 tar 不支持 --mode）
# 用法：pwsh -File .\build-ipk.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Formats.Tar

$repo   = Split-Path -Parent $MyInvocation.MyCommand.Path
$pkgDir = Join-Path $repo 'luci-app-harmonypush'
$outDir = Join-Path $repo 'dist'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$version = '1.0.7'
$release = '1'
$arch    = 'all'
$name    = "luci-app-harmonypush_${version}-${release}_${arch}.ipk"

function New-GzTar {
    param([string]$OutFile, [array]$Entries)
    if (Test-Path $OutFile) { Remove-Item $OutFile -Force }
    $fs = [IO.File]::Create($OutFile)
    $gz = [IO.Compression.GZipStream]::new($fs, [IO.Compression.CompressionLevel]::Optimal)
    $w  = [System.Formats.Tar.TarWriter]::new($gz, $false)
    try {
        foreach ($e in $Entries) {
            $entry = [System.Formats.Tar.GnuTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, $e.Name)
            if ($e.ContainsKey('Text')) {
                $text = $e.Text
                if (-not $text.EndsWith("`n")) { $text += "`n" }
                $bytes = [Text.Encoding]::UTF8.GetBytes($text)
            } else {
                $bytes = [IO.File]::ReadAllBytes($e.Path)
            }
            $entry.DataStream = [IO.MemoryStream]::new($bytes)
            $entry.Mode = [System.IO.UnixFileMode]$e.Mode
            $entry.Uid = 0
            $entry.Gid = 0
            $entry.UserName = 'root'
            $entry.GroupName = 'root'
            $entry.ModificationTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $w.WriteEntry($entry)
        }
    } finally {
        $w.Dispose(); $gz.Dispose(); $fs.Dispose()
    }
}

$stage = Join-Path $env:TEMP ("hpk-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $stage | Out-Null

# ---------- control ----------
$control = @"
Package: luci-app-harmonypush
Version: $version-$release
Depends: libc, luci-base, docker
Conflicts: luci-app-homepush
Source: https://github.com/lililiqings/istore-push
SourceName: luci-app-harmonypush
License: MIT
Section: luci
Category: LuCI
Subcategory: Services
Title: HarmonyOS Push Service
Maintainer: lililiqings
Architecture: $arch
Installed-Size: 0
Description: 鸿蒙推送服务：iStoreOS 接到来电/事件后，经自建服务直推华为 Push Kit V3 到鸿蒙手机。
"@

$conffiles = "/etc/config/harmonypush`n"

$postinst = @"
#!/bin/sh
[ -n "`$`${IPKG_INSTROOT}" ] && exit 0
mkdir -p /etc/harmonypush/configs
chmod 700 /etc/harmonypush /etc/harmonypush/configs 2>/dev/null
[ -f /etc/harmonypush/configs/devices.json ] && chmod 600 /etc/harmonypush/configs/devices.json
[ -f /etc/harmonypush/configs/service-account-private.pem ] && chmod 600 /etc/harmonypush/configs/service-account-private.pem
chmod 755 /etc/init.d/harmonypush /usr/libexec/harmonypush-run /usr/bin/harmonypush-push 2>/dev/null
chmod 644 /etc/config/harmonypush 2>/dev/null
/etc/init.d/harmonypush enable >/dev/null 2>&1
/etc/init.d/harmonypush restart >/dev/null 2>&1
exit 0
"@

$prerm = @"
#!/bin/sh
[ -n "`$`${IPKG_INSTROOT}" ] && exit 0
/etc/init.d/harmonypush stop >/dev/null 2>&1
/etc/init.d/harmonypush disable >/dev/null 2>&1
exit 0
"@

$ctlEntries = @(
    @{ Name = './control';  Text = $control;               Mode = 0x1A4 }  # 644
    @{ Name = './conffiles'; Text = $conffiles;            Mode = 0x1A4 }
    @{ Name = './postinst'; Text = ($postinst -replace "`r`n", "`n"); Mode = 0x1ED }  # 755
    @{ Name = './prerm';    Text = ($prerm    -replace "`r`n", "`n"); Mode = 0x1ED }
)
$ctlTar = Join-Path $stage 'control.tar.gz'
New-GzTar -OutFile $ctlTar -Entries $ctlEntries

# ---------- data ----------
$root = Join-Path $pkgDir 'root'
$dataEntries = New-Object System.Collections.Generic.List[object]
$execNames = @('harmonypush','harmonypush-run','harmonypush-push')
Get-ChildItem $root -Recurse -File | ForEach-Object {
    $rel = './' + $_.FullName.Substring($root.Length + 1).Replace('\', '/')
    $isExec = $execNames -contains $_.Name
    $dataEntries.Add(@{ Name = $rel; Path = $_.FullName; Mode = $(if ($isExec) { 0x1ED } else { 0x1A4 }) })
}

$dataTar = Join-Path $stage 'data.tar.gz'
New-GzTar -OutFile $dataTar -Entries ($dataEntries | Where-Object { $_.Path })

# ---------- outer ----------
# 外层用系统 bsdtar，opkg 的解析器读 .NET 写的 tar 头会报 "truncating field" 告警
$ipk = Join-Path $outDir $name
[IO.File]::WriteAllText((Join-Path $stage 'debian-binary'), "2.0`n", (New-Object System.Text.UTF8Encoding($false)))
if (Test-Path $ipk) { Remove-Item $ipk -Force }
& 'C:\Windows\System32\tar.exe' -czf $ipk -C $stage debian-binary control.tar.gz data.tar.gz
Remove-Item $stage -Recurse -Force
"built: $ipk ($((Get-Item $ipk).Length) bytes)"
