// 云端代理基址：由自有 VPS 的 OpenResty 反代上游只读 API，资源回源仍走上游。
// 打包时可在 .env 中设置 VITE_CLOUD_BASE 覆盖缺省自有域。

const env = (import.meta as any).env ?? {};
const fallback = 'https://app.liminalily.com';
const cloudBase: string = env.VITE_CLOUD_BASE ?? fallback;

export const CLOUD_BASE = {
  v3: `${cloudBase}/proxy/v3`,
  v4: `${cloudBase}/proxy/v4`,
  user: `${cloudBase}/proxy/user`,
  file: `${cloudBase}/proxy/file`,
} as const;
