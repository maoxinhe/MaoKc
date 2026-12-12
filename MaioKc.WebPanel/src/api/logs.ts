import { request } from '@/utils/request';

// 导出本地守护进程日志压缩包（本地部署不做联网日志上报，仅提供本地日志下载）。
export function exportLogsZip() {
  return request.get<Blob>({
    url: '/api/logs/export',
    responseType: 'blob',
  });
}
