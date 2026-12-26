<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed, watch } from 'vue';
import NodeSyncDialog from './components/NodeSyncDialog.vue';
const showSyncDialog = ref(false);
import { linkSlaveNode, unlinkSlaveNode, postEditSlaveNode, getNodeIdentity, resetNodeSecret } from '@/api/node';
import { MessagePlugin, DialogPlugin } from 'tdesign-vue-next';
import {
  AddIcon,
  RefreshIcon,
  EditIcon,
  InfoCircleIcon,
  DeleteIcon,
  ServerIcon,
  ChevronDownIcon,
} from 'tdesign-icons-vue-next';
import { useUserStore, useNodeStore } from '@/store';
import * as signalR from '@microsoft/signalr';
import { request } from '@/utils/request';
import defaultNodeLogo from '@/assets/logo.png';

const userStore = useUserStore();
const nodeStore = useNodeStore();

const nodes = computed(() => nodeStore.slaveNodes);
const loading = computed(() => nodeStore.loading);

const linkVisible = ref(false);
const isEdit = ref(false);
const editingId = ref('');
const linkForm = ref({
  nodeName: '',
  nodeUrl: '',
  nodeLogo: defaultNodeLogo,
  masterUrl: '',
  linkKey: '',
  pairingId: '',
  nodeTags: '',
  slaveNodeId: '',
  secret: '',
});

const tagsArray = ref<string[]>([]);
const showAdvanced = ref(false);

// 本节点设备身份
const identity = ref<{ nodeId: string; secret: string; registryEnabled: boolean; registryBaseUrl: string; publicEndpoint: string } | null>(null);

const connection = ref<signalR.HubConnection | null>(null);
const slavesStats = ref<Record<string, any>>({});
const isSignalRConnected = ref(false);
const hasReceivedFirstPayload = ref(false);

import { getDaemonStatusInfo } from '@/api/update';
const masterVersion = ref('');
const nodeVersions = ref<Record<string, string>>({});

const formatVersion = (ver: string) => {
  if (!ver) return '';
  const match = ver.match(/^([0-9]+(?:\.[0-9]+){1,2})/);
  if (match) {
    return `v${match[1]}`;
  }
  return `v${ver}`;
};

const fetchVersions = async () => {
  try {
    const masterInfo = await getDaemonStatusInfo('local');
    if (masterInfo?.version) {
      masterVersion.value = formatVersion(masterInfo.version);
    }
  } catch (e) {
    console.error('获取主节点版本失败', e);
  }

  nodes.value.forEach(async (node) => {
    try {
      const nodeInfo = await getDaemonStatusInfo(node.nodeId, node.nodeUrl);
      if (nodeInfo?.version) {
        nodeVersions.value[node.nodeId] = formatVersion(nodeInfo.version);
      } else {
        nodeVersions.value[node.nodeId] = '';
      }
    } catch (e) {
      console.error(`获取子节点 ${node.nodeId} 版本失败`, e);
      nodeVersions.value[node.nodeId] = '';
    }
  });
};

watch(slavesStats, (newStats) => {
  nodes.value.forEach(async (node) => {
    if (newStats[node.nodeId] && !nodeVersions.value[node.nodeId]) {
      try {
        const nodeInfo = await getDaemonStatusInfo(node.nodeId, node.nodeUrl);
        if (nodeInfo?.version) {
          nodeVersions.value[node.nodeId] = formatVersion(nodeInfo.version);
        }
      } catch { /* empty */ }
    }
  });
}, { deep: true });

const fetchNodes = async (force = false) => {
  await nodeStore.fetchNodes(force);
  fetchVersions();
  const monitor = connection.value;
  if (force && monitor) {
    try {
      if (monitor.state === signalR.HubConnectionState.Disconnected) await monitor.start();
      if (monitor.state === signalR.HubConnectionState.Connected) {
        await monitor.invoke('JoinMonitor');
        isSignalRConnected.value = true;
      }
    } catch (error) {
      console.error('刷新监控订阅失败:', error);
    }
  }
};

const fetchIdentity = async () => {
  try {
    identity.value = await getNodeIdentity();
  } catch {
    identity.value = null;
  }
};

