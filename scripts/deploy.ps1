param(
    [Parameter(Mandatory = $true)]
    [string]$AppDataRoot,
    [string]$Configuration = "Debug"
)

# 把构建输出部署到 ClassIsland 的插件目录。
#
# 注意：插件目录取决于宿主的运行方式，二者不可混用：
#   便携版/自包含版：<应用目录>\data\Plugins\<插件 id>\
#   常规安装：      %LOCALAPPDATA%\ClassIsland\Plugins\<插件 id>\
# 宿主只在启动时扫描该目录，且运行期间 DLL 被锁定，部署前必须先完全退出 ClassIsland。

$pluginId = "dev-wxcode.automationkit"
$src = Join-Path $PSScriptRoot "..\bin\$Configuration\net8.0-windows"
$dst = Join-Path $AppDataRoot "Plugins\$pluginId"

if (-not (Test-Path $src)) {
    throw "构建输出不存在：$src。请先执行 dotnet build"
}

New-Item -ItemType Directory -Force -Path $dst | Out-Null

$files = @(
    "ClassIsland.AutomationKit.dll",
    "ClassIsland.AutomationKit.pdb",
    "ClassIsland.AutomationKit.deps.json",
    "ClassIsland.AutomationKit.runtimeconfig.json",
    "manifest.yml",
    "icon.png",
    "README.md"
)

foreach ($f in $files) {
    $p = Join-Path $src $f
    if (Test-Path $p) {
        Copy-Item $p -Destination $dst -Force
    }
}

$hash = (Get-FileHash (Join-Path $dst "ClassIsland.AutomationKit.dll") -Algorithm MD5).Hash
Write-Host "已部署到：$dst"
Write-Host "DLL MD5：$hash"
