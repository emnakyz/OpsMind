# Builds and tests the whole solution in Debug and Release at the same time. Separate artifact folders keep them from clashing.
. (Join-Path $PSScriptRoot 'env.ps1')
$solution = Join-Path $repo 'OpsMind.slnx'
$runs = foreach ($configuration in 'Debug', 'Release') {
    $log = Join-Path $cache "verify-$configuration.log"
    $arguments = "test --solution `"$solution`" --configuration $configuration --artifacts-path `"$(Join-Path $cache "artifacts\$configuration")`""
    $process = Start-Process dotnet -ArgumentList $arguments -WorkingDirectory $repo -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $null = $process.Handle # Without this, ExitCode stays empty in Windows PowerShell.
    [pscustomobject]@{ Configuration = $configuration; Process = $process; Log = $log }
}
$failed = $false
foreach ($run in $runs) {
    $run.Process.WaitForExit()
    "== $($run.Configuration): exit code $($run.Process.ExitCode)"
    $lines = Get-Content $run.Log, "$($run.Log).err" -Encoding UTF8 | Where-Object { $_.Trim() }
    if ($run.Process.ExitCode -ne 0) { $failed = $true; $lines | Select-Object -Last 60 } else { $lines | Select-Object -Last 6 }
}
if ($failed) { exit 1 }
