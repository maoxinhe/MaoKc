// 云端代理基址：由自有 VPS 的 OpenResty 反代上游只读 API，资源回源仍走上游。
// 打包时可在 .env 中设置 VITE_CLOUD_BASE 覆盖缺省自有域。

const env = (import.meta as any).env ?? {};
const fallback = 'https://app.liminalily.com';
const cloudBase: string = env.VITE_CLOUD_BASE ?? fallback;

// GitHub 公开仓库 raw 静态文件（公告、更新日志），不依赖自有 VPS。
// 打包时可在 .env 中设置 VITE_RAW_BASE 覆盖基址（不含结尾斜杠）。
const rawBase: string =
  env.VITE_RAW_BASE ?? 'https://raw.githubusercontent.com/maoxinhe/MaoKc/dev';

export const CLOUD_BASE = {
  v3: `${cloudBase}/proxy/v3`,
  v4: `${cloudBase}/proxy/v4`,
  file: `${cloudBase}/proxy/file`,
  // 自有 AI 日志分析服务（后续在自有 VPS 部署）；云端 /proxy/ai/ 反代到本地 AI 服务。
  ai: `${cloudBase}/proxy/ai`,
  // 云端静态发布目录（版本清单、公告等自有静态文件）。
  release: `${cloudBase}/releases`,
  // 公开仓库 raw 静态文件基址。
  raw: rawBase,
} as const;