const copyText = async (text: string) => {
  try {
    await navigator.clipboard.writeText(text);
    MessagePlugin.success('已复制到剪贴板');
  } catch {
    MessagePlugin.warning('复制失败，请手动选择复制');
  }
};

const handleResetSecret = async () => {
  try {
    const res = await resetNodeSecret();
    if (identity.value) identity.value.secret = res.secret;
    MessagePlugin.success('配对密钥已重置，请同步到需要绑定本节点的主节点');
  } catch (e: any) {
    MessagePlugin.error(`重置失败: ${e.message}`);
  }
};

const handleAddNode = () => {
  isEdit.value = false;
  linkForm.value = {
    nodeName: '',
    nodeUrl: '',
    nodeLogo: defaultNodeLogo,
    masterUrl: '',
    linkKey: '',
    pairingId: '',
    nodeTags: '',
    slaveNodeId: '',
    secret: '',
  };
  linkForm.value.pairingId = Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2, '0')).join('');
  tagsArray.value = [];
  showAdvanced.value = false;
  linkVisible.value = true;
};

const handleEditNode = (node: any) => {
  isEdit.value = true;
  editingId.value = node.nodeId;
  const rawTags = node.nodeTags || node.NodeTags || '';
  linkForm.value = {
    nodeName: node.nodeName,
    nodeUrl: node.nodeUrl,
    nodeLogo: node.nodeLogo || defaultNodeLogo,
    masterUrl: node.masterUrl || '',
    linkKey: '',
    pairingId: '',
    nodeTags: rawTags,
    slaveNodeId: node.nodeId || '',
    secret: '',
  };
  tagsArray.value = rawTags
    ? rawTags
        .split(/[，,]/)
        .map((t: string) => t.trim())
        .filter(Boolean)
    : [];
  showAdvanced.value = Boolean(node.masterUrl || rawTags);
  linkVisible.value = true;
};

const testConnection = async (nodeId: string, url: string) => {
  try {
    await getDaemonStatusInfo(nodeId, url);
    return true;
  } catch {
    return false;
  }
};

const handleLink = async () => {
  const f = linkForm.value;
  const useRegistry = !!(f.slaveNodeId.trim() && f.secret.trim());

  if (!f.nodeName.trim()) {
    MessagePlugin.warning('请填写节点名称');
    return;
  }
  if (useRegistry) {
    const idVal = f.slaveNodeId.trim();
    const hostPort = /^(\[[^\]]+\]|[^\s:/]+):\d{1,5}$/.test(idVal) || /^(\[[^\]]+\]|[^\s:/]+)$/.test(idVal);
    if (!hostPort) {
      MessagePlugin.warning('节点 ID 应为服务器地址 IP:端口（如 192.168.1.100:3888）');
      return;
    }
    if (f.secret.trim().length !== 64) {
      MessagePlugin.warning('配对密钥应为 64 位');
      return;
    }
  } else {
    let nodeUrl: URL;
    try {
      nodeUrl = new URL(f.nodeUrl);
    } catch {
      MessagePlugin.warning('节点地址必须为有效 HTTP/HTTPS 地址');
      return;
    }
    if (!f.linkKey.trim()) {
      MessagePlugin.warning('请填写配对密钥');
      return;
    }
    const usesHttps = [window.location.href, userStore.baseUrl, f.masterUrl]
      .some(url => /^https:/i.test(url?.trim() || ''));
    if (usesHttps && nodeUrl.protocol === 'http:') {
      MessagePlugin.warning('当前使用 HTTPS，不能连接 HTTP 子节点，请为子节点配置 HTTPS 后重试');
      return;
    }
  }

  f.nodeTags = tagsArray.value.join(',');

  try {
    if (isEdit.value) {
      await postEditSlaveNode(editingId.value, {
        nodeUrl: f.nodeUrl,
        nodeName: f.nodeName,
        nodeLogo: f.nodeLogo,
        masterUrl: f.masterUrl,
        nodeTags: f.nodeTags,
      });
      await fetchNodes(true);
      MessagePlugin.success('节点修改成功');

      // 测试连通性
      const ok = await testConnection(editingId.value, f.nodeUrl);
      if (!ok) {
        const alertObj = DialogPlugin.alert({
          header: '连通性警告',
          body: '配置已保存，但无法连接到该节点，请检查节点状态或配置是否正确。',
          theme: 'warning',
          onConfirm: () => {
            alertObj.hide();
          },
        });
      }
    } else {
      await linkSlaveNode({
        nodeUrl: f.nodeUrl,
        nodeName: f.nodeName,
        linkKey: f.linkKey,
        pairingId: f.pairingId,
        nodeLogo: f.nodeLogo,
        masterUrl: f.masterUrl,
        nodeTags: f.nodeTags,
        slaveNodeId: useRegistry ? f.slaveNodeId.trim() : undefined,
        secret: useRegistry ? f.secret.trim() : undefined,
      });
      MessagePlugin.success('节点链接成功');
    }

    linkVisible.value = false;
    if (!isEdit.value) await fetchNodes(true);
  } catch (e: any) {
    MessagePlugin.error(`${isEdit.value ? '修改' : '链接'}失败: ${e.message}`);
  }
};

