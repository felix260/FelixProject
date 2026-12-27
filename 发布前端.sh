#!/usr/bin/env bash
set -euo pipefail

# 不依赖运行脚本时所在的目录。
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
admin_dir="$project_dir/frontend/admin"

# 优先使用当前用户目录中安装的 Node.js 22。
if [[ -x "$HOME/node22/bin/node" && -x "$HOME/node22/bin/npm" ]]; then
    export PATH="$HOME/node22/bin:$PATH"
fi
if ! command -v node >/dev/null 2>&1 || ! command -v npm >/dev/null 2>&1; then
    echo "未找到 Node.js 或 npm，请先安装 Node.js 22。" >&2
    exit 1
fi

echo "正在根据锁文件安装管理后台依赖……"
npm --prefix "$admin_dir" ci --include=dev --no-audit --no-fund

echo "正在构建管理后台……"
npm --prefix "$admin_dir" run build

echo "构建成功：$admin_dir/dist"
echo "此脚本只生成前端文件，不会更新 Nginx 网站目录，也不包含小程序。"