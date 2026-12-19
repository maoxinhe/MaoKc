# MaioKc Linux 一键安装

一个脚本解决原来「下载两个 tar.gz → 手动解压 → chmod → 装 .NET → 配 systemd」的繁琐流程。

> **离线预制**：`scripts/dotnet/` 已内置 .NET 10 ASP.NET Core Runtime（当前为 x64，`10.0.16`），安装时**无需联网下载运行时**，脚本优先本地解压。其他架构见[为其他架构补齐预制包](#为其他架构补齐预制包)。

## 为什么只需一个包

原发布产物分 `MaioKc-Daemon` 和 `MaioKc-Desktop` 两个 tar.gz。但 **Desktop 只是「启动本地 Daemon + 打开浏览器」的可选桌面壳**，服务器常驻场景完全用不到。本脚本只安装 Daemon（后端已内嵌 WebPanel 前端），解压后访问端口即可用面板，把两个包减成一个。

## 一条命令安装

```bash
curl -fsSL https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/install.sh | sudo bash
```

**一条命令装好全部**：脚本 + .NET 运行时 + Daemon 本体 + systemd 服务。脚本运行时会：

1. 从仓库 raw 拉取预制好的 .NET 10 运行时（带官方 sha512 校验，版本锁定 10.0.16），**不依赖微软在线安装器**；
2. 从 GitHub Release 下载对应架构的 Daemon 包；
3. 建服务、启动、打印面板地址与管理员密码位置。

> 前提：机器需能访问 GitHub（raw + Release）。若已 clone 了本仓库，进入 `scripts/` 目录直接 `sudo bash install.sh` 会用同目录的预制包，**连 .NET 都不用下载，全程离线**。完全离线的场景见[国内网络 / 离线](#国内网络--离线)。

若想先看脚本再执行（两步）：

```bash
curl -fsSL https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/install.sh -o install.sh
sudo bash install.sh
```

脚本会自动完成：

| 步骤 | 说明 |
| --- | --- |
| 探测架构 | 自动识别 `x86_64` / `aarch64` 及 glibc / musl，映射到 `linux-x64` 等 RID |
| 解析版本 | 默认取 GitHub 最新 Release（可用 `--version` 指定） |
| 安装运行时 | 检测 .NET 10 ASP.NET Core Runtime；缺失时**优先解压预制离线包**，找不到才联网 |
| 下载解压 | 下载对应 Daemon 包，解压到 `/opt/maokc`，赋予可执行权限 |
| 建服务 | 创建 `maokc` 系统用户 + systemd 服务，配置开机自启 |
| 启动 | 启动服务并打印面板地址与管理员凭据位置 |

安装完成后：

- 面板地址：`http://<服务器IP>:3888`
- 首次启动会生成随机管理员密码，位于 `/opt/maokc/DaemonData/默认账户信息.txt`，登录后请尽快改密。
- 数据（实例/用户/密钥）都在 `/opt/maokc/DaemonData/`，**升级不会动它**。

## 常用命令

```bash
sudo bash install.sh status              # 查看运行状态
sudo bash install.sh logs -n 200         # 看日志（-n 参数透传给 journalctl）
sudo bash install.sh restart             # 重启
sudo bash install.sh stop                # 停止

sudo bash install.sh update              # 升级到最新版（保留数据，失败自动回滚）
sudo bash install.sh --version v1.8.4 update  # 升级到指定版本

sudo bash install.sh uninstall           # 卸载（默认保留 DaemonData）
sudo bash install.sh uninstall --purge-data  # 卸载并删除全部数据（危险）
```

## 参数

| 参数 | 默认值 | 说明 |
| --- | --- | --- |
| `--port N` | `3888` | 监听端口 |
| `--host ADDR` | `0.0.0.0` | 监听地址；仅本机访问可设 `127.0.0.1` |
| `--version TAG` | latest | 指定版本，如 `v1.8.4` |
| `--asset-url URL` | — | 直接指定下载地址，绕过 GitHub API（适合国内镜像/离线环境） |
| `--dir PATH` | `/opt/maokc` | 安装目录 |
| `--yes` | — | 强制重装（忽略「服务已运行」提示） |
| `--skip-dotnet` | — | 跳过 .NET 运行时检测/安装 |
| `--purge-data` | — | 卸载时删除 DaemonData |

## 访问不了 GitHub：CNB 国内镜像

项目在 CNB 有国内镜像仓库 `maio.ke/panel`（源码由 GitHub 同步工作流自动推送）。脚本内置 `--mirror cnb`，把脚本、.NET 预制包、Daemon 包的来源全部切到 CNB，**全程不碰 GitHub**：

```bash
# 从 CNB 拿脚本（国内可访问）
curl -fsSL https://cnb.cool/maio.ke/panel/-/git/raw/dev/scripts/install.sh | sudo bash -s -- --mirror cnb
```

`--mirror cnb` 时脚本的行为：

| 资源 | 来源 |
| --- | --- |
| 版本号 | `cnb.cool/.../Version.props`（动态读取，跟随发版） |
| .NET 预制包 | `cnb.cool/.../scripts/dotnet/<RID>/`（带 sha512 校验） |
| Daemon 包 | `cnb.cool/.../releases/download/<版本>/`（注意：须用 `cnb.cool` 域名，`api.cnb.cool` 匿名会 401） |

> **前提**：CNB 的 `maio.ke/panel` 已设为**公开仓库**，上面这些 raw/release 地址均可匿名下载。若仓库被改回私有，匿名访问会返回 401/404，需在 CNB 网页端仓库设置里改回 Public（Open API 不支持改可见性）。

如果 CNB 也访问不了，或需要完全离线，用下面的 `--asset-url` + 本地预制包方式。

## 国内网络 / 离线

GitHub Release 下载慢时，可先把 tar.gz 放到任意可访问的地址（或本机 HTTP 服务），再用 `--asset-url` 指定：

```bash
sudo bash install.sh --asset-url https://mirror.example.com/MaioKc-Daemon_v1.8.4_linux-x64.tar.gz
```

文件名需与官方一致：`MaioKc-Daemon_<版本>_<RID>.tar.gz`，RID 取值 `linux-x64` / `linux-arm64` / `linux-musl-x64` / `linux-musl-arm64`。若已手动装好 .NET 10，可加 `--skip-dotnet` 避免联网检测。

## 为其他架构补齐预制包

仓库默认预制的是 `linux-x64`。要在 ARM / musl 机器上同样离线安装，把对应运行时包放进 `scripts/dotnet/<RID>/` 即可，脚本会按目录自动匹配（命名 `aspnetcore-runtime-<版本>-<RID>.tar.gz`）。

```bash
# 示例：补齐 linux-arm64（在一台能联网的机器上操作，再拷贝进仓库）
VER=10.0.16
RID=linux-arm64
URL="https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/${VER}/aspnetcore-runtime-${VER}-${RID}.tar.gz"
mkdir -p scripts/dotnet/${RID}
curl -fSL "$URL" -o scripts/dotnet/${RID}/aspnetcore-runtime-${VER}-${RID}.tar.gz
curl -fsSL "${URL}.sha512" -o /tmp/dn.sha512
(cd scripts/dotnet/${RID} && sha512sum -c /tmp/dn.sha512)   # 官方校验
```

四种 RID 及对应包：

| RID | 运行时包（约） |
| --- | --- |
| `linux-x64` | 48 MB ✅ 已预制 |
| `linux-arm64` | 47 MB |
| `linux-musl-x64` | 48 MB |
| `linux-musl-arm64` | 47 MB |

如果机器上没有预制包也没关系——脚本会打印提示并**自动回退到在线安装**。也可通过环境变量 `DOTNET_OFFLINE_ROOT=/自定义/路径` 指向别处的预制包仓库。

## 安全提示

- 默认监听 `0.0.0.0`，部署在公网前建议开启面板自带的登录/TOTP，或用 `--host 127.0.0.1` 配合反向代理 + HTTPS。
- 修改端口/地址后执行 `sudo systemctl restart maokc` 生效；配置在 `/etc/maokc/maokc.env`。
