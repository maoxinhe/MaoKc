import { MessagePlugin } from 'tdesign-vue-next';

// 同一条提示在短时间内只弹一次：创建实例页会同时挂载多个模式组件，
// 每个组件都去拉在线版本列表，网络异常时会连弹好几条一模一样的警告挡住界面。
const recent = new Map<string, number>();

export function warnOnce(message: string, gap = 5000) {
  const now = Date.now();
  const last = recent.get(message) ?? 0;
  if (now - last < gap) return;
  recent.set(message, now);
  MessagePlugin.warning(message);
}

// 把 axios / fetch 的原始报错翻译成用户能看懂的一句话，细节只进控制台。
export function friendlyNetError(raw: unknown): string {
  const text = String((raw as any)?.message ?? raw ?? '');
  if (/network error|failed to fetch|err_network/i.test(text)) return '网络连不上';
  if (/timeout/i.test(text)) return '请求超时';
  if (/404/.test(text)) return '接口不存在';
  if (/5\d\d/.test(text)) return '服务端异常';
  return text || '未知错误';
}