const handleUnlink = (row: any) => {
  const dialog = DialogPlugin.confirm({
    header: row.pendingRemoval ? '仅从主节点移除' : '解除链接',
    body: row.pendingRemoval
      ? `远端清理尚未确认。移除 ${row.nodeName} 的本地记录后，可以重新登记此地址；此操作不代表远端已完成清理。`
      : `确定要解除与节点 ${row.nodeName} 的链接吗？`,
    theme: 'danger',
    onConfirm: async () => {
      try {
        await unlinkSlaveNode(row.nodeId, !!row.pendingRemoval);
        MessagePlugin.success(row.pendingRemoval ? '已从主节点移除记录' : '授权已撤销，正在清理子节点链接');
        fetchNodes(true);
      } catch (e: any) {
        MessagePlugin.error(`解除链接失败: ${e.message}`);
      }
      dialog.hide();
    },
  });
};

const detailsVisible = ref(false);
const activeNodeDetails = ref<any>({});
const activeNodeStatus = ref<any>(null);
const fetchingStatus = ref(false);

const handleShowDetails = async (node: any) => {
  activeNodeDetails.value = node;
  activeNodeStatus.value = null;
  detailsVisible.value = true;
  fetchingStatus.value = true;

  try {
    const resData = await request.get(
      {
        url: '/api/status',
        baseURL: node.nodeUrl,
        headers: {
          'x-node-id': node.nodeId,
        },
      },
      {
        requestToSlaveNode: true,
      },
    );
    activeNodeStatus.value = resData;
  } catch (e) {
    console.error('Failed to fetch node status', e);
  } finally {
    fetchingStatus.value = false;
  }
};

// 初始化 SignalR
const initSignalR = async () => {
  const { baseUrl, token } = userStore;
  const hubUrl = new URL('/api/hubs/system', baseUrl || window.location.origin);
  if (token) hubUrl.searchParams.append('x-user-token', token);

  connection.value = new signalR.HubConnectionBuilder()
    .withUrl(hubUrl.toString(), { withCredentials: false })
    .withAutomaticReconnect()
    .build();

  connection.value.on('ReceiveSystemStats', (broadcast: any) => {
    hasReceivedFirstPayload.value = true;
    if (broadcast && broadcast.slaves) {
      slavesStats.value = broadcast.slaves;
    }
  });

  connection.value.onreconnecting(() => {
    isSignalRConnected.value = false;
    hasReceivedFirstPayload.value = false;
  });
  connection.value.onreconnected(async () => {
    try {
      // SignalR 重连后的连接 ID 已变化，需要重新订阅监控组。
      await connection.value!.invoke('JoinMonitor');
      isSignalRConnected.value = true;
    } catch (error) {
      console.error('恢复监控订阅失败:', error);
      isSignalRConnected.value = false;
    }
  });

  try {
    await connection.value.start();
    isSignalRConnected.value = true;
    await connection.value.invoke('JoinMonitor');
  } catch (error) {
    console.error('SignalR 连接失败:', error);
  }

  connection.value.onclose(() => {
    isSignalRConnected.value = false;
    hasReceivedFirstPayload.value = false;
  });
};

onMounted(() => {
  fetchNodes();
  fetchIdentity();
  initSignalR();
});

onUnmounted(async () => {
  if (connection.value) {
    try {
      await connection.value.invoke('LeaveMonitor');
      await connection.value.stop();
    } catch (e) {
      console.error(e);
    }
  }
});
</script>

