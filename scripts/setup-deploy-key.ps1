$ErrorActionPreference = 'Stop'
try {
    $config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'deploy.local.json') -Raw | ConvertFrom-Json
    $serverHost = [string]$config.host
    $user = [string]$config.user
    $port = 0
    if ($serverHost -notmatch '^[a-zA-Z0-9][a-zA-Z0-9.-]*$' -or
        $user -notmatch '^[a-zA-Z_][a-zA-Z0-9_.-]*[$]?$' -or
        -not [int]::TryParse([string]$config.port, [ref]$port) -or $port -lt 1 -or $port -gt 65535) {
        throw 'Invalid server, user or port in scripts\deploy.local.json.'
    }
    foreach ($command in @('ssh.exe', 'ssh-keygen.exe')) {
        if (-not (Get-Command $command -ErrorAction SilentlyContinue)) { throw "$command not found. Install Windows OpenSSH Client." }
    }
    $directory = Join-Path $env:USERPROFILE '.ssh'
    $key = Join-Path $directory 'felix_deploy_ed25519'
    $public = $key + '.pub'
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    if (-not (Test-Path -LiteralPath $key -PathType Leaf)) {
        if (Test-Path -LiteralPath $public) { throw 'Public key exists without private key. Resolve this before generating a key.' }
        Write-Host 'Creating a dedicated SSH key. For convenience, press Enter twice for an empty passphrase.'
        Write-Host 'An empty passphrase means anyone who obtains this private key can use it; protect your Windows account.'
        Write-Host 'Alternatively set a passphrase and configure Windows ssh-agent to avoid repeated passphrase prompts.'
        & ssh-keygen.exe -t ed25519 -f $key -C 'felix-deploy'
        if ($LASTEXITCODE -ne 0) { throw 'SSH key creation failed.' }
    }
    if (-not (Test-Path -LiteralPath $public -PathType Leaf)) { throw 'Public key missing. Restore the matching .pub file first.' }
    $publicText = (Get-Content -LiteralPath $public -Raw).Trim()
    if ($publicText -notmatch '^(ssh-ed25519) ([A-Za-z0-9+/]+={0,2})(?:\s+[^\r\n]*)?$') { throw 'Invalid SSH public key.' }
    $publicKey = $Matches[1] + ' ' + $Matches[2]
    $remote = '{0}@{1}' -f $user, $serverHost
    Write-Host ''
    Write-Host 'Installing the PUBLIC key on the server. You may need to enter your SSH password once.'
    Write-Host 'If asked to trust a new host key, verify the fingerprint before accepting.'
    $remoteCommand = "set -eu; install -d -o root -g root -m 700 /root/.ssh; touch /root/.ssh/authorized_keys; chown root:root /root/.ssh/authorized_keys; chmod 600 /root/.ssh/authorized_keys; grep -qxF '$publicKey' /root/.ssh/authorized_keys || printf '%s\n' '$publicKey' >> /root/.ssh/authorized_keys; chown root:root /root/.ssh/authorized_keys; chmod 600 /root/.ssh/authorized_keys; grep -qxF '$publicKey' /root/.ssh/authorized_keys"
    & ssh.exe -p $port -o StrictHostKeyChecking=ask -o PreferredAuthentications=password,keyboard-interactive -o PubkeyAuthentication=no $remote $remoteCommand
    if ($LASTEXITCODE -ne 0) { throw 'Public key installation failed. The private key remains on this computer.' }
    Write-Host 'Server confirmed the public key is present in /root/.ssh/authorized_keys.'
    Write-Host 'Testing key login. If your private key has a passphrase, unlock it using ssh-agent first.'
    & ssh.exe -p $port -o StrictHostKeyChecking=ask -o BatchMode=yes -o IdentitiesOnly=yes -i $key $remote 'true'
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Key authentication failed; collecting client-side SSH diagnostics (no password prompt)...' -ForegroundColor Yellow
        & ssh.exe -vv -p $port -o StrictHostKeyChecking=ask -o BatchMode=yes -o IdentitiesOnly=yes -i $key $remote 'true'
        throw 'Public key is present on the server, but sshd rejected it. Check the verbose SSH diagnostics above and server sshd authentication logs.'
    }
    Write-Host 'SSH key login verified. Future deployments should not require the server password.'
} catch {
    Write-Host "Setup failed: $_" -ForegroundColor Red
    exit 1
}