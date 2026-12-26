// 云端 API 基址：直连上游只读 API（api.mslmc.cn），不再经过自有反代。
// 上游对资源列表 / 版本查询接口返回 Access-Control-Allow-Origin: *，浏览器可直连。
// 打包时可在 .env 中设置 VITE_CLOUD_BASE / VITE_FILE_BASE / VITE_AI_BASE 覆盖缺省值。

const env = (import.meta as any).env ?? {};
const cloudBase: string = (env.VITE_CLOUD_BASE ?? 'https://api.mslmc.cn').replace(/\/+$/, '');
const fileBase: string = (env.VITE_FILE_BASE ?? 'https://file.mslmc.cn').replace(/\/+$/, '');
// AI 日志分析为独立服务，未配置时指向同一网关，功能不可用时由页面自行降级提示。
const aiBase: string = (env.VITE_AI_BASE ?? cloudBase).replace(/\/+$/, '');

// GitHub 公开仓库 raw 静态文件（公告、更新日志），不依赖自有 VPS。
// 打包时可在 .env 中设置 VITE_RAW_BASE 覆盖基址（不含结尾斜杠）。
const rawBase: string =
  env.VITE_RAW_BASE ?? 'https://raw.githubusercontent.com/maoxinhe/MaoKc/dev';

export const CLOUD_BASE = {
  v3: `${cloudBase}/v3`,
  v4: `${cloudBase}/v4`,
  file: fileBase,
  ai: aiBase,
  // 云端静态发布目录（版本清单、公告等自有静态文件）。
  release: `${cloudBase}/releases`,
  // 公开仓库 raw 静态文件基址。
  raw: rawBase,
} as const;
