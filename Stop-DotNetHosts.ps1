[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param()

# Task Manager normally displays dotnet.exe as ".NET Host".
$targets = @(Get-Process -Name dotnet -ErrorAction SilentlyContinue)
if ($targets.Count -eq 0) {
    Write-Host 'No running dotnet.exe processes found.'
    return
}

foreach ($target in $targets) {
    if ($PSCmdlet.ShouldProcess("dotnet.exe (PID $($target.Id))", 'Force stop')) {
        try {
            Stop-Process -Id $target.Id -Force -ErrorAction Stop
            Write-Host "Stopped dotnet.exe (PID $($target.Id))."
        }
        catch {
            Write-Warning "Could not stop PID $($target.Id): $($_.Exception.Message)"
        }
    }
}
