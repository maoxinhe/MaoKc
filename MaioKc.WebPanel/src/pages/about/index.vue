<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import {
  CheckCircleIcon,
  CodeIcon,
  GitCommitIcon,
  HistoryIcon,
  TimeIcon,
  UserCircleIcon,
} from 'tdesign-icons-vue-next';
import { MessagePlugin, DialogPlugin } from 'tdesign-vue-next';

import type { BuildInfoModel } from '@/api/model/buildInfo';
import { getBuildInfo } from '@/api/buildInfo';
import { applyUpdate, getUpdateInfo, UpdateInfoModel } from '@/api/update';
import { UpdateLogDetailModel } from '@/api/mslapi/model/updateLog';
import { getMaioKcUpdateLog } from '@/api/mslapi/updateLog';
import HurryUpppppppp from '@/components/HurryUpppppppp.vue';
import authorAvatar from '@/assets/others/author.jpg';

const developers = [
  {
    name: 'maoxinhe',
    role: 'Core Developer',
    avatar: authorAvatar,
    desc: '核心开发与维护',
  },
];

const loading = ref(true);
const buildInfo = ref<BuildInfoModel | null>(null);

// 更新日志的状态
const logLoading = ref(true);
const updateLogs = ref<UpdateLogDetailModel[]>([]);

// 自更新状态
const updateInfo = ref<UpdateInfoModel | null>(null);
const updateLoading = ref(false);
const updating = ref(false);

const fetchUpdateInfo = async () => {
  try {
    updateLoading.value = true;
    updateInfo.value = await getUpdateInfo();
  } catch (e) {
    console.error('检查更新失败:', e);
    updateInfo.value = null;
    MessagePlugin.warning('检查更新失败，请稍后重试');
  } finally {
    updateLoading.value = false;
  }
};

const handleUpdate = () => {
  if (!updateInfo.value?.needUpdate || updating.value) return;
  const dialog = DialogPlugin.confirm({
    header: '确认更新守护进程',
    body: `将从 ${updateInfo.value.currentVersion} 更新到 ${updateInfo.value.latestVersion}。更新过程中运行中的服务器实例会被关闭，完成后守护进程自动重启，页面需刷新。`,
    confirmBtn: '开始更新',
    onConfirm: async () => {
      dialog.destroy();
      try {
        updating.value = true;
        await applyUpdate();
        MessagePlugin.success('更新已开始，请在约 10 秒后刷新页面');
      } catch (e: any) {
        console.error('更新失败:', e);
        MessagePlugin.error(e?.message || '更新启动失败');
      } finally {
        updating.value = false;
      }
    },
  });
};

const fetchBuildInfo = async () => {
  try {
    loading.value = true;
    const res = await getBuildInfo();
    // build.json 可能缺失或回退到前端入口 HTML，此时按无构建信息处理，避免渲染崩溃
    if (res && typeof res === 'object' && typeof res.commitId === 'string') {
      buildInfo.value = res as BuildInfoModel;
    } else {
      buildInfo.value = null;
    }
  } catch (e) {
    console.error(e);
    buildInfo.value = null;
    if (process.env.NODE_ENV !== 'development') {
      MessagePlugin.warning('无法加载构建信息');
    }
  } finally {
    loading.value = false;
  }
};

// 获取更新日志的方法
const fetchUpdateLogs = async () => {
  try {
    logLoading.value = true;
    const res = await getMaioKcUpdateLog();
    if (res) {
      updateLogs.value = res as unknown as UpdateLogDetailModel[];
    }
  } catch (e) {
    console.error('获取更新日志失败:', e);
  } finally {
    logLoading.value = false;
  }
};

const dependenciesList = computed(() => {
  if (!buildInfo.value?.dependencies) return [];
  return Object.entries(buildInfo.value.dependencies).map(([k, v]) => ({ name: k, version: v }));
});

