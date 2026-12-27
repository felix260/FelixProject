# Felix 个人管理平台

当前是第一阶段基础项目：Vue 管理后台、uni-app 客户端和 ASP.NET Core Web API。后台支持管理员登录、工作台和任务的新增、查询、编辑、删除；微信登录、公众号消息、商城、角色权限等尚未实现。

## 目录

- `backend/`：.NET Web API，使用 SqlSugar、SQLite、NLog；Redis 当前仅用于可选健康检查。
- `frontend/admin/`：Vue 管理后台。
- `frontend/client/`：uni-app H5 和微信小程序基础页面。
- `frontend/README.md`：前端构建及部署说明。

## 环境

- .NET 10 SDK。
- Node.js 22 LTS，以及 npm。当前系统 Node.js 16 不满足前端依赖要求。
- Redis 可选；微信开发者工具用于小程序调试。

## 启动后端（Windows PowerShell）

本机开发已配置 .NET 用户机密，VS Code 选择 `Felix.Api` 开发启动配置后可读取密钥。用户机密只存放在当前 Windows 用户的本机目录，不会随项目复制到其他电脑，也不适合生产环境。环境变量 `Security__JwtKey` 如果存在，会覆盖用户机密中的值。

在项目根目录执行以下操作。先生成并妥善保存一份密钥：它必须是至少 32 字节的随机数据，以 Base64 编码。密钥应在重启之间保持不变，不要提交到代码仓库。

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
[Convert]::ToBase64String($bytes)
```

在当前终端设置环境变量后启动。管理员密码自行设置，至少 12 个字符，不要使用示例密码。第一次运行才需要提供用户名和密码；已创建账户后移除这两项环境变量。

```powershell
$env:Security__JwtKey = '替换为保存的 Base64 密钥'
$env:SeedAdmin__UserName = '替换为管理员用户名'
$env:SeedAdmin__Password = '替换为管理员密码'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5000'
dotnet run --project .\backend\Felix.Api.csproj
```

SQLite 数据默认保存在 `backend/data/felix.db`，请定期备份。Redis 不是启动必需项；需要健康检查时可通过 `Redis__ConnectionString` 配置。生产环境必须启用 HTTPS，安全保存密钥并配置实际允许的跨域来源。

## 发布 Linux x86_64 后端

后端代码更新后，在 Windows 资源管理器中双击项目根目录的 `发布后端.bat`。脚本会生成 Linux x86_64 自包含发布文件，并在成功后自动打开 `publish/api/`。将其中的文件上传到服务器的后端程序目录，再重启 systemd 服务。该脚本只发布后端，不会发布 Vue 管理后台；数据库和服务器环境配置不在发布目录中，不要覆盖它们。

在 Linux x86_64 服务器上，进入项目源码目录后执行 `bash 发布后端.sh`，可使用当前用户的 `~/.dotnet/dotnet` 或 PATH 中的 .NET SDK 构建相同的自包含发布文件，输出到源码目录下的 `publish/api/`。脚本只生成文件，不会更新正式运行目录或重启服务；请根据服务器实际部署配置安装并重启，保留数据库和密钥。

Vue 管理后台更新后，双击项目根目录的 `发布前端.bat`。脚本会在依赖缺失时执行 `npm ci`，再构建前端，并打开 `frontend/admin/dist/`。管理后台构建时使用 `/admin/` 路径，将 `dist/` 中的内容复制到 Nginx 网站根目录的 `admin/` 子目录，并为后台路由配置回退到 `/admin/index.html`。此脚本只发布 Vue 管理后台，不构建 uni-app 小程序或 H5 客户端。

在 Linux 服务器上，进入项目源码目录后执行 `bash 发布前端.sh`。脚本使用当前用户的 `~/node22/bin` 或 PATH 中的 Node.js 和 npm，每次按锁文件安装依赖并构建，产物在 `frontend/admin/dist/`。它不会自动复制文件到 Nginx 目录，也不构建 uni-app 客户端。内存较小时请先后运行前后端构建，不要同时运行。

## 启动前端

### 一条命令启动后端和管理后台

在项目根目录执行一次 `npm install` 安装统一启动工具；之后每次只需运行：

```powershell
npm run dev
```

这会同时启动后端和管理后台。浏览器打开 `http://127.0.0.1:5173`，按 `Ctrl+C` 可同时停止两项服务。首次运行前需按上文配置管理员账号；JWT 开发密钥保存在本机 .NET 用户机密中。

### 分开启动

使用 Node.js 22，分别在各自目录安装依赖并启动。管理后台默认访问 `http://127.0.0.1:5173`，开发代理将 `/api` 转发到后端的 `http://127.0.0.1:5000`。

```powershell
cd .\frontend\admin
npm install
npm run dev
```

另开终端启动客户端 H5：

```powershell
cd .\frontend\client
npm install
npm run dev:h5
```

在客户端目录运行 `npm run build:mp-weixin` 后，可使用微信开发者工具导入 `dist/build/mp-weixin`。需填写自己的小程序 AppID；真实登录、公众号授权和消息回调目前尚未实现。

## 当前限制

- 本项目不是完整管理系统：用户/角色/权限管理、微信实际接入、商城、上传和接口文档均未实现。
- 登录令牌仅保存在后台页面内存中，刷新后需重新登录；退出不会撤销已签发的令牌。
- Redis 尚未参与业务缓存；SQLite 适合初期轻量场景。
- 当前数据表由 SqlSugar 启动时创建，正式部署前应设计数据库迁移、备份及恢复策略。
- 管理后台和客户端均已构建验证；当前还没有自动化测试项目。后台生产构建存在 JavaScript 包体积提示，后续可按需拆分。