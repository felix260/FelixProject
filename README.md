# Felix 个人管理平台

当前项目包含 Vue 管理后台、uni-app 客户端和 ASP.NET Core Web API。管理后台支持登录、任务、用户/部门/角色/权限/菜单/字典管理，以及请假申请和审批。出入库、待办流程、微信登录、公众号消息和商城尚未实现。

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

在当前终端设置环境变量后启动。管理员密码自行设置，至少 6 个字符，不要使用示例密码。第一次运行才需要提供用户名和密码；已创建账户后移除这两项环境变量。

```powershell
$env:Security__JwtKey = '替换为保存的 Base64 密钥'
$env:SeedAdmin__UserName = '替换为管理员用户名'
$env:SeedAdmin__Password = '替换为管理员密码'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5000'
dotnet run --project .\backend\Felix.Api.csproj
```

SQLite 数据默认保存在 `backend/data/felix.db`，请定期备份。Redis 不是启动必需项；需要健康检查时可通过 `Redis__ConnectionString` 配置。生产环境必须启用 HTTPS，安全保存密钥并配置实际允许的跨域来源。

## 基础管理模块与数据库升级

- **用户**：新增、编辑、启停、删除账号，设置部门和角色；管理员可为用户设置新密码，密码只存哈希。
- **部门**：维护部门树、排序和启停状态；有下级部门时不能删除。
- **角色与权限**：给角色分配菜单和后端权限。后端 API 会逐次校验权限，不只依赖前端隐藏菜单。内置超级管理员角色不可修改或删除。
- **菜单**：维护名称、路由、图标、层级和权限编码；角色可以分配可见菜单。
- **字典**：维护字典类型及键值项。
- **请假管理**：用户提交请假起止时间和事由，可编辑或撤销待审批申请；拥有 `leave.approve` 权限的用户可查看全部申请并批准或驳回（驳回需填写意见）。申请人仅能查看自己的申请，审批接口在后端独立校验权限。

数据库启动时由 `DatabaseMigrations` 按版本升级。升级脚本在 `backend/DatabaseMigrations.cs`，已应用的迁移不可修改；后续结构变化应追加新版本。Migration 4 创建请假申请表并初始化 `leave.access`、`leave.approve` 权限及请假菜单，内置超级管理员会自动获得新权限。其他角色需在角色权限页面手动分配请假权限和菜单。此前迁移会把现有 `Administrators` 账号及密码哈希复制为用户，不删除旧表或业务数据。正式服务器升级前请先备份 SQLite 文件；发布程序不会上传或覆盖数据库。

首次安装若数据库尚无管理员，设置 `SeedAdmin__UserName` 和 `SeedAdmin__Password` 创建首个用户，该用户会获得超级管理员角色。已经有管理员的数据库会迁移既有账号，不应通过重新复制本机数据库来更新正式数据。

## 发布 Linux x86_64 后端

### 双击自动上传并重启

在 `scripts/deploy.local.json` 中配置服务器地址、SSH 用户、端口，`apiTarget` 设置为 `/opt/felix/upload/api`。自动部署目前要求 SSH 用户为 `root`，服务器需要 systemd、Python 3、GNU tar、curl、OpenSSL、flock 和 ss；Windows 需要 .NET SDK、OpenSSH 和 tar。配置文件仅保存在本机，不提交到 Git。

后端发布使用本机 OpenSSH 配置的认证方式，可使用服务器密码或已配置的 SSH 密钥；不要求必须配置专用密钥。SSH 密钥登录是可选项，如需配置可双击 `配置发布免密登录.bat`。首次连接须核对服务器主机密钥指纹。

首次使用前，将已有数据库上传到 `/opt/felix/data/felix.db`，并确认是需要使用的数据库。如果之前手动启动的后端仍占用 5000 端口，请先运行 `sudo ss -ltnp | grep ':5000'`，核对进程后停止它；脚本不会自动终止未知进程。如果服务器已有同名 `felix-api.service`，脚本不会覆盖非本脚本管理的服务。

双击 `发布并上传后端.bat`：脚本构建 Linux x86_64 自包含包，对比服务器程序文件的 SHA-256，仅将新增或内容改变的文件上传。上传内容合并为单个 tar 包，服务器校验文件后停止服务，将变化文件覆盖到 `/opt/felix/api` 并重启；首次发布通常需要上传全部文件。首次执行自动创建服务及固定 JWT 密钥；服务使用 `/opt/felix/data/felix.db`，并设置开机自启。使用 SSH 密码认证时，当前流程最多建立三次连接（查哈希、上传单个包、执行部署），可能分别提示输入服务器密码；配置 SSH 公钥可选用于免去这些提示。首次连接时应核对服务器主机密钥指纹。请勿在上传过程中同时启动另一次发布。

服务配置和密钥保存在服务器 `/etc/sysconfig/felix-api`，数据库不在发布目录中。部署不保留旧版本，也不支持自动回滚；更新有短暂中断，如果覆盖后启动失败，服务会停止，需要修复后重新发布。只删除由该部署脚本记录且新版本已移除的程序文件，不删除数据库、日志和服务器生产配置；程序自带的 `appsettings.json` 仍属于发布文件，不要在服务器直接修改，应使用独立的环境配置。部署成功后会尝试清理本次暂存目录，上传或部署失败时可能需要手动清理。之前版本方案生成的 `/opt/felix/releases` 不会自动删除。初次从临时随机密钥切换时，旧登录令牌会失效。

查看服务状态和日志：

```bash
sudo systemctl status felix-api --no-pager
sudo journalctl -u felix-api -n 50 --no-pager
```

### 仅在本机构建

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

- 本项目不是完整管理系统：出入库、待办流程、微信实际接入、商城、文件上传和接口文档均未实现。请假管理目前包含单级批准/驳回，不含多级审批、假期额度或考勤联动。
- 登录令牌仅保存在后台页面内存中，刷新后需重新登录；退出不会撤销已签发的令牌。
- Redis 尚未参与业务缓存；SQLite 适合初期轻量场景。
- 数据库结构通过版本化 SQL 迁移升级；正式部署前和升级前仍应备份并验证恢复流程。
- 当前还没有自动化测试项目。后台生产构建可能提示 JavaScript 包体积较大，后续可按需拆分。