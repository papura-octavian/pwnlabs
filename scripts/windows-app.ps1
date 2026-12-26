# Used by pwnlabs.ps1: what makes a downloaded pwnlabs an app of Windows. Everything is only for this user,
# so nothing here needs an administrator.

$appKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\pwnlabs'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'pwnlabs.lnk'

# Adds a folder to the PATH of the user, or takes it out. The registry is used directly, because the usual way
# replaces the variables in the other entries with their values.
function Set-UserPath([string]$Folder, [switch]$Remove) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    $before = [string]$key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
    $entries = @($before -split ';' | Where-Object { $_ -and $_.TrimEnd('\') -ne $Folder })
    if (-not $Remove) { $entries += $Folder }
    $after = $entries -join ';'
    if ($after -ne $before.TrimEnd(';')) {
        $key.SetValue('Path', $after, 'ExpandString')
        # Setting any variable tells the open programs to read them again.
        [Environment]::SetEnvironmentVariable('PWNLABS_PATH_CHANGED', $null, 'User')
    }
    $key.Close()
}

# The command "pwnlabs" in any folder, pwnlabs in the Start menu, and Uninstall in the list of apps.
function Register-App([string]$Root, [string]$Version) {
    # In a folder of its own: next to pwnlabs.ps1, PowerShell would choose that one, which Windows may refuse to run.
    $bin = Join-Path $Root 'bin'
    New-Item -ItemType Directory -Force $bin | Out-Null
    # After (goto), cmd does not read this file again: update replaces it and uninstall deletes it while it runs.
    [IO.File]::WriteAllText("$bin\pwnlabs.cmd", "@(goto) 2>nul & powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0..\pwnlabs.ps1`" %*`r`n")
    Set-UserPath $bin

    $run = "-NoProfile -ExecutionPolicy Bypass -File `"$Root\pwnlabs.ps1`""
    $icon = Join-Path $Root 'app\wwwroot\favicon.ico'
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    $link.TargetPath = 'powershell.exe'
    $link.Arguments = "$run open"
    $link.WorkingDirectory = $HOME
    $link.IconLocation = $icon
    $link.Description = 'Starts pwnlabs and opens it in the browser'
    $link.Save()

    New-Item $appKey -Force | Out-Null
    $values = @{
        DisplayName = 'pwnlabs'; DisplayVersion = $Version; DisplayIcon = $icon; Publisher = 'pwnlabs'; InstallLocation = $Root
        URLInfoAbout = 'https://github.com/papura-octavian/pwnlabs'; UninstallString = "powershell.exe $run uninstall"
    }
    foreach ($name in $values.Keys) { Set-ItemProperty $appKey $name $values[$name] }
    foreach ($name in 'NoModify', 'NoRepair') { Set-ItemProperty $appKey $name 1 -Type DWord }
}

function Unregister-App([string]$Root) {
    Set-UserPath (Join-Path $Root 'bin') -Remove
    Remove-Item $shortcut, $appKey -Recurse -Force -ErrorAction SilentlyContinue
}
