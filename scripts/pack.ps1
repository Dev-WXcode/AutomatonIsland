# 打发布包（.cipx + MD5）
#
# 关键：必须先清掉 bin/Release 下上一次 dotnet publish 留下的 publish/ 子目录，
# 否则 CreateCipx 会把整个输出目录（含陈旧副本和 pdb）一起打进包里。

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

Push-Location $root
try {
    Remove-Item -Recurse -Force "bin\Release", "obj\Release", "cipx" -ErrorAction SilentlyContinue

    dotnet publish -c Release -p:CreateCipx=true
    if ($LASTEXITCODE -ne 0) { throw "打包失败，退出码 $LASTEXITCODE" }

    $pkg = Get-ChildItem "cipx\*.cipx" | Select-Object -First 1
    if (-not $pkg) { throw "未生成 .cipx" }

    $hash = (Get-FileHash $pkg.FullName -Algorithm MD5).Hash
    Write-Host ""
    Write-Host "插件包：$($pkg.FullName)"
    Write-Host "大小：  $([math]::Round($pkg.Length / 1KB)) KB"
    Write-Host "MD5：   $hash"
}
finally {
    Pop-Location
}
