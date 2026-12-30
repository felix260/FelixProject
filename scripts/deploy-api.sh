#!/usr/bin/env bash
set -Eeuo pipefail
umask 022
export LC_ALL=C
base=/opt/felix
target=$base/api
state=$base/.api-deployed-manifest
service=/etc/systemd/system/felix-api.service
config=/etc/sysconfig/felix-api
stage=${1:?Missing staging directory}
[[ $# -eq 1 && $stage =~ ^/opt/felix/upload/api/staging/[[:xdigit:]]{32}$ ]] || { echo 'Invalid staging directory.' >&2; exit 1; }
[[ $(id -u) -eq 0 ]] || { echo 'Deployment requires root.' >&2; exit 1; }
for cmd in python3 tar curl flock ss systemctl journalctl openssl; do
    command -v "$cmd" >/dev/null || { echo "Missing command: $cmd" >&2; exit 1; }
done
tar --version | grep -q 'GNU tar' || { echo 'GNU tar is required.' >&2; exit 1; }
[[ -d $base/data && ! -L $base/data && -f $base/data/felix.db && ! -L $base/data/felix.db ]] || { echo 'Database missing or has a symlinked path.' >&2; exit 1; }
# Reject symlinked or untrusted-writable upload ancestors.
python3 - "$stage" <<'PY'
import os, stat, sys
p = '/'
for part in sys.argv[1].strip('/').split('/'):
    p = os.path.join(p, part)
    s = os.lstat(p)
    if not stat.S_ISDIR(s.st_mode) or s.st_uid != 0 or s.st_mode & 0o022:
        sys.exit('Unsafe staging ancestor: ' + p)
PY
[[ ! -L $base/.deploy.lock ]] || { echo 'Unsafe lock file.' >&2; exit 1; }
exec 9>"$base/.deploy.lock"
flock -n 9 || { echo 'Another deployment is running.' >&2; exit 1; }
work=$(mktemp -d "$base/.api-deploy.XXXXXXXX")
stopped=false
finish() {
    local code=$?
    trap - EXIT
    if [[ $code -ne 0 && $stopped == true ]]; then
        echo 'Deployment failed; service stopped, no rollback performed.' >&2
        systemctl stop felix-api.service || true
        journalctl -u felix-api.service -n 50 --no-pager >&2 || true
    fi
    rm -rf -- "$work"
    exit "$code"
}
trap finish EXIT

# Work from private snapshots even if an uploader resumes during deployment.
mkdir "$work/upload"
python3 - "$stage" "$work/upload" <<'PY'
import os, shutil, stat, sys
for name in ('manifest.txt', 'changes.tar'):
    source = os.path.join(sys.argv[1], name)
    fd = os.open(source, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, 'rb') as f:
        s = os.fstat(f.fileno())
        if not stat.S_ISREG(s.st_mode) or s.st_uid != 0 or s.st_mode & 0o022 or s.st_nlink != 1:
            sys.exit('Unsafe upload file: ' + source)
        with open(os.path.join(sys.argv[2], name), 'xb') as out:
            shutil.copyfileobj(f, out)
PY
upload=$work/upload

[[ ! -L $service ]] || { echo 'Service file is a symlink.' >&2; exit 1; }
if [[ -e $service ]] && ! grep -Fxq '# Managed by FelixProject deploy-api.sh' "$service"; then
    echo 'Existing service is not managed by FelixProject.' >&2; exit 1
fi
fragment=$(systemctl show felix-api.service --property=FragmentPath --value 2>/dev/null) || fragment=
[[ -z $fragment || $fragment == "$service" ]] || { echo 'Service is loaded from another location.' >&2; exit 1; }
dropins=$(systemctl show felix-api.service --property=DropInPaths --value 2>/dev/null) || dropins=
[[ -z $dropins ]] || { echo 'Service has local overrides; preserve and inspect them before deployment.' >&2; exit 1; }
check_port() {
    local listeners group line pid found cg
    listeners=$(ss -H -ltnp 'sport = :5000')
    [[ -n $listeners ]] || return 0
    [[ -f $service ]] && grep -Fxq '# Managed by FelixProject deploy-api.sh' "$service" && systemctl is-active --quiet felix-api.service || {
        echo 'Port 5000 is occupied by a non-managed service.' >&2; return 1;
    }
    group=$(systemctl show felix-api.service --property=ControlGroup --value)
    [[ -n $group && $group != / ]] || return 1
    while IFS= read -r line; do
        found=false
        while [[ $line =~ pid=([0-9]+) ]]; do
            pid=${BASH_REMATCH[1]}; line=${line#*pid=$pid}; found=true
            cg=$(cat "/proc/$pid/cgroup") || return 1
            if ! printf '%s\n' "$cg" | grep -Eq ":[^:]*:${group}(/|$)"; then
                echo "Port 5000 has an unmanaged listener: $pid" >&2; return 1
            fi
        done
        [[ $found == true ]] || { echo 'Cannot identify port listener.' >&2; return 1; }
    done <<< "$listeners"
}
check_port

# Parse the untrusted tar without extracting it. Only reconstructed regular
# files are handed to GNU tar. Validate all paths before any service downtime.
cat > "$work/verify.py" <<'PY'
import hashlib, os, re, stat, sys, tarfile
stage, target, state, work, mode = sys.argv[1:]
def fail(message): sys.exit(message)
def safe_name(p):
    parts = p.lower().split('/')
    n = parts[-1]
    return (p and not p.startswith('/') and '\\' not in p and
            all(32 <= ord(c) <= 126 for c in p) and
            all(x not in ('', '.', '..') for x in parts) and
            not any(x in ('data', 'logs', 'log') for x in parts) and
            n != 'appsettings.production.json' and
            not n.endswith(('.db', '.sqlite', '.sqlite3', '.log')) and
            not any(x in n for x in ('.db-', '.sqlite-', '.sqlite3-', '.log.')))
def regular(p):
    s = os.lstat(p)
    if not stat.S_ISREG(s.st_mode) or s.st_uid != 0 or s.st_mode & 0o022 or s.st_nlink != 1:
        fail('Unsafe file: ' + p)
def manifest(p, required):
    if not os.path.lexists(p):
        if required: fail('Missing manifest: ' + p)
        return {}
    regular(p)
    with open(p, 'rb') as f: data = f.read()
    if not data or not data.endswith(b'\n') or b'\r' in data: fail('Invalid manifest line endings: ' + p)
    result = {}
    for line in data.splitlines():
        try: text = line.decode('ascii')
        except UnicodeDecodeError: fail('Non-ASCII manifest')
        m = re.fullmatch(r'([0-9a-fA-F]{64})  (.+)', text)
        if not m or not safe_name(m.group(2)) or m.group(2) in result: fail('Invalid manifest entry: ' + repr(text))
        result[m.group(2)] = m.group(1).lower()
    for name in result:
        parts = name.split('/')
        if any('/'.join(parts[:i]) in result for i in range(1, len(parts))): fail('Conflicting paths: ' + name)
    return result
def target_path(name):
    p = target
    for part in name.split('/')[:-1]:
        p = os.path.join(p, part)
        if os.path.lexists(p):
            s = os.lstat(p)
            if not stat.S_ISDIR(s.st_mode) or s.st_uid != 0 or s.st_mode & 0o022: fail('Unsafe target directory: ' + p)
    p = os.path.join(target, *name.split('/'))
    if os.path.lexists(p): regular(p)
    return p
def digest(p):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1024 * 1024), b''): h.update(b)
    return h.hexdigest()
new = manifest(os.path.join(stage, 'manifest.txt'), True)
if not {'Felix.Api', 'Felix.Api.dll'} <= new.keys(): fail('Incomplete API manifest')
old = manifest(state, False)
if os.path.lexists(target):
    s = os.lstat(target)
    if not stat.S_ISDIR(s.st_mode) or s.st_uid != 0 or s.st_mode & 0o022: fail('Unsafe target directory')
for name in old.keys() | new.keys(): target_path(name)
if mode == 'prepare':
    archive = os.path.join(stage, 'changes.tar'); regular(archive)
    changed = set()
    with tarfile.open(archive, mode='r:') as tar:
        for member in tar:
            name = member.name
            while name.startswith('./'): name = name[2:]
            if member.isdir():
                name = name.rstrip('/')
                if not name or name == '.': continue
                if not safe_name(name) or not any(p.startswith(name + '/') for p in new): fail('Unexpected tar directory: ' + repr(name))
                continue
            if not member.isfile() or not safe_name(name) or name not in new or name in changed:
                fail('Unsafe, unexpected or duplicate tar entry: ' + repr(name))
            changed.add(name)
            out = os.path.join(work, 'files', *name.split('/'))
            os.makedirs(os.path.dirname(out), mode=0o755, exist_ok=True)
            h = hashlib.sha256()
            with tar.extractfile(member) as source, open(out, 'xb') as f:
                for block in iter(lambda: source.read(1024 * 1024), b''):
                    h.update(block); f.write(block)
            if h.hexdigest() != new[name]: fail('Uploaded file hash mismatch: ' + name)
            os.chmod(out, 0o755 if member.mode & 0o111 or name in ('Felix.Api', 'createdump') else 0o644)
    for name, expected in new.items():
        p = target_path(name)
        if os.path.lexists(p) and name not in old: fail('Refusing to overwrite unmanaged file: ' + p)
        if name not in changed and (not os.path.isfile(p) or digest(p) != expected): fail('File missing from upload: ' + name)
    with open(os.path.join(work, 'changed.list'), 'wb') as f:
        for name in sorted(changed): f.write(name.encode('ascii') + b'\0')
    union = dict(old); union.update(new)
    with open(os.path.join(work, 'pending'), 'w', encoding='ascii', newline='\n') as f:
        for name in sorted(union): f.write(union[name] + '  ' + name + '\n')
    with open(os.path.join(work, 'removed.list'), 'wb') as f:
        for name in sorted(old.keys() - new.keys()):
            path = target_path(name)
            lower = name.lower().split('/')[-1]
            if (lower.startswith('appsettings') or lower.endswith(('.config', '.ini', '.env', '.yaml', '.yml', '.conf', '.json', '.xml', '.toml', '.properties')) or
                    (os.path.isfile(path) and digest(path) != old[name])):
                print('Preserving removed configuration or modified file:', name, file=sys.stderr)
                continue
            f.write(name.encode('ascii') + b'\0')
elif mode == 'verify':
    for name, expected in new.items():
        p = target_path(name)
        if not os.path.isfile(p) or digest(p) != expected: fail('Installed hash mismatch: ' + name)
else: fail('Unknown mode')
PY
mkdir -p "$work/files"
python3 "$work/verify.py" "$upload" "$target" "$state" "$work" prepare
tar -C "$work/files" --null --verbatim-files-from --no-recursion -cf "$work/safe.tar" -T "$work/changed.list"

if ! id felix >/dev/null 2>&1; then useradd --system --user-group --home-dir "$base" --shell /sbin/nologin felix; fi
chown felix "$base/data" "$base/data/felix.db"
for file in "$base/data/felix.db-wal" "$base/data/felix.db-shm"; do
    if [[ -e $file && ! -L $file ]]; then chown felix "$file"; fi
done
chmod u+rwx "$base/data"; chmod u+rw "$base/data/felix.db"
mkdir -p /etc/sysconfig
[[ ! -L $config ]] || { echo 'Configuration is a symlink.' >&2; exit 1; }
if [[ ! -e $config ]]; then
    key=$(openssl rand -base64 48)
    (umask 077; set -o noclobber; printf 'ASPNETCORE_URLS=http://127.0.0.1:5000\nDatabase__Path=/opt/felix/data/felix.db\nSecurity__JwtKey=%s\n' "$key" > "$config")
    unset key
fi
if ! grep -Fxq 'ASPNETCORE_URLS=http://127.0.0.1:5000' "$config" ||
   ! grep -Fxq 'Database__Path=/opt/felix/data/felix.db' "$config" ||
   ! grep -q '^Security__JwtKey=.' "$config"; then
    echo "Existing $config is incomplete or uses different paths." >&2; exit 1
fi
chown root:root "$config"; chmod 600 "$config"
check_port
stopped=true
if [[ -f $service || -n $fragment ]]; then systemctl stop felix-api.service; fi
[[ -z $(ss -H -ltn 'sport = :5000') ]] || { echo 'Port 5000 remains occupied.' >&2; exit 1; }
mkdir -p "$target"
install -m 600 "$work/pending" "$work/pending.state"
mv -fT "$work/pending.state" "$state"
tar -C "$target" --no-same-owner --no-same-permissions --unlink-first -xf "$work/safe.tar"
chmod 755 "$target/Felix.Api"
python3 "$work/verify.py" "$upload" "$target" "$state" "$work" verify
while IFS= read -r -d '' name; do rm -f -- "$target/$name"; done < "$work/removed.list"
install -m 600 "$upload/manifest.txt" "$work/final.state"
mv -fT "$work/final.state" "$state"
cat > "$work/felix-api.service" <<'EOF'
# Managed by FelixProject deploy-api.sh
[Unit]
Description=Felix API
After=network.target

[Service]
WorkingDirectory=/opt/felix/api
ExecStart=/opt/felix/api/Felix.Api
User=felix
EnvironmentFile=/etc/sysconfig/felix-api
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
EOF
install -m 644 "$work/felix-api.service" "$service"
systemctl daemon-reload
mkdir -p "$target/logs"
[[ -d $target/logs && ! -L $target/logs ]] || { echo 'Unsafe logs directory.' >&2; exit 1; }
chown felix "$target/logs"
systemctl start felix-api.service
healthy=false
for attempt in {1..15}; do
    if systemctl is-active --quiet felix-api.service && curl --silent --fail --max-time 2 http://127.0.0.1:5000/health/ready >/dev/null; then
        check_port; healthy=true; break
    fi
    sleep 1
done
[[ $healthy == true ]] || { echo 'Readiness check failed.' >&2; exit 1; }
systemctl enable felix-api.service
stopped=false
echo 'Incremental deployment completed; service is healthy and enabled. No rollback is available.'