import { request } from '@/utils/request';

export interface LinkNodePayload {
  nodeUrl: string;
  nodeName: string;
  linkKey: string;
  pairingId: string;
  nodeLogo?: string;
  masterUrl?: string;
  nodeTags?: string;
  /** 注册中心模式：子节点地址（IP:端口） */
  slaveNodeId?: string;
  /** 注册中心模式：子节点 64 位密钥 */
  secret?: string;
}

export function linkSlaveNode(data: LinkNodePayload) {
  return request.post({
    url: '/api/node/link',
    data
  });
}

export function getSlaveNodes() {
  return request.get({
    url: '/api/node/list'
  });
}

export function getPublicSlaveNode(nodeId: string) {
  return request.get<any>({
    url: '/api/node/public-target',
    params: { nodeId }
  }, { requestToSlaveNode: false, withToken: false });
}

export function unlinkSlaveNode(id: string, force = false) {
  return request.post({
    url: `/api/node/delete/${id}${force ? '?force=true' : ''}`
  });
}

export function postEditSlaveNode(id: string, data: Partial<LinkNodePayload>) {
  return request.post({
    url: `/api/node/update/${id}`,
    data
  });
}

/** 本节点身份（节点地址 IP:端口 / 64 位密钥 / 注册中心配置）。 */
export interface NodeIdentity {
  nodeId: string;
  secret: string;
  registryEnabled: boolean;
  registryBaseUrl: string;
  publicEndpoint: string;
  meta?: Record<string, string>;
}

export function getNodeIdentity() {
  return request.get<NodeIdentity>({ url: '/api/node/identity' });
}

export function resetNodeSecret() {
  return request.post<{ nodeId: string, secret: string }>({ url: '/api/node/identity/reset-secret' });
}

export interface NodeSyncSelection {
  targetNodeIds: string[];
  settingKeys: string[];
  pluginIds: string[];
  includePluginConfig: boolean;
  sourceRevision?: string;
  targetRevisions?: Record<string, string>;
}
export function previewNodeSync(data: NodeSyncSelection) {
  return request.post<any>({ url: '/api/node/sync/preview', data, timeout: 120000 }, { targetNodeId: 'local', requestToSlaveNode: false });
}
export function startNodeSync(data: NodeSyncSelection) {
  return request.post<{ taskId: string }>({ url: '/api/node/sync', data, timeout: 120000 }, { targetNodeId: 'local', requestToSlaveNode: false });
}
