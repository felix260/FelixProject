#!/usr/bin/env bash
set -euo pipefail

# 不依赖当前所在目录；发布结果与 Windows 脚本一样放在项目的 publish/api。
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"

# 优先使用当前用户目录中的 SDK；否则尝试使用 PATH 中的 dotnet。
if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
    dotnet_cmd="${HOME}/.dotnet/dotnet"
elif command -v dotnet >/dev/null 2>&1; then
    dotnet_cmd="$(command -v dotnet)"
else
    echo "未找到 dotnet，请先安装 .NET 10 SDK。" >&2
    exit 1
fi

echo "正在发布 Linux x86_64 后端……"
"$dotnet_cmd" publish "$project_dir/backend/Felix.Api.csproj" \
    -c Release -r linux-x64 --self-contained true \
    -o "$project_dir/publish/api"

echo "发布成功：$project_dir/publish/api"
echo "此脚本只生成发布文件，不会更新或重启正在运行的服务。"