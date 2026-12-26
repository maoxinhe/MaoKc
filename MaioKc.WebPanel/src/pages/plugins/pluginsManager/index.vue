<script setup lang="ts">
import { getPageNodeId } from '@/utils/nodeTarget';
const targetNodeId = getPageNodeId();
import { ref } from 'vue';
import { AppIcon, RefreshIcon, UploadIcon } from 'tdesign-icons-vue-next';
import { MessagePlugin } from 'tdesign-vue-next';
import { postUploadLocalPlugin } from '@/api/plugins';

import InstalledPlugins from './components/InstalledPlugins.vue';
import FileUploader from '@/pages/instance/files/components/FileUploader.vue';
import { pluginStateChanged } from '@/utils/pluginManager';

const showUploadDialog = ref(false);

const installedRef = ref<InstanceType<typeof InstalledPlugins> | null>(null);

const triggerRefresh = () => {
  if (installedRef.value) installedRef.value.getList();
};

const handleRefreshPage = () => {
  window.location.reload();
};

const handlePluginUpload = async (uploadId: string, task: any) => {
  await postUploadLocalPlugin(uploadId, task.file?.name || task.name, task.nodeId || targetNodeId);
};

const onUploadSuccess = () => {
  MessagePlugin.success('本地插件上传并热重载成功！');
  triggerRefresh();
  pluginStateChanged.value = true;
};
</script>

<template>
  <div class="mx-auto flex flex-col gap-5 text-[var(--td-text-color-primary)] pb-5">
    <transition name="fade">
      <t-alert v-if="pluginStateChanged" theme="warning" class="!rounded-xl shadow-sm border border-yellow-500/20">
        <template #message>
          <div class="flex items-center gap-4 w-full">
            <span class="flex-1 text-sm font-medium">插件状态已发生更改，请刷新页面以完整应用页面元素的变更。</span>
            <t-button size="small" theme="primary" variant="base" @click="handleRefreshPage">
              <template #icon><refresh-icon /></template>
              立即刷新
            </t-button>
          </div>
        </template>
      </t-alert>
    </transition>
    <div
      class="design-card flex flex-col xl:flex-row xl:items-center justify-between gap-5 p-5 bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm text-left transition-all"
    >
      <div class="flex flex-col gap-1.5 items-start">
        <h2 class="text-lg font-bold tracking-tight text-[var(--td-text-color-primary)] m-0">插件管理</h2>
        <div class="leading-relaxed text-sm text-[var(--td-text-color-secondary)] m-0">
          本地插件存放于
          <code
            class="bg-blue-100/60 dark:bg-blue-800/60 px-1.5 py-0.5 rounded text-xs mx-1 font-mono font-bold text-blue-600 dark:text-blue-300"
            >DaemonData/Plugins</code
          >
          目录，支持上传本地 .dll 热插拔与即时重载，无需联网获取。
        </div>
      </div>

      <div class="flex items-center gap-3 flex-wrap">
        <t-button variant="dashed" class="!rounded-xl" @click="triggerRefresh">
          <template #icon><refresh-icon /></template>
          刷新列表
        </t-button>

        <t-button theme="primary" variant="base" class="!rounded-xl" @click="showUploadDialog = true">
          <template #icon><upload-icon /></template>
          上传本地插件
        </t-button>
      </div>
    </div>

    <transition name="fade" mode="out-in">
      <keep-alive>
        <installed-plugins ref="installedRef" @upload-plugin="showUploadDialog = true" />
      </keep-alive>
    </transition>

    <file-uploader
      v-model:visible="showUploadDialog"
      title="上传本地插件"
      accept=".dll"
      :allow-folder="false"
      :custom-upload-handler="handlePluginUpload"
      @success="onUploadSuccess"
    />
  </div>
</template>

<style scoped>
@reference "@/style/tailwind/index.css";
.fade-enter-active,
.fade-leave-active {
  transition:
    opacity 0.2s ease,
    transform 0.2s ease;
}
.fade-enter-from,
.fade-leave-to {
  opacity: 0;
  transform: translateY(10px);
}
:deep(.t-radio-button) {
  border: none !important;
}
:deep(.t-radio-button.t-is-checked) {
  background-color: var(--td-bg-color-container) !important;
  box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
}
</style>
