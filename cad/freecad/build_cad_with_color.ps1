# 使用 FreeCAD 26.3 GUI 模式自動建立全彩色 .FCStd、全彩色 STEP (AP214) 與 Web3D STL
$ErrorActionPreference = "Stop"
$scriptPath = Join-Path $PSScriptRoot "build_mech03_cad.py"
$freecadExe = "C:\Program Files\FreeCAD 26.3\bin\freecad.exe"

if (-not (Test-Path $freecadExe)) {
    throw "找不到 FreeCAD 執行檔：$freecadExe"
}

$env:FREECAD_AUTO_EXIT = "1"
$p = Start-Process -FilePath $freecadExe -ArgumentList "`"$scriptPath`"" -WindowStyle Minimized -PassThru
$p.WaitForExit(60000) | Out-Null
if (-not $p.HasExited) {
    $p.Kill()
    throw "FreeCAD 執行逾時。"
}
Write-Host "FreeCAD 全彩色 3D 實體建模與匯出完成！" -ForegroundColor Green
