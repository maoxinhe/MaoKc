#!/usr/bin/env bash
# =============================================================================
# MaioKc Linux 一键安装 / 管理脚本
# -----------------------------------------------------------------------------
# 目标：把「下载两个 tar.gz -> 手动解压 -> chmod -> 装 .NET -> 配 systemd」这一
#       整套流程压缩成一条命令。服务器常驻场景只需 Daemon，不需要 Desktop 壳。
#
# 一条命令安装（国内首选，CNB 源，脚本 + .NET + Daemon + 服务全部搞定）：
#   curl -fsSL https://cnb.cool/maio.ke/panel/-/git/raw/dev/scripts/install.sh | sudo bash -s -- --mirror cnb
#
# 海外 / GitHub 源：
#   curl -fsSL https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/install.sh | sudo bash
#
# 其他用法：
#   sudo bash install.sh                    # 安装（默认 latest 版本，端口 3888）
#   sudo bash install.sh --port 9000        # 指定端口
#   sudo bash install.sh --mirror cnb --port 9000
#   sudo bash install.sh --version v1.8.17  # 指定版本
#   sudo bash install.sh update             # 升级（保留 DaemonData）
#   sudo bash install.sh uninstall          # 卸载（默认保留数据）
#   sudo bash install.sh status|logs|start|stop|restart
#
# 也可先 curl 下来再执行：
#   curl -fsSL https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/install.sh -o install.sh
#   sudo bash install.sh
#
# 高级：国内网络可用 --asset-url 直接指定完整下载地址，绕过 GitHub API。
# =============================================================================
set -euo pipefail

# ----------------------------- 基础工具 -------------------------------------
if [[ -t 1 ]]; then
  C_RST=$'\033[0m'; C_RED=$'\033[31m'; C_GRN=$'\033[32m'
  C_YEL=$'\033[33m'; C_BLU=$'\033[36m'; C_BLD=$'\033[1m'
else
  C_RST=''; C_RED=''; C_GRN=''; C_YEL=''; C_BLU=''; C_BLD=''
fi

info()  { printf '%s[INFO]%s %s\n'  "$C_BLU"  "$C_RST" "$*"; }
ok()    { printf '%s[ OK ]%s %s\n'  "$C_GRN"  "$C_RST" "$*"; }
warn()  { printf '%s[WARN]%s %s\n'  "$C_YEL"  "$C_RST" "$*" >&2; }
die()   { printf '%s[FAIL]%s %s\n'  "$C_RED"  "$C_RST" "$*" >&2; exit 1; }
step()  { printf '\n%s==>%s %s\n' "$C_BLD" "$C_RST" "$*"; }

need_cmd() { command -v "$1" >/dev/null 2>&1; }

# ----------------------------- 默认配置 -------------------------------------
REPO="maoxinhe/MaoKc"
SERVICE="maokc"
INSTALL_DIR="/opt/maokc"
BIN_NAME="MaioKc-Daemon"
ENV_FILE="/etc/${SERVICE}/${SERVICE}.env"
UNIT_FILE="/etc/systemd/system/${SERVICE}.service"
RUN_USER="${SERVICE}"
DOTNET_DIR="/usr/share/dotnet"
GITHUB_API="https://api.github.com/repos/${REPO}/releases/latest"
GITHUB_DL="https://github.com/${REPO}/releases/download"
DOTNET_INSTALL_URL="https://dot.net/v1/dotnet-install.sh"

# CNB 国内镜像（maio.ke/panel，公开仓库；release 下载走 api 域名，raw 走 cnb 域名）
CNB_REPO="maio.ke/panel"
# 注意：release 下载必须用 cnb.cool 域名（匿名 GET 可用）；api.cnb.cool 域名匿名会 401
CNB_RELEASE_DL="https://cnb.cool/${CNB_REPO}/-/releases/download"
CNB_RAW_BASE="https://cnb.cool/${CNB_REPO}/-/git/raw/dev/scripts"
MIRROR="${MIRROR:-cnb}"           # cnb（默认，国内镜像 maio.ke/panel）| github
CNB_VERSION_FILE="https://cnb.cool/${CNB_REPO}/-/git/raw/dev/Version.props"

# 脚本所在目录（用于定位随脚本分发的离线 .NET 运行时包）
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DOTNET_OFFLINE_ROOT="${DOTNET_OFFLINE_ROOT:-${SCRIPT_DIR}/dotnet}"  # 预制包根目录
DOTNET_CHANNEL="10.0"
DOTNET_RUNTIME_VER="10.0.16"   # 预制包版本，联网回退时优先尝试此补丁版

