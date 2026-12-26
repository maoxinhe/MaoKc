export enum PluginMultiNodeSupport {
  NoTest = 'no-test', Supported = 'true', Unsupported = 'false',
}

export function parsePluginMultiNodeSupport(value: unknown): PluginMultiNodeSupport {
  if (value === undefined) return PluginMultiNodeSupport.NoTest;
  if (!Object.values(PluginMultiNodeSupport).includes(value as PluginMultiNodeSupport))
    throw new Error('插件多节点支持声明无效');
  return value as PluginMultiNodeSupport;
}

export interface PluginListModel {
  id: string;
  name: string;
  description: string;
  icon: string;
  version: string;
  minSDKVersion: string;
  developer: string;
  authorUrl: string;
  pluginUrl: string;
  entryPath: string;
  status: string;
  supportsMultiNode?: PluginMultiNodeSupport;
  syncInfo?: any;
  hasPublicPages?: boolean;
  isPublicAccessEnabled?: boolean;
  categoryList?: PluginCategoryModel[];
}

export interface PluginCategoryModel {
  id: number;
  name: string;
  sortOrder: number;
  createTime: string;
}
