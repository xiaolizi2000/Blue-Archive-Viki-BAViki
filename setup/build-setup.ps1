#requires -Version 7.0
<#
    一次性生成 BAViki 的 MSI 安装包。
    用法（在仓库根目录执行）： pwsh setup\build-setup.ps1 [-Version 1.0.1]

    流程：dotnet publish → 生成 setup\Package.wxs（按发布目录自动列文件）→ candle → light
    产物：dist\BAViki-Setup-<版本>.msi
    依赖：.NET 10 SDK、WiX Toolset v3.14（C:\Program Files (x86)\WiX Toolset v3.14）
#>
param([string]$Version = "1.0.0")

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$env:Version = $null   # 本机环境变量 Version 会让 MSBuild restore 报 NU1105

$wixBin = "C:\Program Files (x86)\WiX Toolset v3.14\bin"
if (-not (Test-Path "$wixBin\candle.exe")) { throw "找不到 WiX v3.14：$wixBin" }

Write-Host "== 1/4 发布程序 =="
if (Test-Path dist\publish) { Remove-Item dist\publish -Recurse -Force }
dotnet publish src\BAViki.App\BAViki.App.csproj -c Release -r win-x64 --self-contained false -o dist\publish -v q --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败" }

Write-Host "== 2/4 生成 Package.wxs =="
$pub = (Resolve-Path "dist\publish").Path
$files = Get-ChildItem $pub -Recurse -File | Where-Object { $_.Extension -ne '.pdb' } | Sort-Object FullName
$w = New-Object Text.StringBuilder
function Add([string]$s) { [void]$w.AppendLine($s) }

Add '<?xml version="1.0" encoding="utf-8"?>'
Add '<Wix xmlns="http://schemas.microsoft.com/wix/2006/wi">'
Add ('  <Product Id="*" Name="Blue Archive Viki (BAViki)" Language="2052" Version="' + $Version + '" Manufacturer="xiaolizi2000" UpgradeCode="8b3c1e0f-6a4d-4a7c-9f2e-3d5b7c9a1e64">')
Add '    <Package InstallerVersion="500" Compressed="yes" InstallScope="perUser" Description="蔚蓝档案四语术语对照 + BAViki 资料库" Comments="Blue Archive Viki (BAViki)" />'
Add '    <MajorUpgrade DowngradeErrorMessage="已经安装了更新版本的 Blue Archive Viki，请先卸载。" />'
Add '    <MediaTemplate EmbedCab="yes" />'
Add '    <Property Id="ARPCOMMENTS" Value="蔚蓝档案四语术语对照 + BAViki 资料库（离线）" />'
Add '    <Property Id="WIXUI_INSTALLDIR" Value="INSTALLFOLDER" />'
Add '    <WixVariable Id="WixUILicenseRtf" Value="$(sys.SOURCEFILEDIR)License.rtf" />'
Add '    <UIRef Id="WixUI_InstallDir" />'
Add ''
Add '    <Directory Id="TARGETDIR" Name="SourceDir">'
Add '      <Directory Id="LocalAppDataFolder">'
Add '        <Directory Id="ProgramsFolder" Name="Programs">'
Add '          <Directory Id="INSTALLFOLDER" Name="BAViki">'
Add '            <Directory Id="DataFolder" Name="data" />'
Add '            <Directory Id="WikiFolder" Name="data-wiki" />'
Add '          </Directory>'
Add '        </Directory>'
Add '      </Directory>'
Add '      <Directory Id="ProgramMenuFolder">'
Add '        <Directory Id="AppMenuFolder" Name="BAViki" />'
Add '      </Directory>'
Add '      <Directory Id="DesktopFolder" />'
Add '    </Directory>'
Add ''
Add '    <DirectoryRef Id="AppMenuFolder">'
Add '      <Component Id="StartMenuShortcut" Guid="*">'
Add '        <Shortcut Id="StartMenuLink" Name="Blue Archive Viki" Description="蔚蓝档案四语术语对照 + BAViki 资料库" Target="[INSTALLFOLDER]BAViki.exe" WorkingDirectory="INSTALLFOLDER" />'
Add '        <RemoveFolder Id="RemoveAppMenuFolder" On="uninstall" />'
Add '        <RegistryValue Root="HKCU" Key="Software\BAViki" Name="StartMenuShortcut" Type="integer" Value="1" KeyPath="yes" />'
Add '      </Component>'
Add '    </DirectoryRef>'
Add '    <DirectoryRef Id="DesktopFolder">'
Add '      <Component Id="DesktopShortcut" Guid="*">'
Add '        <Shortcut Id="DesktopLink" Name="Blue Archive Viki" Description="蔚蓝档案四语术语对照 + BAViki 资料库" Target="[INSTALLFOLDER]BAViki.exe" WorkingDirectory="INSTALLFOLDER" />'
Add '        <RegistryValue Root="HKCU" Key="Software\BAViki" Name="DesktopShortcut" Type="integer" Value="1" KeyPath="yes" />'
Add '      </Component>'
Add '    </DirectoryRef>'
Add ''
Add '    <Feature Id="Main" Title="Blue Archive Viki (BAViki)" Level="1" ConfigurableDirectory="INSTALLFOLDER">'
Add '      <ComponentGroupRef Id="AppFiles" />'
Add '      <ComponentRef Id="StartMenuShortcut" />'
Add '      <ComponentRef Id="DesktopShortcut" />'
Add '    </Feature>'
Add '  </Product>'
Add ''
Add '  <Fragment>'
Add '    <ComponentGroup Id="AppFiles">'
foreach ($f in $files) {
    $rel = $f.FullName.Substring($pub.Length + 1)
    $dir = switch -Wildcard ($rel) { 'data\*' { 'DataFolder' } 'data-wiki\*' { 'WikiFolder' } default { 'INSTALLFOLDER' } }
    $key = $rel -replace '[^A-Za-z0-9]', '_'
    Add ('      <Component Id="Cmp_' + $key + '" Directory="' + $dir + '" Guid="*">')
    Add ('        <File Id="Fil_' + $key + '" Source="..\dist\publish\' + $rel + '" KeyPath="yes" />')
    Add '      </Component>'
}
Add '    </ComponentGroup>'
Add '  </Fragment>'
Add '</Wix>'
[IO.File]::WriteAllText((Join-Path $PSScriptRoot "Package.wxs"), $w.ToString(), (New-Object Text.UTF8Encoding $false))

Write-Host "== 3/4 candle =="
New-Item -ItemType Directory -Force obj | Out-Null
& "$wixBin\candle.exe" -nologo -arch x64 -ext WixUIExtension -out obj\ setup\Package.wxs
if ($LASTEXITCODE -ne 0) { throw "candle 失败" }

Write-Host "== 4/4 light =="
$out = "dist\BAViki-Setup-$Version.msi"
& "$wixBin\light.exe" -nologo -ext WixUIExtension -cultures:zh-CN -out $out obj\Package.wixobj
# light 的 204 表示「有警告但成功产出」，只有其它非 0 才算失败
if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 204) { throw "light 失败" }

$item = Get-Item $out
Write-Host ("完成：" + $item.FullName + "  " + [math]::Round($item.Length / 1MB, 2) + " MB")