# 仓库 raw 基址：curl|bash 单文件安装时，本地无预制包则从这里按 RID 拉取
DOTNET_RAW_BASE="${DOTNET_RAW_BASE:-https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/dotnet}"
if [[ "$MIRROR" == "cnb" ]]; then
  DOTNET_RAW_BASE="${CNB_RAW_BASE}/dotnet"
fi
# 官方 sha512（仅 x64；用于校验自动下载的预制包，防止损坏/篡改）
declare -A DOTNET_SHA512=(
  [linux-x64]="83b3fb5c730d118e3dfc23b3ec3bc52b3340bf793a73ed16c1e4d15fc8baf85ebe4b4d52f5ca2dc542dda67a55c060bc8911204ba2f3217d4b644b966cf1aa72"
)

VERSION=""            # 为空则取 latest
PORT="3888"
HOST_ADDR="0.0.0.0"
ASSET_URL=""          # 高级：直接指定资产 URL
ASSUME_YES=0
PURGE_DATA=0
SKIP_DOTNET=0

# ----------------------------- root 检测 ------------------------------------
is_root() { [[ "${EUID:-$(id -u)}" -eq 0 ]]; }

require_root() {
  is_root || die "此操作需要 root 权限，请用 sudo 执行。"
}

# ----------------------------- 架构探测 -------------------------------------
detect_rid() {
  local machine arch libc
  machine="$(uname -m)"
  case "$machine" in
    x86_64|amd64)  arch="x64" ;;
    aarch64|arm64) arch="arm64" ;;
    *) die "不支持的 CPU 架构: $machine（仅支持 x86_64 / aarch64）" ;;
  esac

  # musl 判断：ldd 输出含 musl，或 Alpine / 存在 musl 动态链接器
  libc="gnu"
  if { command -v ldd >/dev/null 2>&1 && ldd --version 2>&1 | grep -qi musl; } \
     || [[ -f /etc/alpine-release ]] \
     || ls /lib/ld-musl-*.so.1 >/dev/null 2>&1; then
    libc="musl"
  fi

  if [[ "$libc" == "musl" ]]; then
    RID="linux-musl-${arch}"
  else
    RID="linux-${arch}"
  fi
  info "探测到平台: ${RID}"
}

