[CmdletBinding()]
param(
    [string]$UnityPath,
    [string]$ResultsDirectory,
    [ValidateSet('EditMode', 'PlayMode')]
    [string]$Mode = 'EditMode'
)

$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..')).FullName
if (-not $UnityPath) {
    $versionLine = Get-Content -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') |
        Where-Object { $_ -match '^m_EditorVersion: ' } | Select-Object -First 1
    $version = $versionLine -replace '^m_EditorVersion: ', ''
    $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
    throw "Редактор Unity не найден. Укажите -UnityPath. Проверенный путь: $UnityPath"
}
$id = [guid]::NewGuid().ToString('N')
if (-not $ResultsDirectory) {
    $ResultsDirectory = Join-Path $root 'TestResults'
}
$output = [IO.Directory]::CreateDirectory((Join-Path $ResultsDirectory $id)).FullName
$log = Join-Path $output 'Editor.log'
$results = Join-Path $output ("$Mode.xml")
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$copy = Join-Path $tempRoot "MiniatureStudio-$id"
[void][IO.Directory]::CreateDirectory($copy)
try {
    foreach ($directory in @('Assets', 'Packages', 'ProjectSettings')) {
        Copy-Item -LiteralPath (Join-Path $root $directory) -Destination $copy -Recurse
    }
    Write-Output "Unity ${Mode}: $output"
    $assembly = if ($Mode -eq 'PlayMode') { 'MiniatureStudio.PlayTests' } else { 'MiniatureStudio.EditorTests' }
    $arguments = @('-batchmode', '-projectPath', ('"{0}"' -f $copy),
        '-buildTarget', 'Win64', '-runTests', '-testPlatform', $Mode,
        '-assemblyNames', $assembly,
        '-testResults', ('"{0}"' -f $results), '-logFile', ('"{0}"' -f $log))
    if ($Mode -eq 'PlayMode') { $arguments += '-force-d3d11' } else { $arguments += '-nographics' }
    $process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $results)) {
        throw "Unity завершилась с кодом $($process.ExitCode). Подробности: $log"
    }
    [xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
    $run = $report.'test-run'
    if ($run.result -ne 'Passed' -or [int]$run.passed -lt 1 -or [int]$run.failed -gt 0) {
        throw "Ошибка тестов или пустой отчёт: $results"
    }
    Write-Output "Тесты пройдены: $($run.passed). Отчёт: $results"
}
finally {
    $actual = (Resolve-Path -LiteralPath $copy).ProviderPath
    $expected = [IO.Path]::GetFullPath((Join-Path $tempRoot "MiniatureStudio-$id"))
    if ($actual -eq $expected -and (Split-Path -Leaf $actual) -eq "MiniatureStudio-$id") {
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
