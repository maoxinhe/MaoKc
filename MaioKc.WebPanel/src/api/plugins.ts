import { request } from '@/utils/request';
import { getPageNodeId, getNodeTarget } from '@/utils/nodeTarget';
import { parsePluginMultiNodeSupport } from '@/api/model/plugins';
import { PluginListModel } from '@/api/model/plugins';

export async function getPluginList(params?: { categoryId?: number; includeSyncInfo?: boolean }, nodeId = getPageNodeId()){
  const list = await request.get<PluginListModel[]>({
    url: '/api/plugins/list',
    params
  }, { targetNodeId: nodeId });
  return list.map(plugin => ({ ...plugin, supportsMultiNode: parsePluginMultiNodeSupport(plugin.supportsMultiNode),
    icon: plugin.icon?.startsWith('/') ? new URL(plugin.icon, getNodeTarget(nodeId).baseUrl).toString() : plugin.icon }));
}

export async function postPluginAction(id: string, action: string, nodeId = getPageNodeId()) {
  const result = await request.post({ url: '/api/plugins/action', data: { id, action } }, { targetNodeId: nodeId });
  (await import('@/utils/pluginManager')).invalidateNodePlugins(nodeId);
  return result;
}

export async function postUploadLocalPlugin(fileId: string, fileName?: string, nodeId = getPageNodeId()) {
  const result = await request.post({ url: '/api/plugins/upload', data: { fileId, fileName } }, { targetNodeId: nodeId });
  (await import('@/utils/pluginManager')).invalidateNodePlugins(nodeId);
  return result;
}
