import { request } from '@/utils/request';

// 导出本地守护进程日志压缩包（本地部署不做自动联网上报，仅提供本地日志下载）。
export function exportLogsZip() {
  return request.get<Blob>({
    url: '/api/logs/export',
    responseType: 'blob',
  });
}

export interface LogShareFile {
  name: string;
  content: string;
}

export interface LogShareMeta {
  key: string;
  value: string;
  label?: string;
}

export interface LogShareResult {
  id: string;
  url: string;
  raw: string;
  filesUrl: string;
  token: string;
  fileCount: number;
  deduplicated: boolean;
  platform: string;
}

export interface LogSharePayload {
  files?: LogShareFile[];
  content?: string;
  source?: string;
  metadata?: LogShareMeta[];
}

// 上传日志到猫慧云 Log 平台，返回公开分享地址与删除令牌（令牌只在本次响应返回）。
// 不传 files / content 时，后端会把本地守护进程日志打包上传。
export function shareLogs(payload: LogSharePayload = {}) {
  return request.post<LogShareResult>({
    url: '/api/logs/share',
    data: payload,
  });
}
