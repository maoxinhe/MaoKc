import { request } from '@/utils/request';
import { CLOUD_BASE } from './cloud';
import type { UpdateLogDetailModel } from '@/api/mslapi/model/updateLog';

// 云端更新日志不可达或为空时，回落面板内置的静态版本记录，避免展示空日志。
async function fetchLocalLogs(): Promise<UpdateLogDetailModel[]> {
  try {
    const res = await fetch('/changelogs.json', { cache: 'no-store' });
    if (!res.ok) return [];
    const json = await res.json();
    return Array.isArray(json?.data) ? json.data : [];
  } catch {
    return [];
  }
}

export async function getMaioKcUpdateLog(): Promise<UpdateLogDetailModel[]> {
  try {
    const remote = await request.get<UpdateLogDetailModel[]>({
      url: '/query/changelogs?software=MaioKc',
      baseURL: CLOUD_BASE.v3,
    });
    if (Array.isArray(remote) && remote.length > 0) return remote;
  } catch {
    // 云端接口未发布或不可达，走本地静态记录
  }
  return await fetchLocalLogs();
}