<template>
  <div class="mx-auto flex flex-col gap-6 text-[var(--td-text-color-primary)] pb-5">
    <div
      class="design-card flex flex-col sm:flex-row sm:items-center justify-between gap-4 p-5 bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm text-left"
    >
      <div class="flex min-w-0 flex-col gap-1 items-start">
        <div class="flex flex-wrap items-center gap-2.5">
          <h2 class="text-lg font-bold tracking-tight text-[var(--td-text-color-primary)] m-0">节点管理</h2>
          <t-tag theme="primary" variant="light-outline" size="small" shape="round" class="shrink-0 !font-mono">
            Protocol: V1
          </t-tag>
        </div>
        <p class="text-sm text-[var(--td-text-color-secondary)] m-0">管理您的子节点映射，查看所有节点运行状态</p>
        <p class="text-sm text-[var(--td-text-color-secondary)] m-0 leading-relaxed">
          分布式子节点功能无法保证所有插件均可正常运行，若需要体验完整插件功能，建议独立节点使用。
        </p>
      </div>

      <div class="grid grid-cols-2 gap-2 w-full sm:flex sm:w-auto sm:items-center sm:gap-3">
        <t-button v-if="userStore.isAdmin" variant="outline" class="w-full sm:w-auto" @click="showSyncDialog = true">
          从主节点同步
        </t-button>
        <t-button variant="dashed" class="w-full sm:w-auto" @click="fetchNodes(true)">
          <template #icon><refresh-icon /></template>
          刷新
        </t-button>
        <t-button theme="primary" class="col-span-2 w-full sm:col-span-1 sm:w-auto" @click="handleAddNode">
          <template #icon><add-icon /></template>
          添加节点
        </t-button>
      </div>
    </div>

    <!-- 本节点设备身份 -->
    <div
      v-if="identity"
      class="design-card flex flex-col gap-3 p-5 bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm"
    >
      <div class="flex items-center justify-between gap-3 flex-wrap">
        <div class="flex items-center gap-2.5">
          <h3 class="text-base font-bold text-[var(--td-text-color-primary)] m-0">本节点身份</h3>
          <t-tag
            :theme="identity.registryEnabled ? 'success' : 'default'"
            variant="light-outline"
            size="small"
            shape="round"
          >
            {{ identity.registryEnabled ? '已接入注册中心' : '未配置注册中心' }}
          </t-tag>
        </div>
        <t-button variant="outline" size="small" @click="handleResetSecret">
          重置 64 位密钥
        </t-button>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-2 gap-x-10 gap-y-3 text-sm">
        <div class="flex flex-col gap-1">
          <span class="text-xs text-[var(--td-text-color-secondary)]">节点地址（IP:端口）</span>
          <div class="flex items-center gap-2">
            <span class="font-mono text-[var(--td-text-color-primary)] truncate">{{ identity.nodeId }}</span>
            <t-button variant="text" size="small" class="!px-1" @click="copyText(identity.nodeId)">复制</t-button>
          </div>
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-xs text-[var(--td-text-color-secondary)]">64 位配对密钥</span>
          <div class="flex items-center gap-2">
            <span class="font-mono text-[var(--td-text-color-primary)] truncate">{{ identity.secret }}</span>
            <t-button variant="text" size="small" class="!px-1" @click="copyText(identity.secret)">复制</t-button>
          </div>
        </div>
        <div v-if="identity.publicEndpoint" class="flex flex-col gap-1">
          <span class="text-xs text-[var(--td-text-color-secondary)]">公网可达地址</span>
          <span class="font-mono text-[var(--td-text-color-primary)] truncate">{{ identity.publicEndpoint }}</span>
        </div>
      </div>
      <p class="text-xs text-[var(--td-text-color-secondary)] m-0 leading-relaxed">
        将本节点的节点地址（IP:端口）与 64 位密钥提供给主节点，即可完成绑定；重置密钥后需在主节点侧同步新密钥。
      </p>
    </div>

    <div class="relative min-h-[400px]">
      <div v-if="loading" class="flex flex-col items-center justify-center py-24">
        <t-loading size="medium" text="正在获取节点列表..." />
      </div>

      <div
        v-else-if="nodes.length === 0"
        class="design-card list-item-anim flex flex-col items-center justify-center py-20 px-4 bg-white/40 dark:bg-zinc-800/40 rounded-2xl border-2 border-dashed border-[var(--td-component-border)] text-center transition-all duration-300"
      >
        <div
          class="w-16 h-16 rounded-2xl bg-blue-500/10 dark:bg-blue-500/20 text-blue-500 flex items-center justify-center mb-4 ring-8 ring-blue-500/5"
        >
          <server-icon size="32px" />
        </div>

        <h3 class="text-base font-bold text-[var(--td-text-color-primary)] m-0 mb-1 tracking-tight">暂无分布式节点</h3>
        <p class="text-xs text-[var(--td-text-color-secondary)] max-w-xs m-0 mb-6 leading-relaxed">
          尚未链接任何子节点，立即添加以开启分布式跨服务器管理与监控
        </p>
      </div>

      <div v-else class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4 gap-4 sm:gap-6">
        <div
          v-for="(item, index) in nodes"
          :key="item.nodeId"
          :style="{ animationDelay: `${index * 0.05}s` }"
          class="design-card flex flex-col p-5 bg-white dark:bg-zinc-800 rounded-2xl border border-[var(--td-component-border)] shadow-sm hover:shadow-md transition-all duration-300"
        >
          <div class="flex items-start gap-4 mb-4">
            <div
              class="w-12 h-12 flex-shrink-0 flex items-center justify-center rounded-xl bg-blue-50 dark:bg-blue-500/10 text-blue-500 text-2xl overflow-hidden"
            >
              <img v-if="item.nodeLogo" :src="item.nodeLogo" class="w-full h-full object-cover" alt="节点logo" />
              <server-icon v-else />
            </div>
            <div class="flex-1 min-w-0 flex flex-col justify-center">
              <h3
                class="text-base font-semibold text-[var(--td-text-color-primary)] truncate m-0 flex items-center gap-2"
                :title="item.nodeName"
              >
                <span
                  class="w-2 h-2 rounded-full flex-shrink-0"
                  :class="
                    slavesStats[item.nodeId]
                      ? 'bg-emerald-500 shadow-[0_0_8px_rgba(16,185,129,0.5)]'
                      : 'bg-amber-400 shadow-[0_0_8px_rgba(251,191,36,0.5)]'
                  "
                  :title="slavesStats[item.nodeId] ? '节点在线' : '节点离线或未就绪'"
                ></span>
                {{ item.nodeName }}
              </h3>
              <p
                class="text-xs text-[var(--td-text-color-secondary)] m-0 mt-2 flex items-center gap-1.5 w-full"
                :title="item.nodeUrl"
              >
                <span class="truncate flex-1 min-w-0">{{
                  item.nodeUrl ? item.nodeUrl.replace(/^https?:\/\//i, '') : ''
                }}</span>
                <span
                  v-if="item.nodeUrl && /^https:\/\//i.test(item.nodeUrl)"
                  class="inline-flex items-center gap-1.5 text-[11px] font-bold text-emerald-600 dark:text-emerald-400 bg-emerald-50 dark:bg-emerald-500/10 px-1.5 py-0.5 rounded-md border border-emerald-200/50 dark:border-emerald-500/20 shrink-0"
                >
                  <span class="w-1.5 h-1.5 rounded-full bg-emerald-500"></span>
                  SSL
                </span>
                <span
                  v-else-if="item.nodeUrl"
                  class="inline-flex items-center gap-1.5 text-[11px] font-bold text-amber-600 dark:text-amber-400 bg-amber-50 dark:bg-amber-500/10 px-1.5 py-0.5 rounded-md border border-amber-200/50 dark:border-amber-500/20 shrink-0"
                >
                  <span class="w-1.5 h-1.5 rounded-full bg-amber-500 animate-pulse"></span>
                  未加密
                </span>
              </p>
              <div v-if="item.nodeTags || item.NodeTags" class="flex flex-wrap gap-1.5 mt-2">
                <t-tag
                  v-for="(tag, idx) in (item.nodeTags || item.NodeTags)
                    .split(/[，,]/)
                    .map((t: string) => t.trim())
                    .filter(Boolean)"
                  :key="tag"
                  size="small"
                  variant="light"
                  :theme="['primary', 'success', 'warning', 'danger'][idx % 4] as any"
                >
                  {{ tag }}
                </t-tag>
              </div>
            </div>
          </div>

          <div class="flex-1 flex flex-col gap-3 py-3 border-y border-[var(--td-component-border)]">
            <template v-if="slavesStats[item.nodeId]">
              <div>
                <div class="flex justify-between text-xs mb-1">
                  <span class="text-[var(--td-text-color-secondary)]">CPU 使用率</span>
                  <span class="font-mono">{{ slavesStats[item.nodeId].cpu }}%</span>
                </div>
                <t-progress
                  :percentage="slavesStats[item.nodeId].cpu"
                  :label="false"
                  :color="slavesStats[item.nodeId].cpu > 80 ? 'var(--td-error-color)' : 'var(--td-brand-color)'"
                />
              </div>
              <div>
                <div class="flex justify-between text-xs mb-1">
                  <span class="text-[var(--td-text-color-secondary)]">内存使用率</span>
                  <span class="font-mono">{{ slavesStats[item.nodeId].memUsage }}%</span>
                </div>
                <t-progress
                  :percentage="slavesStats[item.nodeId].memUsage"
                  :label="false"
                  :color="slavesStats[item.nodeId].memUsage > 80 ? 'var(--td-error-color)' : 'var(--td-success-color)'"
                />
              </div>
            </template>
            <div
              v-else-if="!isSignalRConnected || !hasReceivedFirstPayload"
              class="flex items-center justify-center h-full text-sm text-[var(--td-text-color-secondary)] gap-2"
            >
              <t-loading size="small" />
              正在等待性能数据...
            </div>
            <div v-else class="flex items-center justify-center h-full text-sm text-[var(--td-text-color-secondary)]">
              暂无性能数据 (节点离线或未就绪)
            </div>
          </div>

          <div class="flex flex-wrap items-center justify-between mt-4 gap-2">
            <div class="flex items-center gap-1.5 shrink-0">
              <span v-if="nodeVersions[item.nodeId]"
                :class="[
                  'text-[10px] px-1.5 py-0.5 rounded-md shrink-0 border font-mono',
                  nodeVersions[item.nodeId] === masterVersion
                    ? 'bg-emerald-50 text-emerald-600 border-transparent dark:bg-emerald-500/10 dark:text-emerald-400 dark:border-emerald-500/20'
                    : 'bg-red-50 text-red-600 border-red-200 dark:bg-red-500/10 dark:text-red-400 dark:border-red-500/20'
                ]"
                :title="nodeVersions[item.nodeId] === masterVersion ? '与主节点版本一致' : '与主节点版本不一致，建议更新'"
              >
                {{ nodeVersions[item.nodeId] }}
              </span>
              <t-button variant="text" size="small" class="!px-1.5" @click="handleShowDetails(item)">
                <template #icon><info-circle-icon /></template>
                详细
              </t-button>
            </div>
            <div class="flex items-center gap-1.5 flex-wrap ml-auto">
              <t-button v-if="!item.pendingRemoval" variant="outline" size="small" class="!px-2" @click="handleEditNode(item)">
                <template #icon><edit-icon /></template>
                编辑
              </t-button>
              <t-button theme="danger" variant="outline" size="small" class="!px-2" @click="handleUnlink(item)">
                <template #icon><delete-icon /></template>
                {{ item.pendingRemoval ? '仅从主节点移除' : '解除' }}
              </t-button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- 链接/编辑 节点弹窗 -->
    <t-dialog
      v-model:visible="linkVisible"
      class="maiokc-node-dialog"
      :header="isEdit ? '编辑节点' : '链接新节点'"
      :on-confirm="handleLink"
    >
      <t-form :data="linkForm" label-align="top" label-width="auto">
        <t-form-item label="节点名称" name="nodeName">
          <t-input v-model="linkForm.nodeName" placeholder="请输入节点名称" />
        </t-form-item>

        <t-form-item label="子节点地址" name="slaveNodeId" help="填写子节点可达的地址 IP:端口；留空则按下方直连地址绑定">
          <t-input v-model="linkForm.slaveNodeId" placeholder="如 192.168.1.100:3888" />
        </t-form-item>
        <t-form-item v-if="!isEdit" label="64 位配对密钥" name="secret">
          <t-input v-model="linkForm.secret" type="password" placeholder="子节点的 64 位配对密钥" />
        </t-form-item>

        <div
          class="mt-2 mb-3 flex items-start gap-2 cursor-pointer select-none border-t border-dashed border-[var(--td-component-border)] pt-3 pb-1 text-xs leading-5 font-medium text-[var(--td-text-color-secondary)]"
          @click="showAdvanced = !showAdvanced"
        >
          <chevron-down-icon
            class="mt-0.5 shrink-0 transition-transform"
            :class="showAdvanced ? 'rotate-180' : ''"
            size="16px"
          />
          <span class="min-w-0 break-words">高级选项（直连地址、配对密钥、Logo、主节点地址、标签）</span>
        </div>

        <template v-if="showAdvanced">
          <t-form-item label="节点地址（直连兜底）" name="nodeUrl" help="未使用地址绑定时，填写子节点可达的 HTTP/HTTPS 地址">
            <t-input v-model="linkForm.nodeUrl" placeholder="如 http://192.168.1.100:3888" />
          </t-form-item>
          <t-form-item v-if="!isEdit" label="直连配对密钥" name="linkKey">
            <t-input v-model="linkForm.linkKey" type="password" placeholder="直连模式下子节点的 LinkKey" />
          </t-form-item>
          <t-form-item label="节点Logo" name="nodeLogo">
            <t-input v-model="linkForm.nodeLogo" placeholder="请输入图片链接（可选，留空使用默认 Logo）" />
          </t-form-item>
          <t-form-item label="主节点地址" name="masterUrl" help="填写子节点能够访问的主节点地址（含端口）；留空自动识别，localhost 指向子节点自身">
            <t-input v-model="linkForm.masterUrl" placeholder="如 http://192.168.1.50:3888" />
          </t-form-item>
          <t-form-item label="节点标签" name="nodeTags" help="输入标签后按回车(Enter)添加标签">
            <t-tag-input v-model="tagsArray" placeholder="请输入节点标签并回车" clearable />
          </t-form-item>
        </template>
      </t-form>
    </t-dialog>

    <!-- 节点详情弹窗 -->
    <t-dialog v-model:visible="detailsVisible" header="节点详情" :footer="false">
      <div class="flex flex-col gap-3 text-sm">
        <div class="flex justify-between border-b border-[var(--td-component-border)] pb-2">
          <span class="text-[var(--td-text-color-secondary)]">节点地址</span>
          <span class="font-mono text-[var(--td-text-color-primary)]">{{ activeNodeDetails.nodeId }}</span>
        </div>
        <div class="flex justify-between border-b border-[var(--td-component-border)] pb-2">
          <span class="text-[var(--td-text-color-secondary)]">节点名称</span>
          <span class="text-[var(--td-text-color-primary)]">{{ activeNodeDetails.nodeName }}</span>
        </div>
        <div
          v-if="activeNodeDetails.nodeTags || activeNodeDetails.NodeTags"
          class="flex justify-between border-b border-[var(--td-component-border)] pb-2 items-center"
        >
          <span class="text-[var(--td-text-color-secondary)]">节点标签</span>
          <div class="flex flex-wrap gap-1">
            <t-tag
              v-for="(tag, idx) in (activeNodeDetails.nodeTags || activeNodeDetails.NodeTags)
                .split(/[，,]/)
                .map((t: string) => t.trim())
                .filter(Boolean)"
              :key="tag"
              size="small"
              variant="light"
              :theme="['primary', 'success', 'warning', 'danger'][idx % 4] as any"
            >
              {{ tag }}
            </t-tag>
          </div>
        </div>
        <div class="flex justify-between border-b border-[var(--td-component-border)] pb-2 items-center">
          <span class="text-[var(--td-text-color-secondary)]">节点地址</span>
          <span class="text-[var(--td-text-color-primary)] flex items-center gap-1.5 max-w-[70%]">
            <span class="truncate flex-1 min-w-0">{{
              activeNodeDetails.nodeUrl ? activeNodeDetails.nodeUrl.replace(/^https?:\/\//i, '') : ''
            }}</span>
            <span
              v-if="activeNodeDetails.nodeUrl && /^https:\/\//i.test(activeNodeDetails.nodeUrl)"
              class="inline-flex items-center gap-1.5 text-[11px] font-bold text-emerald-600 dark:text-emerald-400 bg-emerald-50 dark:bg-emerald-500/10 px-1.5 py-0.5 rounded-md border border-emerald-200/50 dark:border-emerald-500/20 shrink-0"
            >
              <span class="w-1.5 h-1.5 rounded-full bg-emerald-500"></span>
              SSL 安全
            </span>
            <span
              v-else-if="activeNodeDetails.nodeUrl"
              class="inline-flex items-center gap-1.5 text-[11px] font-bold text-amber-600 dark:text-amber-400 bg-amber-50 dark:bg-amber-500/10 px-1.5 py-0.5 rounded-md border border-amber-200/50 dark:border-amber-500/20 shrink-0"
            >
              <span class="w-1.5 h-1.5 rounded-full bg-amber-500 animate-pulse"></span>
              未加密
            </span>
          </span>
        </div>
        <div class="flex justify-between border-b border-[var(--td-component-border)] pb-2">
          <span class="text-[var(--td-text-color-secondary)]">链接状态</span>
          <span class="font-mono text-[var(--td-text-color-primary)]">{{ activeNodeDetails.pendingRemoval ? '授权已撤销，等待远端清理' : '已连接' }}</span>
        </div>
        <div class="flex justify-between border-b border-[var(--td-component-border)] pb-2">
          <span class="text-[var(--td-text-color-secondary)]">链接时间</span>
          <span class="text-[var(--td-text-color-primary)]">{{
            new Date(activeNodeDetails.linkedAt).toLocaleString()
          }}</span>
        </div>

        <div class="mt-2">
          <h4 class="text-sm font-bold text-[var(--td-text-color-primary)] mb-2">节点系统信息</h4>
          <div v-if="fetchingStatus" class="flex items-center justify-center py-4">
            <t-loading size="small" text="正在获取节点状态..." />
          </div>
          <div
            v-else-if="!activeNodeStatus"
            class="flex items-center justify-center py-4 text-[var(--td-text-color-secondary)]"
          >
            无法连接到节点，或节点离线
          </div>
          <div
            v-else
            class="flex flex-col gap-3 p-3 bg-[var(--td-bg-color-container)] rounded-xl border border-[var(--td-component-border)]"
          >
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">主机名</span>
              <span class="text-[var(--td-text-color-primary)]">{{ activeNodeStatus.systemInfo?.hostname }}</span>
            </div>
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">操作系统</span>
              <span class="text-[var(--td-text-color-primary)]"
                >{{ activeNodeStatus.systemInfo?.osType }} ({{ activeNodeStatus.systemInfo?.osArchitecture }})</span
              >
            </div>
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">系统版本</span>
              <span
                class="text-[var(--td-text-color-primary)] truncate max-w-[200px]"
                :title="activeNodeStatus.systemInfo?.osVersion"
                >{{ activeNodeStatus.systemInfo?.osVersion }}</span
              >
            </div>
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">运行时</span>
              <span class="text-[var(--td-text-color-primary)]">{{ activeNodeStatus.systemInfo?.netVersion }}</span>
            </div>
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">猫慧云 Daemon 版本</span>
              <span class="font-mono text-[var(--td-text-color-primary)]">{{ activeNodeStatus.version }}</span>
            </div>
            <div class="flex justify-between">
              <span class="text-[var(--td-text-color-secondary)]">运行于 Docker</span>
              <t-tag
                :theme="activeNodeStatus.systemInfo?.docker ? 'success' : 'default'"
                size="small"
                variant="light-outline"
              >
                {{ activeNodeStatus.systemInfo?.docker ? '是哦' : '不是哦' }}
              </t-tag>
            </div>
          </div>
        </div>
      </div>
    </t-dialog>

    <!-- 节点配对弹窗 -->
    <node-sync-dialog v-model:visible="showSyncDialog" />
  </div>
</template>

<style scoped>
@reference "@/style/tailwind/index.css";

/* 列表进场动画类 */
.list-item-anim {
  animation: slideUp 0.4s cubic-bezier(0.2, 0.8, 0.2, 1) backwards;
  content-visibility: auto;
  contain-intrinsic-size: auto 150px;
}

@keyframes slideUp {
  from {
    opacity: 0;
    transform: translateY(16px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}
/* ============================================================= */

</style>
