# Starts Voce, waits, and fails if it crashed or wrote an error log.
param([Parameter(Mandatory)][string]$Exe, [int]$Seconds = 25)

$dir = Split-Path $Exe -Parent
$log = Join-Path $dir 'Data\error.log'
Remove-Item $log -ErrorAction SilentlyContinue
Get-ChildItem $dir -Filter *.pri | ForEach-Object { "{0}  {1:N0} bytes" -f $_.Name, $_.Length }

$p = Start-Process $Exe -WorkingDirectory $dir -PassThru
Start-Sleep -Seconds $Seconds
$failed = $false
if (Test-Path $log) { Write-Host "error.log:"; Get-Content $log; $failed = $true }
if ($p.HasExited) { Write-Host "Voce.exe exited early with code $($p.ExitCode)"; $failed = $true }
else { Stop-Process -Id $p.Id -Force; Start-Sleep -Seconds 2 }
if ($failed) { exit 1 }
Write-Host "Voce started and stayed running."