onMounted(() => {
  fetchBuildInfo();
  fetchUpdateLogs();
  fetchUpdateInfo();
});
</script>
<template>
  <div class="mx-auto flex flex-col gap-6 text-[var(--td-text-color-primary)] pb-5">
    <div
      class="design-card flex flex-col sm:flex-row sm:items-center justify-between gap-4 p-5 bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm text-left"
    >
      <div class="flex flex-col gap-1 items-start">
        <h2 class="text-lg font-bold tracking-tight text-[var(--td-text-color-primary)] m-0">关于与更新日志</h2>
        <p class="text-sm text-[var(--td-text-color-secondary)] m-0">
          了解 猫慧云 的前世今生、幕后团队以及系统构建与更新信息
        </p>
      </div>

      <div class="flex items-center gap-3">
        <img src="@/assets/logo.png" width="48px" alt="logo" />
      </div>
    </div>

    <div
      class="design-card flex flex-col gap-4 p-5 bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm text-left"
    >
      <div class="flex items-center justify-between gap-4 flex-wrap">
        <div class="flex items-center gap-3">
          <div class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full opacity-90"></div>
          <div class="flex flex-col">
            <h2 class="text-base font-bold m-0 leading-none">守护进程版本与自更新</h2>
            <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5">
              清单状态：{{
                updateLoading ? '检查中…' : updateInfo?.status === 'online' ? '云端清单可用' : '云端清单不可达'
              }}
            </span>
          </div>
        </div>

        <div class="flex items-center gap-2">
          <t-button size="small" variant="outline" :loading="updateLoading" @click="fetchUpdateInfo">检查更新</t-button>
          <t-button
            size="small"
            theme="primary"
            :disabled="!updateInfo?.needUpdate"
            :loading="updating"
            @click="handleUpdate"
          >
            立即更新
          </t-button>
        </div>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-3 gap-3 text-sm">
        <div class="px-4 py-3 rounded-xl bg-[var(--td-bg-color-container)] border border-[var(--td-component-border)]">
          <div class="text-xs text-[var(--td-text-color-secondary)] mb-1">当前版本</div>
          <div class="font-bold">{{ updateInfo?.currentVersion || '—' }}</div>
        </div>
        <div class="px-4 py-3 rounded-xl bg-[var(--td-bg-color-container)] border border-[var(--td-component-border)]">
          <div class="text-xs text-[var(--td-text-color-secondary)] mb-1">最新版本</div>
          <div class="font-bold">{{ updateInfo?.latestVersion || '—' }}</div>
        </div>
        <div class="px-4 py-3 rounded-xl bg-[var(--td-bg-color-container)] border border-[var(--td-component-border)]">
          <div class="text-xs text-[var(--td-text-color-secondary)] mb-1">状态</div>
          <div class="font-bold">
            <span v-if="updateInfo?.needUpdate" class="text-[var(--color-warning)]">有新版本可更新</span>
            <span v-else-if="updateInfo?.status === 'online'">已是最新</span>
            <span v-else class="text-[var(--td-text-color-secondary)]">无法获取版本信息</span>
          </div>
        </div>
      </div>

      <div
        v-if="updateInfo?.log"
        class="text-xs leading-relaxed whitespace-pre-line px-4 py-3 rounded-xl bg-zinc-50/80 dark:bg-zinc-800/50 border border-[var(--td-component-border)] text-[var(--td-text-color-secondary)]"
      >
        {{ updateInfo.log }}
      </div>
    </div>

    <div class="relative min-h-[400px]">
      <div class="flex flex-col gap-5">
        <div
          class="design-card list-item-anim flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm p-6"
          style="animation-delay: 0s"
        >
          <div
            class="mb-5 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60 flex items-center justify-between"
          >
            <div class="flex items-center gap-3">
              <div
                class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full shadow-[0_0_8px_var(--color-primary-light)] opacity-90"
              ></div>
              <div class="flex flex-col">
                <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none">关于 猫慧云</h2>
                <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5 font-medium"
                  >全新一代跨平台开服工具</span
                >
              </div>
            </div>
          </div>

          <div
            class="bg-zinc-50/80 dark:bg-zinc-800/50 p-5 rounded-xl border border-[var(--td-component-border)] text-sm leading-relaxed text-zinc-700 dark:text-zinc-300 shadow-sm transition-colors hover:bg-white dark:hover:bg-zinc-800"
          >
            <p class="mb-3">
              <strong class="text-[var(--color-primary)] font-extrabold tracking-wide">猫慧云控制台</strong> 是由
              <strong class="text-[var(--td-text-color-primary)] font-bold">maoxinhe</strong>
              开发的全新一代开服工具，基于
              <span
                class="inline-flex items-center px-1.5 py-0.5 rounded-md bg-[#512bd4]/10 text-[#512bd4] dark:text-[#a084fb] font-bold text-xs mx-1"
                >.NET Core 10.0</span
              >
              环境。
            </p>
            <p class="m-0">
              操作零门槛——无论是老用户还是新伙伴，都能即刻上手，极速部署您的 MC
              服务器。 不仅 <strong class="text-[var(--color-primary)] font-bold">完美支持跨平台</strong> (Windows
              / macOS / Linux) 运行，还引入了强大的
              <strong class="text-[var(--color-primary)] font-bold">远程访问</strong> 功能，让管理更自由。
            </p>
          </div>
        </div>

        <div
          class="design-card list-item-anim flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm p-6"
          style="animation-delay: 0.05s"
        >
          <div class="mb-5 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60 flex items-center">
            <div class="flex items-center gap-3">
              <div
                class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full shadow-[0_0_8px_var(--color-primary-light)] opacity-90"
              ></div>
              <div class="flex flex-col">
                <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none">开发团队</h2>
                <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5 font-medium"
                  >感谢以下开发者对本项目的杰出贡献</span
                >
              </div>
            </div>
          </div>

          <div class="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4 gap-4">
            <div
              v-for="dev in developers"
              :key="dev.name"
              class="design-card group flex items-center bg-[var(--td-bg-color-container)]/80 p-4 rounded-xl border border-[var(--td-component-border)] transition-all duration-300 hover:-translate-y-1 hover:shadow-md hover:border-[var(--color-primary)]/50 h-full min-h-[88px]"
            >
              <t-avatar
                :image="dev.avatar"
                size="56px"
                shape="circle"
                class="shrink-0 ring-2 ring-white dark:ring-zinc-700 shadow-sm transition-transform group-hover:scale-105"
              />
              <div class="ml-4 flex-1 min-w-0">
                <div class="font-bold text-base text-[var(--td-text-color-primary)] truncate">{{ dev.name }}</div>
                <div
                  class="text-[10px] font-extrabold px-2 py-0.5 rounded bg-[var(--color-primary)]/10 text-[var(--color-primary)] inline-block mt-0.5 mb-1 tracking-wider uppercase whitespace-nowrap"
                >
                  {{ dev.role }}
                </div>
                <div class="text-xs text-[var(--td-text-color-secondary)] truncate font-medium" :title="dev.desc">
                  {{ dev.desc }}
                </div>
              </div>
            </div>
          </div>
        </div>


        <div
          class="design-card list-item-anim flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm p-6"
          style="animation-delay: 0.1s"
        >
          <div class="mb-5 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60 flex items-center">
            <div class="flex items-center gap-3">
              <div
                class="w-1.5 h-6 bg-[var(--color-warning)] rounded-full shadow-[0_0_8px_var(--color-warning)] opacity-90"
              ></div>
              <div class="flex flex-col">
                <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none">催更？</h2>
                <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5 font-medium"
                  >请点击下方按钮......</span
                >
              </div>
            </div>
          </div>
          <hurry-upppppppp />
        </div>

        <div
          class="design-card list-item-anim flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm p-6"
          style="animation-delay: 0.2s"
        >
          <div
            class="mb-5 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60 flex items-center justify-between"
          >
            <div class="flex items-center gap-3">
              <div
                class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full shadow-[0_0_8px_var(--color-primary-light)] opacity-90"
              ></div>
              <div class="flex flex-col">
                <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none">更新日志</h2>
                <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5 font-medium"
                  >查看 猫慧云 历史版本的所有改动记录</span
                >
              </div>
            </div>
            <t-loading v-if="logLoading" size="small" />
          </div>

          <div v-if="updateLogs.length > 0" class="max-h-[400px] overflow-y-auto custom-scrollbar pr-2">
            <t-timeline>
              <t-timeline-item v-for="(log, index) in updateLogs" :key="index" dot-color="primary">
                <div
                  class="bg-zinc-50/80 dark:bg-zinc-800/50 p-4 rounded-xl border border-[var(--td-component-border)] ml-1 transition-colors hover:bg-white dark:hover:bg-zinc-800"
                >
                  <div class="flex items-center gap-3 mb-2">
                    <span
                      class="inline-flex items-center px-2 py-0.5 rounded-md bg-[var(--color-primary)]/10 text-[var(--color-primary)] font-extrabold text-xs tracking-wider border border-[var(--color-primary)]/20"
                    >
                      {{ log.version }}
                    </span>
                    <div
                      class="flex items-center gap-1 text-xs text-[var(--td-text-color-secondary)] font-mono font-medium"
                    >
                      <time-icon size="14px" />
                      {{ log.time }}
                    </div>
                  </div>
                  <div class="text-sm text-zinc-700 dark:text-zinc-300 whitespace-pre-wrap leading-relaxed">
                    {{ log.changes }}
                  </div>
                </div>
              </t-timeline-item>
            </t-timeline>
          </div>
          <div v-else-if="!logLoading" class="flex justify-center items-center py-10">
            <span
              class="text-sm font-medium text-[var(--td-text-color-secondary)] bg-zinc-50 dark:bg-zinc-800/50 px-4 py-2 rounded-full border border-[var(--td-component-border)]"
              >暂无更新日志</span
            >
          </div>
        </div>

        <div
          class="design-card list-item-anim flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm p-6"
          style="animation-delay: 0.25s"
        >
          <div
            class="mb-5 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60 flex flex-col sm:flex-row sm:items-center justify-between gap-4"
          >
            <div class="flex items-center gap-3">
              <div
                class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full shadow-[0_0_8px_var(--color-primary-light)] opacity-90"
              ></div>
              <div class="flex flex-col">
                <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none">构建信息</h2>
                <span class="text-xs text-[var(--td-text-color-secondary)] mt-1.5 font-medium"
                  >系统底层的实时编译数据与核心依赖版本</span
                >
              </div>
            </div>

            <div class="flex items-center gap-3">
              <t-loading v-if="loading" size="small" />
              <t-tag v-if="buildInfo" theme="success" variant="light" shape="round" class="!px-3 !font-medium">
                <template #icon><check-circle-icon /></template>
                构建成功
              </t-tag>
            </div>
          </div>

          <template v-if="buildInfo">
            <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4 mb-6">
              <div
                class="bg-zinc-50/80 dark:bg-zinc-800/50 p-4 rounded-xl border border-[var(--td-component-border)] flex flex-col justify-center transition-colors hover:bg-white dark:hover:bg-zinc-800"
              >
                <div class="text-xs text-[var(--td-text-color-secondary)] mb-1.5 font-medium">当前版本</div>
                <div class="text-xl font-extrabold text-[var(--color-primary)] tracking-tight">
                  {{ buildInfo.version }}
                </div>
              </div>
              <div
                class="bg-zinc-50/80 dark:bg-zinc-800/50 p-4 rounded-xl border border-[var(--td-component-border)] flex flex-col justify-center transition-colors hover:bg-white dark:hover:bg-zinc-800"
              >
                <div class="text-xs text-[var(--td-text-color-secondary)] mb-1.5 font-medium">构建时间</div>
                <div class="text-sm font-bold text-[var(--td-text-color-primary)] flex items-center gap-1.5">
                  <time-icon class="opacity-70 text-[var(--color-primary)]" /> {{ buildInfo.buildTime }}
                </div>
              </div>
              <div
                class="bg-zinc-50/80 dark:bg-zinc-800/50 p-4 rounded-xl border border-[var(--td-component-border)] flex flex-col justify-center transition-colors hover:bg-white dark:hover:bg-zinc-800"
                :title="buildInfo.commitMsg"
              >
                <div class="text-xs text-[var(--td-text-color-secondary)] mb-1.5 font-medium">最新提交</div>
                <div class="text-sm font-mono font-bold text-[var(--td-text-color-primary)] flex items-center gap-1.5">
                  <git-commit-icon class="opacity-70 text-[var(--color-primary)]" />
                  {{ (buildInfo.commitId ?? '').substring(0, 7) || '—' }}
                </div>
                <div class="text-[11px] text-[var(--td-text-color-secondary)] mt-1 truncate font-medium">
                  by {{ buildInfo.commitAuthor ?? '—' }}
                </div>
              </div>
              <div
                class="bg-zinc-50/80 dark:bg-zinc-800/50 p-4 rounded-xl border border-[var(--td-component-border)] flex flex-col justify-center transition-colors hover:bg-white dark:hover:bg-zinc-800"
              >
                <div class="text-xs text-[var(--td-text-color-secondary)] mb-1.5 font-medium">核心框架</div>
                <div class="text-sm font-bold flex items-center gap-3">
                  <span class="text-[#512bd4] dark:text-[#a084fb]">.NET 10.0</span>
                  <span class="w-[1px] h-3 bg-zinc-300 dark:bg-zinc-600"></span>
                  <span class="text-[#42b883] dark:text-[#42b883]">Vue 3.x</span>
                </div>
              </div>
            </div>

            <div class="border-t border-dashed border-zinc-200/70 dark:border-zinc-700/60 pt-4">
              <t-collapse :borderless="true">
                <t-collapse-panel value="history">
                  <template #header>
                    <div
                      class="flex items-center gap-2 font-bold text-sm text-zinc-700 dark:text-zinc-300 bg-zinc-50/80 dark:bg-zinc-800/50 p-3 px-4 rounded-xl border border-[var(--td-component-border)] hover:bg-zinc-100 dark:hover:bg-zinc-800 transition-colors"
                    >
                      <history-icon class="opacity-80" /> 提交日志 (Commit History)
                    </div>
                  </template>
                  <div class="max-h-[300px] overflow-y-auto custom-scrollbar mt-3 pl-1 pr-2">
                    <t-timeline>
                      <t-timeline-item v-for="item in buildInfo.history ?? []" :key="item.commitId" dot-color="primary">
                        <div
                          class="bg-zinc-50/50 dark:bg-zinc-800/30 p-3.5 rounded-xl border border-[var(--td-component-border)] ml-1 transition-colors hover:bg-white dark:hover:bg-zinc-800"
                        >
                          <div class="text-[11px] text-[var(--td-text-color-secondary)] font-mono mb-1.5 font-medium">
                            {{ item.commitTime }}
                          </div>
                          <div class="text-sm text-[var(--td-text-color-primary)] font-medium mb-3 leading-snug">
                            {{ item.commitMsg }}
                          </div>
                          <div class="flex items-center gap-2">
                            <span
                              class="inline-flex items-center gap-1 text-[11px] font-bold bg-zinc-200/50 dark:bg-zinc-700/50 text-zinc-600 dark:text-zinc-300 px-2 py-0.5 rounded"
                            >
                              <user-circle-icon size="12px" /> {{ item.commitAuthor }}
                            </span>
                            <span
                              class="text-[11px] font-mono font-medium text-[var(--td-text-color-secondary)] bg-zinc-100 dark:bg-zinc-900 px-1.5 py-0.5 rounded border border-[var(--td-component-border)]"
                              >#{{ item.commitId.substring(0, 7) }}</span
                            >
                          </div>
                        </div>
                      </t-timeline-item>
                    </t-timeline>
                  </div>
                </t-collapse-panel>

                <t-collapse-panel value="dependencies">
                  <template #header>
                    <div
                      class="flex items-center gap-2 font-bold text-sm text-zinc-700 dark:text-zinc-300 bg-zinc-50/80 dark:bg-zinc-800/50 p-3 px-4 rounded-xl border border-[var(--td-component-border)] hover:bg-zinc-100 dark:hover:bg-zinc-800 transition-colors mt-2"
                    >
                      <code-icon class="opacity-80" /> 核心依赖 (Dependencies)
                    </div>
                  </template>
                  <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-3 mt-3">
                    <div
                      v-for="dep in dependenciesList"
                      :key="dep.name"
                      class="flex items-center justify-between p-2.5 px-3.5 bg-zinc-50/80 dark:bg-zinc-800/50 border border-[var(--td-component-border)] rounded-lg shadow-sm transition-colors hover:bg-white dark:hover:bg-zinc-800 hover:border-[var(--color-primary)]/30"
                    >
                      <span
                        class="text-xs font-bold text-zinc-700 dark:text-zinc-300 truncate mr-3"
                        :title="dep.name"
                        >{{ dep.name }}</span
                      >
                      <span
                        class="text-[10px] font-mono font-bold px-1.5 py-0.5 rounded bg-zinc-200/50 dark:bg-zinc-700/50 text-[var(--td-text-color-secondary)] shrink-0"
                        >{{ dep.version }}</span
                      >
                    </div>
                  </div>
                </t-collapse-panel>
              </t-collapse>
            </div>
          </template>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped lang="less">
@import '@/style/scrollbar';
@reference "@/style/tailwind/index.css";

/* 首次渲染阶梯滑入动画 */
.list-item-anim {
  animation: slideUp 0.5s cubic-bezier(0.2, 0.8, 0.2, 1) backwards;
}

@keyframes slideUp {
  from {
    opacity: 0;
    transform: translateY(20px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.custom-scrollbar {
  .scrollbar-mixin();
}

:deep(.t-timeline-item__wrapper) {
  margin-left: 0 !important;
}
:deep(.t-timeline-item__label) {
  display: none !important;
}
</style>
