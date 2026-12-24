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

## 启动前端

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