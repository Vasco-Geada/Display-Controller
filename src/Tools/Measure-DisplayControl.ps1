param(
    [ValidateRange(5, 600)][int]$Seconds = 30,
    [int]$ProcessId = 0
)
$ErrorActionPreference = 'Stop'
$targets = @(Get-Process -Name DisplayControl | Where-Object { !$ProcessId -or $_.Id -eq $ProcessId })
if ($targets.Count -ne 1) { throw 'Usa -ProcessId com o ID da instancia DisplayControl que queres medir.' }
$app = $targets[0]
$cpuStart = $app.TotalProcessorTime.TotalSeconds
$watch = [Diagnostics.Stopwatch]::StartNew()
$measurements = for ($i = 1; $i -le $Seconds; $i++) {
    Start-Sleep -Seconds 1
    $app.Refresh()
    if ($app.HasExited) { throw 'O Display Control foi fechado durante o teste.' }
    [pscustomobject]@{
        WorkingSet = $app.WorkingSet64 / 1MB
        Private = $app.PrivateMemorySize64 / 1MB
        Handles = $app.HandleCount
    }
}
$watch.Stop()
$cpuUsed = $app.TotalProcessorTime.TotalSeconds - $cpuStart
[pscustomobject]@{
    PID = $app.Id
    Seconds = [Math]::Round($watch.Elapsed.TotalSeconds, 1)
    CPU_percent = [Math]::Round(100 * $cpuUsed / $watch.Elapsed.TotalSeconds / [Environment]::ProcessorCount, 3)
    WorkingSet_MiB_avg = [Math]::Round(($measurements | Measure-Object -Property WorkingSet -Average).Average, 2)
    PrivateBytes_MiB_avg = [Math]::Round(($measurements | Measure-Object -Property Private -Average).Average, 2)
    Handles_max = ($measurements | Measure-Object -Property Handles -Maximum).Maximum
}
