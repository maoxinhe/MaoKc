import { request } from '@/utils/request';

// 仅查询守护进程版本状态；本地部署不提供在线更新检查与下载。
export async function getDaemonStatusInfo(nodeId?: string, nodeUrl?: string) {
  return request.get<any>({
    url: '/api/status',
    baseURL: nodeUrl || undefined,
    headers: nodeId && nodeId !== 'local' ? { 'x-node-id': nodeId } : {}
  }, { targetNodeId: nodeId || 'local' });
}
