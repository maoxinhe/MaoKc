import { request } from '@/utils/request';

// 守护进程版本状态；本地部署不提供在线更新检查与下载。
export async function getDaemonStatusInfo(nodeId?: string, nodeUrl?: string) {
  return request.get<any>({
    url: '/api/status',
    baseURL: nodeUrl || undefined,
    headers: nodeId && nodeId !== 'local' ? { 'x-node-id': nodeId } : {}
  }, { targetNodeId: nodeId || 'local' });
}

// 自更新清单比对结果
export interface UpdateInfoModel {
  needUpdate: boolean;
  currentVersion: string;
  latestVersion: string;
  status: string;
  environment: string;
  log?: string | null;
  publishedAt?: string | null;
}

// 查询云端清单，判断是否有新版本
export async function getUpdateInfo() {
  return await request.get<UpdateInfoModel>({
    url: '/api/update/info',
    params: { t: Date.now() }
  });
}

// 触发在线自更新：下载 → 校验 → 替换二进制 → 自动重启
export async function applyUpdate() {
  return await request.post<{
    currentVersion: string;
    latestVersion: string;
    updated: boolean;
    platform?: string;
  }>({
    url: '/api/update',
    params: { autoRestart: true }
  });
}
