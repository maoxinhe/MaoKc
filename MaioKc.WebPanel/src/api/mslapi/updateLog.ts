import { CLOUD_BASE } from './cloud';
import type { UpdateLogDetailModel } from '@/api/mslapi/model/updateLog';

// 解析公开仓库或本地静态 changelogs.json 的 data 段。
function parseLogs(json: any): UpdateLogDetailModel[] {
  return Array.isArray(json?.data) ? json.data : [];
}

// 公开仓库 raw 静态更新日志（不依赖自有 VPS）。
async function fetchRawLogs(): Promise<UpdateLogDetailModel[]> {
  try {
    const res = await fetch(
      `${CLOUD_BASE.raw}/MaioKc.WebPanel/public/changelogs.json`,
      { cache: 'no-store' },
    );
    if (!res.ok) return [];
    return parseLogs(await res.json());
  } catch {
    return [];
  }
}

// 云端更新日志不可达或为空时，回落面板内置的静态版本记录，避免展示空日志。
async function fetchLocalLogs(): Promise<UpdateLogDetailModel[]> {
  try {
    const res = await fetch('/changelogs.json', { cache: 'no-store' });
    if (!res.ok) return [];
    return parseLogs(await res.json());
  } catch {
    return [];
  }
}

export async function getMaioKcUpdateLog(): Promise<UpdateLogDetailModel[]> {
  const raw = await fetchRawLogs();
  if (raw.length > 0) return raw;
  return await fetchLocalLogs();
}
