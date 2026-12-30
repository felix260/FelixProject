param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('admin', 'api')]
    [string]$Project
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$work = $null

try {
    $configPath = Join-Path $PSScriptRoot 'deploy.local.json'
    if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
        throw 'Missing scripts\deploy.local.json. Configure the server address and upload directories first.'
    }
    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $serverHost = [string]$config.host
    $user = [string]$config.user
    $portText = [string]$config.port
    $target = if ($Project -eq 'admin') { [string]$config.adminTarget } else { [string]$config.apiTarget }
    if ($serverHost -notmatch '^[a-zA-Z0-9][a-zA-Z0-9.-]*$') { throw 'Invalid server IP or hostname.' }
    if ($user -notmatch '^[a-zA-Z_][a-zA-Z0-9_.-]*[$]?$') { throw 'Invalid SSH username.' }
    $port = 0
    if (-not [int]::TryParse($portText, [ref]$port) -or $port -lt 1 -or $port -gt 65535) { throw 'Invalid SSH port.' }
    if ($target -notmatch '^/[a-zA-Z0-9_./-]+$' -or $target -eq '/' -or $target -match '(^|/)\.\.(/|$)') {
        throw 'Invalid remote directory. Use an absolute path without spaces or parent-directory segments.'
    }
    if (-not (Get-Command scp.exe -ErrorAction SilentlyContinue)) {
        throw 'scp.exe not found. Install the Windows OpenSSH Client.'
    }
    if ($Project -eq 'api' -and (-not (Get-Command ssh.exe -ErrorAction SilentlyContinue))) {
        throw 'ssh.exe not found. Install the Windows OpenSSH Client.'
    }
    if ($Project -eq 'api' -and $user -ne 'root') {
        throw 'Automatic backend deployment currently requires root as the SSH user.'
    }
    if ($Project -eq 'api' -and $target.TrimEnd('/') -ne '/opt/felix/upload/api') {
        throw 'For backend deployment, set apiTarget to /opt/felix/upload/api.'
    }
    $sshOptions = @('-o', 'StrictHostKeyChecking=ask')
    if ($Project -eq 'api') {
        $remote = '{0}@{1}' -f $user, $serverHost
        Write-Host 'Backend deployment will use the SSH authentication configured on this computer (password or key).'
    }

    if ($Project -eq 'admin') {
        $source = Join-Path $root 'frontend\admin\dist'
        $adminDir = Join-Path $root 'frontend\admin'
        if (-not (Get-Command npm.cmd -ErrorAction SilentlyContinue)) {
            throw 'npm.cmd not found. Install Node.js 22 and restart this window.'
        }
        Write-Host 'Installing dependencies using the lockfile...'
        & npm.cmd --prefix $adminDir ci --include=dev --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency installation failed.' }
        Write-Host 'Building admin frontend...'
        & npm.cmd --prefix $adminDir run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed. Nothing was uploaded.' }
    } else {
        $releaseId = [guid]::NewGuid().ToString('N')
        $work = Join-Path ([System.IO.Path]::GetTempPath()) "felix-deploy-$releaseId"
        $source = Join-Path $work 'publish'
        if (-not (Get-Command dotnet.exe -ErrorAction SilentlyContinue)) {
            throw 'dotnet.exe not found. Install .NET 10 SDK.'
        }
        if (-not (Get-Command tar.exe -ErrorAction SilentlyContinue)) {
            throw 'tar.exe not found. Install the Windows tar utility.'
        }
        Write-Host 'Publishing Linux x64 backend...'
        & dotnet.exe publish (Join-Path $root 'backend\Felix.Api.csproj') -c Release -r linux-x64 --self-contained true -o $source
        if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed. Nothing was uploaded.' }
    }

    $files = @(Get-ChildItem -LiteralPath $source -Force | ForEach-Object { $_.FullName })
    if ($files.Count -eq 0) { throw 'Build output is empty. Nothing was uploaded.' }

    Write-Host ''
    Write-Host 'For a first connection, verify the SSH host key fingerprint before accepting it.'
    if ($Project -eq 'api') {
        $stage = '/opt/felix/upload/api/staging/' + $releaseId
        Write-Host 'Checking server file hashes...'
        $remoteHashes = @(& ssh.exe -p $port @sshOptions $remote "if [ -d /opt/felix/api ]; then cd /opt/felix/api && find . -type f ! -path './logs/*' -exec sha256sum '{}' +; fi")
        if ($LASTEXITCODE -ne 0) { throw 'Could not read the server file hashes.' }
        $known = @{}
        foreach ($line in $remoteHashes) {
            if ($line -match '^([0-9a-fA-F]{64})  \./(.+)$') { $known[$Matches[2]] = $Matches[1].ToLowerInvariant() }
        }
        $manifest = [System.Collections.Generic.List[string]]::new()
        $changed = [System.Collections.Generic.List[string]]::new()
        foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File -Force) {
            $relative = $file.FullName.Substring($source.Length).TrimStart('\', '/').Replace('\', '/')
            if ($relative -notmatch '^[a-zA-Z0-9_./+@ -]+$' -or $relative -match '(^|/)\.\.?(/|$)' -or $relative -match '[\r\n]') {
                throw "Unsupported publish file path: $relative"
            }
            if ($relative -match '(?i)(^|/)(data|logs?|appsettings\.Production\.json)(/|$)|\.(db|sqlite|sqlite3|log)(-|$)') {
                throw "Protected data or configuration cannot be published: $relative"
            }
            $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            $manifest.Add("$hash  $relative")
            if (-not $known.ContainsKey($relative) -or $known[$relative] -ne $hash) { $changed.Add($relative) }
        }
        if ($manifest.Count -eq 0) { throw 'Publish output is empty.' }
        $utf8 = [System.Text.UTF8Encoding]::new($false)
        $manifestPath = Join-Path $work 'manifest.txt'
        $listPath = Join-Path $work 'changes.list'
        $archive = Join-Path $work 'changes.tar'
        $helper = Join-Path $work 'deploy-api.sh'
        $bundle = Join-Path $work 'deployment-bundle.tar'
        $bundleName = 'deployment-' + $releaseId + '.tar'
        $remoteBundle = '/opt/felix/upload/api/' + $bundleName
        [System.IO.File]::WriteAllText($manifestPath, (($manifest -join "`n") + "`n"), $utf8)
        [System.IO.File]::WriteAllText($listPath, (($changed -join "`n") + "`n"), $utf8)
        $helperText = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'deploy-api.sh')).Replace("`r`n", "`n")
        [System.IO.File]::WriteAllText($helper, $helperText, $utf8)
        if ($changed.Count -gt 0) {
            & tar.exe -cf $archive -C $source -T $listPath
            if ($LASTEXITCODE -ne 0) { throw 'Could not create the incremental archive.' }
        } else {
            [System.IO.File]::WriteAllBytes($archive, [byte[]]::new(1024))
        }
        & tar.exe -cf $bundle -C $work 'deploy-api.sh' 'manifest.txt' 'changes.tar'
        if ($LASTEXITCODE -ne 0) { throw 'Could not create the deployment bundle.' }
        Write-Host "Uploading $($changed.Count) changed files out of $($manifest.Count) published files."
        $destination = '{0}:{1}' -f $remote, $remoteBundle
        & scp.exe -P $port @sshOptions $bundle $destination
        if ($LASTEXITCODE -ne 0) { throw 'Upload failed; backend was not stopped.' }
        Write-Host 'Applying changes and restarting the backend...'
        $remoteCommand = "stage='$stage'; bundle='$remoteBundle'; if mkdir -m 700 -p `"`$stage`" && tar -xf `"`$bundle`" -C `"`$stage`" && bash `"`$stage/deploy-api.sh`" `"`$stage`"; then result=0; else result=`$?; fi; rm -f -- `"`$bundle`"; rm -rf -- `"`$stage`"; exit `"`$result`""
        & ssh.exe -p $port @sshOptions $remote $remoteCommand
        if ($LASTEXITCODE -ne 0) { throw 'Backend deployment failed. Review server messages above; there is no automatic rollback.' }
        Write-Host 'Backend deployment completed.'
    } else {
        Write-Host 'The target directory must already exist and be writable by the SSH user.'
        Write-Host 'The frontend upload can overwrite files and does not remove old files.'
        $destination = '{0}@{1}:{2}/' -f $user, $serverHost, $target.TrimEnd('/')
        Write-Host "Uploading $Project to $destination"
        & scp.exe -P $port @sshOptions -r @files $destination
        if ($LASTEXITCODE -ne 0) { throw 'Upload failed; some files may already have been copied.' }
        Write-Host 'Frontend upload completed.'
    }
} catch {
    Write-Host "Deployment failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    if ($Project -eq 'api' -and $work -and (Test-Path -LiteralPath $work -PathType Container)) {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}