# ----------------------------- 版本 / 地址 ----------------------------------
resolve_version() {
  if [[ -n "$VERSION" ]]; then
    info "使用指定版本: ${VERSION}"
    return
  fi
  need_cmd curl || die "缺少 curl，请先安装 curl 或使用 --asset-url。"
  local tag
  if [[ "$MIRROR" == "cnb" ]]; then
    # 从 CNB 镜像的 Version.props 读版本基线（DaemonBaseVersion），拼成 vX.Y.Z
    local base
    base="$(curl -fsSL --retry 2 "$CNB_VERSION_FILE" 2>/dev/null \
            | grep -o '<DaemonBaseVersion>[^<]*' | head -n1 | sed 's/.*>//' || true)"
    [[ -n "$base" ]] || die "无法从 CNB 镜像读取版本号，请用 --version 指定（如 v1.8.4）。"
    tag="v${base}"
  else
    tag="$(curl -fsSL --retry 2 "$GITHUB_API" 2>/dev/null \
          | grep -o '"tag_name"[[:space:]]*:[[:space:]]*"[^"]*"' | head -n1 \
          | cut -d'"' -f4 || true)"
    [[ -n "$tag" ]] || die "无法获取最新版本号（GitHub API 可能被限流）。请用 --version 指定、--mirror cnb，或用 --asset-url 直接给出下载地址。"
  fi
  VERSION="$tag"
  ok "最新版本: ${VERSION}"
}

build_asset_url() {
  if [[ -n "$ASSET_URL" ]]; then
    info "使用自定义下载地址"
    return
  fi
  local pkg="MaioKc-Daemon_${VERSION}_${RID}.tar.gz"
  if [[ "$MIRROR" == "cnb" ]]; then
    ASSET_URL="${CNB_RELEASE_DL}/${VERSION}/${pkg}"
  else
    ASSET_URL="${GITHUB_DL}/${VERSION}/${pkg}"
  fi
}

# ----------------------------- .NET 运行时 ----------------------------------
# 同时检查 PATH 中的 dotnet 与我们安装到 $DOTNET_DIR 的副本，避免软链失败时误判
has_dotnet10() {
  if need_cmd dotnet && dotnet --list-runtimes 2>/dev/null | grep -q 'Microsoft.AspNetCore.App 10\.'; then
    return 0
  fi
  if [[ -x "${DOTNET_DIR}/dotnet" ]] \
     && "${DOTNET_DIR}/dotnet" --list-runtimes 2>/dev/null | grep -q 'Microsoft.AspNetCore.App 10\.'; then
    return 0
  fi
  return 1
}

ensure_dotnet() {
  if [[ "$SKIP_DOTNET" -eq 1 ]]; then
    warn "已跳过 .NET 运行时检查（--skip-dotnet）"
    return
  fi
  if has_dotnet10; then
    ok ".NET 10 ASP.NET Core Runtime 已就绪"
    return
  fi
  step "安装 .NET 10 ASP.NET Core Runtime"
  require_root
  need_cmd tar || die "安装 .NET 需要 tar。"

  # 1) 优先使用随脚本预制的离线运行时包（无需联网）
  #    目录约定: <脚本目录>/dotnet/<RID>/aspnetcore-runtime-<版本>-<RID>.tar.gz
  local offline_pkg=""
  if [[ -d "$DOTNET_OFFLINE_ROOT/$RID" ]]; then
    # 优先取与 DOTNET_RUNTIME_VER 一致的版本，否则取该架构目录下任意匹配包
    offline_pkg="${DOTNET_OFFLINE_ROOT}/${RID}/aspnetcore-runtime-${DOTNET_RUNTIME_VER}-${RID}.tar.gz"
    if [[ ! -f "$offline_pkg" ]]; then
      offline_pkg="$(find "${DOTNET_OFFLINE_ROOT}/${RID}" -maxdepth 1 -name "aspnetcore-runtime-*-${RID}.tar.gz" 2>/dev/null | sort -V | tail -n1 || true)"
    fi
  fi

  if [[ -n "$offline_pkg" && -f "$offline_pkg" ]]; then
    info "使用预制离线包: ${offline_pkg}"
    install_dotnet_pkg "$offline_pkg" "离线预制包"
    return
  fi

  # 2) 本地无预制包（典型场景：curl|bash 单文件安装），从仓库 raw 自动拉取预制包
  #    仍是同一个预制包，带官方 sha512 校验（若有），而非走微软在线安装器
  local pkg_name="aspnetcore-runtime-${DOTNET_RUNTIME_VER}-${RID}.tar.gz"
  local raw_url="${DOTNET_RAW_BASE}/${RID}/${pkg_name}"
  local fetched
  fetched="$(mktemp)"
  info "本地无预制包，从仓库拉取: ${raw_url}"
  if need_cmd curl && curl -fsSL --retry 3 --connect-timeout 15 "$raw_url" -o "$fetched"; then
    if [[ -n "${DOTNET_SHA512[$RID]:-}" ]]; then
      local actual
      actual="$(sha512sum "$fetched" | awk '{print $1}')"
      if [[ "$actual" != "${DOTNET_SHA512[$RID]}" ]]; then
        rm -f "$fetched"
        die "预制包 sha512 校验失败，已放弃安装（文件可能被篡改或损坏）。"
      fi
      ok "预制包 sha512 校验通过"
    fi
    if tar -tzf "$fetched" >/dev/null 2>&1; then
      install_dotnet_pkg "$fetched" "仓库拉取的预制包"
      rm -f "$fetched"
      return
    fi
    warn "拉取到的预制包损坏，回退在线安装。"
  else
    warn "无法从仓库拉取预制包（网络问题或该架构未预制），回退在线安装。"
  fi
  rm -f "$fetched"

  # 3) 兜底：在线安装（需要联网，依赖微软源）
  warn "回退在线安装需要访问微软 dot.net，国内网络可能较慢。"
  need_cmd curl || die "安装 .NET 需要 curl。"
  local tmp
  tmp="$(mktemp)"
  curl -fsSL --retry 3 "$DOTNET_INSTALL_URL" -o "$tmp" || die "下载 dotnet-install.sh 失败。"
  bash "$tmp" --channel "$DOTNET_CHANNEL" --runtime aspnetcore --version "$DOTNET_RUNTIME_VER" \
      --install-dir "$DOTNET_DIR" --no-path \
    || die ".NET 运行时安装失败，请手动安装 .NET 10 ASP.NET Core Runtime 后重试。"
  rm -f "$tmp"
  has_dotnet10 || die ".NET 安装后仍未检测到 ASP.NET Core 10，请检查环境变量。"
  ln -sf "${DOTNET_DIR}/dotnet" /usr/bin/dotnet
  ok ".NET 10 ASP.NET Core Runtime 安装完成（在线）"
}

# 解压预制包到 $DOTNET_DIR 并校验结果（供离线/拉取两条路径复用）
install_dotnet_pkg() {
  local pkg="$1" label="$2"
  mkdir -p "$DOTNET_DIR"
  tar -xzf "$pkg" -C "$DOTNET_DIR" || die "运行时包解压失败: ${pkg}"
  ln -sf "${DOTNET_DIR}/dotnet" /usr/bin/dotnet
  has_dotnet10 || die "安装后仍未检测到 ASP.NET Core 10，包可能不匹配当前架构（需要 ${RID}）。"
  ok ".NET 10 ASP.NET Core Runtime 安装完成（${label}）"
}

# ----------------------------- 系统用户 -------------------------------------
ensure_user() {
  if id -u "$RUN_USER" >/dev/null 2>&1; then
    ok "系统用户 ${RUN_USER} 已存在"
  else
    useradd --system --no-create-home --home-dir "$INSTALL_DIR" \
            --shell /usr/sbin/nologin "$RUN_USER"
    ok "已创建系统用户 ${RUN_USER}"
  fi
}

# ----------------------------- systemd 单元 ---------------------------------
systemd_available() {
  need_cmd systemctl && [[ -d /etc/systemd/system ]]
}

write_unit_and_env() {
  step "写入 systemd 服务与环境配置"
  systemd_available || die "未检测到 systemd，本脚本的服务器常驻模式需要 systemd。"

  mkdir -p "$(dirname "$ENV_FILE")"
  cat > "$ENV_FILE" <<EOF
# MaioKc 运行参数（修改后执行: systemctl restart ${SERVICE}）
MAIOKC_HOST=${HOST_ADDR}
MAIOKC_PORT=${PORT}
EOF

  cat > "$UNIT_FILE" <<EOF
[Unit]
Description=MaioKc Daemon - server management panel
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=${RUN_USER}
Group=${RUN_USER}
WorkingDirectory=${INSTALL_DIR}
EnvironmentFile=${ENV_FILE}
ExecStart=${INSTALL_DIR}/${BIN_NAME} --host \${MAIOKC_HOST} --port \${MAIOKC_PORT} --nobrowser true
Restart=on-failure
RestartSec=5
LimitNOFILE=65536
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
  ok "服务单元已写入: ${UNIT_FILE}"
}

# ----------------------------- 下载 / 解压 ----------------------------------
fetch_and_install() {
  step "下载 Daemon 安装包"
  need_cmd curl || die "缺少 curl。"
  need_cmd tar   || die "缺少 tar。"

  local tmpdir pkg
  tmpdir="$(mktemp -d)"
  pkg="${tmpdir}/MaioKc-Daemon.tar.gz"

  info "下载地址: ${ASSET_URL}"
  curl -fSL --retry 3 --connect-timeout 15 "$ASSET_URL" -o "$pkg" \
    || die "下载失败。可检查版本/架构是否正确，或用 --asset-url 指定国内镜像地址。"

  # 完整性自检：至少能被 tar 列出内容
  tar -tzf "$pkg" >/dev/null 2>&1 || die "压缩包损坏或格式不正确: ${pkg}"

  step "安装到 ${INSTALL_DIR}"
  mkdir -p "$INSTALL_DIR"
  # 解压（覆盖二进制，不动 DaemonData）
  tar -xzf "$pkg" -C "$INSTALL_DIR"
  chmod +x "${INSTALL_DIR}/${BIN_NAME}"
  chown -R "${RUN_USER}:${RUN_USER}" "$INSTALL_DIR"
  rm -rf "$tmpdir"
  ok "二进制已就位: ${INSTALL_DIR}/${BIN_NAME}"
}

# ----------------------------- 首次启动提示 ---------------------------------
post_start_info() {
  local cred="${INSTALL_DIR}/DaemonData/默认账户信息.txt"
  step "启动状态"
  systemctl status "$SERVICE" --no-pager -l || true
  echo
  ok "面板地址: http://${HOST_ADDR}:${PORT}"
  if [[ -f "$cred" ]]; then
    warn "首次启动已生成随机管理员密码，请查看并尽快修改:"
    warn "  ${cred}"
    warn "  sudo cat '${cred}'"
  else
    info "若首次启动，管理员凭据会在数秒后写入 ${cred}"
  fi
  info "查看日志: sudo journalctl -u ${SERVICE} -f"
}

# ----------------------------- 子命令 ---------------------------------------
cmd_install() {
  require_root
  step "开始安装 MaioKc Daemon"

  if systemctl is-active --quiet "$SERVICE" 2>/dev/null && [[ "$ASSUME_YES" -eq 0 ]]; then
    warn "检测到 ${SERVICE} 服务正在运行。"
    warn "若只是想升级，请使用: sudo bash $0 update"
    warn "确认重新安装请加 --yes。"
    exit 0
  fi

  detect_rid
  resolve_version
  build_asset_url
  ensure_dotnet
  ensure_user
  fetch_and_install
  write_unit_and_env

  step "启用并启动服务"
  systemctl enable "$SERVICE" >/dev/null
  systemctl restart "$SERVICE"
  sleep 2
  post_start_info
}

cmd_update() {
  require_root
  step "升级 MaioKc Daemon（保留 DaemonData）"

  [[ -f "${INSTALL_DIR}/${BIN_NAME}" ]] || die "未检测到已安装的 MaioKc，请先执行安装。"

  # 备份旧二进制，失败可回滚
  local backup="${INSTALL_DIR}/${BIN_NAME}.bak"
  cp -f "${INSTALL_DIR}/${BIN_NAME}" "$backup"

  detect_rid
  resolve_version
  build_asset_url

  local tmpdir pkg
  tmpdir="$(mktemp -d)"
  pkg="${tmpdir}/MaioKc-Daemon.tar.gz"
  curl -fSL --retry 3 --connect-timeout 15 "$ASSET_URL" -o "$pkg" \
    || { rm -rf "$tmpdir"; die "下载失败，已保留原程序。"; }
  tar -tzf "$pkg" >/dev/null 2>&1 \
    || { rm -rf "$tmpdir"; die "压缩包损坏，已保留原程序。"; }

  systemctl stop "$SERVICE" 2>/dev/null || true
  tar -xzf "$pkg" -C "$INSTALL_DIR"
  chmod +x "${INSTALL_DIR}/${BIN_NAME}"
  chown "${RUN_USER}:${RUN_USER}" "${INSTALL_DIR}/${BIN_NAME}"
  rm -rf "$tmpdir"

  if systemctl start "$SERVICE" && systemctl is-active --quiet "$SERVICE"; then
    rm -f "$backup"
    ok "升级完成，数据目录已保留: ${INSTALL_DIR}/DaemonData"
    info "当前版本: ${VERSION}"
  else
    warn "新版本启动失败，正在回滚到旧二进制…"
    cp -f "$backup" "${INSTALL_DIR}/${BIN_NAME}"
    systemctl start "$SERVICE" || true
    die "升级失败并已回滚，请查看日志: sudo journalctl -u ${SERVICE} -n 50"
  fi
}

cmd_uninstall() {
  require_root
  step "卸载 MaioKc Daemon"

  systemctl stop "$SERVICE" 2>/dev/null || true
  systemctl disable "$SERVICE" >/dev/null 2>&1 || true
  rm -f "$UNIT_FILE"
  systemctl daemon-reload
  rm -f "$ENV_FILE"
  rm -f "${INSTALL_DIR}/${BIN_NAME}" "${INSTALL_DIR}/${BIN_NAME}.bak"
  ok "服务与程序已移除"

  if [[ "$PURGE_DATA" -eq 1 ]]; then
    warn "将删除数据目录 ${INSTALL_DIR}/DaemonData（含实例、用户、密钥！）"
    rm -rf "${INSTALL_DIR}/DaemonData"
    rmdir "$INSTALL_DIR" 2>/dev/null || true
    ok "数据目录已删除"
  else
    warn "数据目录已保留: ${INSTALL_DIR}/DaemonData"
    warn "彻底清除请执行: sudo bash $0 uninstall --purge-data"
  fi
}

cmd_status() { systemctl status "$SERVICE" --no-pager -l || true; }
cmd_logs()   { journalctl -u "$SERVICE" -f "${EXTRA_ARGS[@]}"; }
cmd_start()  { require_root; systemctl start "$SERVICE"; ok "已启动"; }
cmd_stop()   { require_root; systemctl stop "$SERVICE"; ok "已停止"; }
cmd_restart(){ require_root; systemctl restart "$SERVICE"; ok "已重启"; }

cmd_help() {
  cat <<'EOF'
MaioKc Linux 一键安装 / 管理脚本

用法:
  sudo bash install.sh [命令] [选项]

命令:
  install      安装（默认命令）
  update       升级到指定/最新版本，保留 DaemonData
  uninstall    卸载（默认保留数据）
  status       查看服务状态
  logs         实时查看日志（可追加 -n 100 等 journalctl 参数）
  start        启动服务
  stop         停止服务
  restart      重启服务
  help         显示本帮助

选项:
  --mirror MIRROR    源：github（默认）| cnb（国内镜像 maio.ke/panel，需仓库公开）
  --version TAG      指定版本，如 v1.8.4（默认取 latest）
  --port N           监听端口（默认 3888）
  --host ADDR        监听地址（默认 0.0.0.0；仅本机可设 127.0.0.1）
  --asset-url URL    直接指定安装包下载地址（绕过版本解析，适合本地/自定义镜像）
  --dir PATH         安装目录（默认 /opt/maokc）
  --yes              安装时忽略「服务已运行」提示，强制重装
  --purge-data       卸载时一并删除 DaemonData（危险！默认保留）
  --skip-dotnet      跳过 .NET 10 运行时检测/安装

示例:
  # 一条命令安装（推荐）
  curl -fsSL https://raw.githubusercontent.com/maoxinhe/MaoKc/dev/scripts/install.sh | sudo bash
  sudo bash install.sh --port 9000 --host 127.0.0.1
  sudo bash install.sh --version v1.8.4
  sudo bash install.sh --asset-url https://mirror.example/MaioKc-Daemon_v1.8.4_linux-x64.tar.gz
  sudo bash install.sh logs -n 200
EOF
}

# ----------------------------- 参数解析 -------------------------------------
COMMAND=""
EXTRA_ARGS=()

parse_args() {
  # 第一个非选项参数作为命令
  while [[ $# -gt 0 ]]; do
    case "$1" in
      install|update|uninstall|status|logs|start|stop|restart|help|-h|--help)
        if [[ -z "$COMMAND" ]]; then COMMAND="$1"; shift; continue; fi
        EXTRA_ARGS+=("$1"); shift ;;
      --mirror)    MIRROR="${2:?--mirror 需要一个值 (github|cnb)}"; shift 2 ;;
      --version)   VERSION="${2:?--version 需要一个值}"; shift 2 ;;
      --port)      PORT="${2:?--port 需要一个值}"; shift 2 ;;
      --host)      HOST_ADDR="${2:?--host 需要一个值}"; shift 2 ;;
      --asset-url) ASSET_URL="${2:?--asset-url 需要一个值}"; shift 2 ;;
      --dir)       INSTALL_DIR="${2:?--dir 需要一个值}"; shift 2 ;;
      --yes)       ASSUME_YES=1; shift ;;
      --purge-data) PURGE_DATA=1; shift ;;
      --skip-dotnet) SKIP_DOTNET=1; shift ;;
      *) EXTRA_ARGS+=("$1"); shift ;;
    esac
  done
  # --dir 改变后同步派生路径
  UNIT_FILE="/etc/systemd/system/${SERVICE}.service"
  # --mirror 改变后同步 .NET 预制包 raw 基址（命令行传参在加载后才生效）
  if [[ "$MIRROR" == "cnb" ]]; then
    DOTNET_RAW_BASE="${CNB_RAW_BASE}/dotnet"
  else
    DOTNET_RAW_BASE="https://raw.githubusercontent.com/${REPO}/dev/scripts/dotnet"
  fi
}

main() {
  parse_args "$@"
  [[ -z "$COMMAND" ]] && COMMAND="install"

  case "$COMMAND" in
    -h|--help|help) cmd_help ;;
    install)    cmd_install ;;
    update)     cmd_update ;;
    uninstall)  cmd_uninstall ;;
    status)     cmd_status ;;
    logs)       cmd_logs ;;
    start)      cmd_start ;;
    stop)       cmd_stop ;;
    restart)    cmd_restart ;;
    *) die "未知命令: ${COMMAND}（用 help 查看用法）" ;;
  esac
}

main "$@"
