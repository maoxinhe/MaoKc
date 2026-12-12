import defaultLightBg from '@/assets/bg_light_new.jpg';
import defaultDarkBg from '@/assets/bg_night_new.jpg';
import lightSnowCabinBg from '@/assets/backgrounds/bg-light-2.jpg';
import lightSwampBg from '@/assets/backgrounds/bg-light-3.jpg';

export interface BgCandidate {
  /** 持久化到设置项的内置候选标识，形如 builtin:light-1 */
  key: string;
  /** 候选展示名 */
  name: string;
  /** 打包后的静态资源地址 */
  url: string;
}

/** 浅色模式内置背景候选（首项为默认背景） */
export const LIGHT_BG_CANDIDATES: BgCandidate[] = [
  { key: 'builtin:light-1', name: '樱花河畔', url: defaultLightBg },
  { key: 'builtin:light-2', name: '雪林木屋', url: lightSnowCabinBg },
  { key: 'builtin:light-3', name: '暮色沼泽', url: lightSwampBg },
];

/** 深色模式内置背景候选（首项为默认背景） */
export const DARK_BG_CANDIDATES: BgCandidate[] = [
  { key: 'builtin:dark-1', name: '樱花湖亭', url: defaultDarkBg },
];

const findCandidate = (candidates: BgCandidate[], key: string) =>
  candidates.find((candidate) => candidate.key === key);

/**
 * 解析设置项中保存的背景值为可用于 CSS 的地址。
 * - 空值：返回默认背景；
 * - builtin:<key>：命中内置候选，未命中回退默认；
 * - http(s) 地址：原样使用；
 * - 其余：按上传文件名拼接静态资源地址。
 */
export function resolveBackground(
  value: string,
  candidates: BgCandidate[],
  defaultUrl: string,
  baseUrl: string,
): string {
  if (!value) return defaultUrl;
  if (value.startsWith('builtin:')) {
    return findCandidate(candidates, value)?.url ?? defaultUrl;
  }
  if (value.startsWith('http')) return value;
  return `${baseUrl}/api/static/images/${value}`;
}
