# Felix 前端

两个独立工程：`admin/` 为 Vue 3 管理后台；`client/` 为 uni-app Vue 3 客户端。使用 Node.js 22 LTS 和 npm。分别在工程目录执行 `npm install` 安装依赖。

## 后端连接

后端未配置固定监听端口或 launchSettings，未设置监听环境变量时 ASP.NET Core 通常监听 `http://localhost:5000`；部署环境的 `ASPNETCORE_URLS`、`ASPNETCORE_HTTP_PORTS` 等可改变端口。两个 Vite 开发服务器默认将 `/api` 和 `/health` 代理到 `http://127.0.0.1:5000`。如后端端口不同，启动 Vite 前在当前 PowerShell 会话设置 `API_PROXY_TARGET`（例如 `$env:API_PROXY_TARGET='http://127.0.0.1:端口'`）。这只是服务端代理目标，不要放入密码或密钥。

后端需要从运行环境设置 JWT 密钥；首次创建管理员还需设置管理员用户名和密码。请使用后端任务提供的启动方式及凭据，不要将秘密放进前端文件。后台使用 `/api/auth/login`、`/api/auth/me` 及 Bearer 认证的 `/api/tasks`。开发环境后端 CORS 允许 localhost/127.0.0.1 的 5173、8080 端口；使用代理时浏览器请求同源，不依赖跨域设置。生产环境 Vite 代理不生效，应由部署服务器把同源 `/api` 转发给后端；管理后台构建路径为 `/admin/`，需将后台路由回退到 `/admin/index.html`。生产环境应使用 HTTPS。

## 管理后台

在 `admin/` 执行 `npm run dev`，访问终端显示的地址（默认 `http://127.0.0.1:5173`）；`npm run build` 进行类型检查和生产构建。支持登录、任务列表分页、新建、编辑和删除、退出。密码不会持久化；访问令牌只保留在页面内存，刷新或关闭页面需重新登录。后台的退出仅清除本地会话，不会撤销服务端已签发的令牌。后台不展示或虚构权限、商城或微信功能。

## uni-app 客户端

在 `client/` 执行 `npm run dev:h5` 开发 H5；`npm run build:h5` 构建 H5；`npm run build:mp-weixin` 构建微信小程序。小程序产物位于 `client/dist/build/mp-weixin`，使用微信开发者工具导入，并在开发者工具中配置自己的 AppID。H5 产物位于 `client/dist/build/h5`。

客户端当前仅提供首页及个人中心的未接入状态展示，没有调用受保护任务接口或假装完成微信登录。H5 的开发代理不能用于已编译的小程序；未来接入 API 时需要配置实际 HTTPS 服务地址和微信小程序合法请求域名，并实现真实的微信身份认证。不要在客户端代码中保存任何密钥。