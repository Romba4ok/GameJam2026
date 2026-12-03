# Все проверки одной командой: gameplay и story (Unity без окна), integration (автопрохождение сборки).
#   tools\run_tests.ps1            проверить с уже готовой сборкой
#   tools\run_tests.ps1 -Build     сначала пересобрать тестовую версию
#   tools\run_tests.ps1 -Final     пропущенный набор считается ошибкой
param([switch]$Build, [switch]$Final, [int]$TimeoutSeconds = 900)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'build\logs'
$game = Join-Path $root 'build\Windows\TheThirteenthHour.exe'
$unity = $env:UNITY_EDITOR
if (-not $unity) { $unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe' }
New-Item -ItemType Directory -Force $logs | Out-Null
$clock = [Diagnostics.Stopwatch]::StartNew()
$passed = 0; $failed = 0; $skipped = @()

# Запуск с ограничением времени: зависший процесс не блокирует работу.
function Invoke-Limited([string]$exe, [string[]]$arguments) {
    $process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $process.Kill()
        Write-Host "FAIL: превышено ограничение $TimeoutSeconds с ($exe)"
        return 124
    }
    return $process.ExitCode
}

function Invoke-Unity([string]$method, [string]$log) {
    Invoke-Limited $unity @('-batchmode', '-quit', '-projectPath', "`"$root\Game`"", '-executeMethod', $method, '-logFile', "`"$log`"")
}

if (-not (Test-Path $unity)) {
    $skipped += "gameplay, story: не найден Unity 6000.0.62f1 (задайте переменную UNITY_EDITOR)"
} else {
    $log = Join-Path $logs 'tests.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    $code = Invoke-Unity 'TestRunner.RunAll' $log
    $lines = @(Get-Content $log -Encoding UTF8 -ErrorAction SilentlyContinue)
    $lines | Where-Object { $_ -match '^(TEST FAIL|TEST SKIP|SUITE |TESTS )|error CS' } | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
    $p = @($lines -match '^TEST PASS').Count
    $f = @($lines -match '^TEST FAIL').Count
    if ($code -ne 0 -and $f -eq 0) { $f = 1; Write-Host "FAIL: Unity завершился с кодом $code (открыт редактор или ошибка компиляции), см. $log" }
    $passed += $p; $failed += $f
}

if ($Build -and (Test-Path $unity)) {
    $code = Invoke-Unity 'BuildTools.BuildWindows' (Join-Path $logs 'build.log')
    if ($code -ne 0) { $failed += 1; Write-Host "FAIL: сборка не удалась, см. $logs\build.log" }
}

if (-not (Test-Path $game)) {
    $skipped += "integration: нет сборки (запустите с -Build)"
} elseif ($failed -gt 0) {
    $skipped += "integration: сначала исправьте ошибки выше"
} else {
    $log = Join-Path $logs 'play.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    $code = Invoke-Limited $game @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720',
        '-selftest', "`"$logs\shots`"", '-logFile', "`"$log`"")
    $lines = @(Get-Content $log -Encoding UTF8 -ErrorAction SilentlyContinue)
    $lines | Where-Object { $_ -match '^AUTOTEST (FAIL|DONE)' } | ForEach-Object { Write-Host $_ }
    $passed += @($lines -match '^AUTOTEST PASS').Count
    if ($code -ne 0 -or -not ($lines -match '^AUTOTEST DONE')) { $failed += 1; Write-Host "FAIL: автопрохождение, код $code, см. $log" }

    # Два коротких запуска: громкость выбрана в первом, проверена после перезапуска во втором.
    foreach ($phase in 'write', 'read') {
        $log = Join-Path $logs "volume_$phase.log"
        Remove-Item $log -ErrorAction SilentlyContinue
        $code = Invoke-Limited $game @('-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720',
            '-selftest', "`"$logs\shots`"", '-volumeprobe', $phase, '-logFile', "`"$log`"")
        $lines = @(Get-Content $log -Encoding UTF8 -ErrorAction SilentlyContinue)
        $lines | Where-Object { $_ -match '^AUTOTEST FAIL' } | ForEach-Object { Write-Host $_ }
        $passed += @($lines -match '^AUTOTEST PASS').Count
        if ($code -ne 0 -or -not ($lines -match '^AUTOTEST DONE')) { $failed += 1; Write-Host "FAIL: проверка сохранения громкости ($phase), код $code, см. $log" }
    }
}

$skipped | ForEach-Object { Write-Host "SKIP $_" }
Write-Host ("ИТОГ: PASS {0}, FAIL {1}, SKIP наборов {2}, проверок {3}, время {4:0} с" -f $passed, $failed, $skipped.Count, ($passed + $failed), $clock.Elapsed.TotalSeconds)
if ($failed -gt 0 -or ($Final -and $skipped.Count -gt 0)) { exit 1 }
exit 0
