<script setup lang="ts">
import {
  UploadIcon,
} from 'tdesign-icons-vue-next';
import { useWebpanelStore } from '@/store/modules/webpanel';
import { LIGHT_BG_CANDIDATES, DARK_BG_CANDIDATES } from '@/config/backgrounds';

const webpanelStore = useWebpanelStore();
const settings = webpanelStore.settings;

// 上传背景
const handleFileUpload = async (
  files: any,
  targetField: 'webPanelStyleLightBackground' | 'webPanelStyleDarkBackground',
) => {
  const rawFile = files[0]?.raw || files.raw;
  if (!rawFile) return;

  const fileName = await webpanelStore.uploadImage(rawFile);
  if (fileName) {
    webpanelStore.settings[targetField] = fileName;
  }
};
</script>

<template>
  <div class="design-card list-item-anim relative flex flex-col bg-[var(--td-bg-color-container)]/80 rounded-2xl border border-[var(--td-component-border)] shadow-sm transition-all duration-300">

    <t-loading :loading="webpanelStore.loading" show-overlay>
      <div class="p-5 sm:p-6 sm:px-8">

        <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-4 mb-6 pb-4 border-b border-dashed border-zinc-200/70 dark:border-zinc-700/60">
          <div class="flex items-center gap-3">
            <div class="w-1.5 h-6 bg-[var(--color-primary)] rounded-full shadow-[0_0_8px_var(--color-primary-light)] opacity-90"></div>
            <div class="flex flex-col">
              <h2 class="text-lg font-bold text-[var(--td-text-color-primary)] m-0 leading-none tracking-tight">面板自定义样式</h2>
              <span class="text-[11px] sm:text-xs text-amber-600/80 dark:text-amber-500/80 mt-1.5 font-medium">背景图相关的样式需要在面板左上角的样式面板中启用背景美化才会生效哦！</span>
            </div>
          </div>
        </div>

        <t-form :data="webpanelStore.settings" label-align="top" @submit="webpanelStore.saveSettings">

          <div class="flex items-center gap-3 mt-2 mb-6">
            <span class="text-xs font-extrabold text-[var(--td-text-color-secondary)] uppercase tracking-widest">背景图片设置</span>
            <div class="h-px bg-zinc-200/60 dark:bg-zinc-700/60 flex-1"></div>
          </div>

          <t-form-item label="浅色背景">
            <template #help><span class="text-[11px] font-medium text-[var(--td-text-color-secondary)] mt-1 inline-block">留空则使用默认的背景图哦～</span></template>
            <t-input
              v-model="webpanelStore.settings.webPanelStyleLightBackground"
              placeholder="输入完整 URL 地址或者在右边上传图片"
              class="!w-full"
            >
              <template #suffix>
                <t-upload
                  theme="custom"
                  action=""
                  :auto-upload="false"
                  :show-file-list="false"
                  accept="image/png, image/jpeg, image/webp"
                  @change="(val) => handleFileUpload(val, 'webPanelStyleLightBackground')"
                >
                  <t-button variant="text" shape="square" class="hover:!bg-[var(--color-primary)]/10 hover:!text-[var(--color-primary)] !h-auto !w-auto !p-1.5 !rounded-md transition-colors" title="上传本地图片">
                    <upload-icon />
                  </t-button>
                </t-upload>
              </template>
            </t-input>
            <div class="bg-candidate-grid">
              <button
                v-for="candidate in LIGHT_BG_CANDIDATES"
                :key="candidate.key"
                type="button"
                class="bg-candidate"
                :class="{ 'is-active': settings.webPanelStyleLightBackground === candidate.key }"
                :title="candidate.name"
                @click="settings.webPanelStyleLightBackground = candidate.key"
              >
                <img :src="candidate.url" :alt="candidate.name" />
                <span class="bg-candidate-name">{{ candidate.name }}</span>
              </button>
            </div>
          </t-form-item>

          <t-form-item label="深色背景">
            <t-input
              v-model="webpanelStore.settings.webPanelStyleDarkBackground"
              placeholder="输入完整 URL 地址或者在右边上传图片"
              class="!w-full"
            >
              <template #suffix>
                <t-upload
                  theme="custom"
                  :auto-upload="false"
                  :show-file-list="false"
                  accept="image/png, image/jpeg, image/webp"
                  @change="(val) => handleFileUpload(val, 'webPanelStyleDarkBackground')"
                >
                  <t-button variant="text" shape="square" class="hover:!bg-[var(--color-primary)]/10 hover:!text-[var(--color-primary)] !h-auto !w-auto !p-1.5 !rounded-md transition-colors" title="上传本地图片">
                    <upload-icon />
                  </t-button>
                </t-upload>
              </template>
            </t-input>
            <div class="bg-candidate-grid">
              <button
                v-for="candidate in DARK_BG_CANDIDATES"
                :key="candidate.key"
                type="button"
                class="bg-candidate"
                :class="{ 'is-active': settings.webPanelStyleDarkBackground === candidate.key }"
                :title="candidate.name"
                @click="settings.webPanelStyleDarkBackground = candidate.key"
              >
                <img :src="candidate.url" :alt="candidate.name" />
                <span class="bg-candidate-name">{{ candidate.name }}</span>
              </button>
            </div>
          </t-form-item>

          <div class="flex items-center gap-3 mt-8 mb-6">
            <span class="text-xs font-extrabold text-[var(--td-text-color-secondary)] uppercase tracking-widest">透明度调整 (0.1 - 1.0)</span>
            <div class="h-px bg-zinc-200/60 dark:bg-zinc-700/60 flex-1"></div>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-x-10 gap-y-2">
            <t-form-item label="浅色背景透明度">
              <t-slider
                v-model="webpanelStore.settings.webPanelStyleLightBackgroundOpacity"
                :min="0.1" :max="1" :step="0.01"
                :tooltip-props="{ theme: 'light' }"
              />
            </t-form-item>
            <t-form-item label="浅色组件透明度">
              <t-slider
                v-model="webpanelStore.settings.webPanelStyleLightComponentsOpacity"
                :min="0.1" :max="1" :step="0.01"
                :tooltip-props="{ theme: 'light' }"
              />
            </t-form-item>
            <t-form-item label="深色背景透明度">
              <t-slider
                v-model="webpanelStore.settings.webPanelStyleDarkBackgroundOpacity"
                :min="0.1" :max="1" :step="0.01"
              />
            </t-form-item>
            <t-form-item label="深色组件透明度">
              <t-slider
                v-model="webpanelStore.settings.webPanelStyleDarkComponentsOpacity"
                :min="0.1" :max="1" :step="0.01"
              />
            </t-form-item>
          </div>

          <div class="flex items-center gap-3 mt-8 mb-6">
            <span class="text-xs font-extrabold text-[var(--td-text-color-secondary)] uppercase tracking-widest">终端设置 (毛玻璃强度/染色设置)</span>
            <div class="h-px bg-zinc-200/60 dark:bg-zinc-700/60 flex-1"></div>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-x-10 gap-y-4">
            <t-form-item label="浅色模式模糊度">
              <t-slider
                v-model="webpanelStore.settings.webpPanelTerminalBlurLight"
                :min="0" :max="50" :step="1"
                :input-number-props="{ theme: 'column', style: 'width: 65px' } as any"
              >
                <template #label="{ value }"> {{ value }}px </template>
              </t-slider>
            </t-form-item>

            <t-form-item label="深色模式模糊度">
              <t-slider
                v-model="webpanelStore.settings.webpPanelTerminalBlurDark"
                :min="0" :max="50" :step="1"
                :input-number-props="{ theme: 'column', style: 'width: 65px' } as any"
              >
                <template #label="{ value }"> {{ value }}px </template>
              </t-slider>
            </t-form-item>

            <t-form-item label="日志染色等级">
              <div class="flex items-center gap-3 w-full">
                <t-select v-model="webpanelStore.settings.webPanelColorizeLogLevel" class="!flex-1 sm:!flex-none sm:!w-48">
                  <t-option label="不染色" :value="0" />
                  <t-option label="简约染色" :value="1" />
                  <t-option label="增强染色" :value="2" />
                </t-select>
              </div>
            </t-form-item>
          </div>

          <div class="mt-8 pt-5 border-t border-dashed border-zinc-200/70 dark:border-zinc-700/60">
            <t-button theme="primary" type="submit" :loading="webpanelStore.submitLoading" class="!h-10 !w-full sm:!w-auto sm:!px-10 !font-bold tracking-widest !rounded-xl shadow-md shadow-[var(--color-primary-light)]/40 hover:shadow-[var(--color-primary-light)]/60 transition-shadow">
              应用样式设置
            </t-button>
          </div>

        </t-form>
      </div>
    </t-loading>
  </div>
</template>

<style scoped>
@reference "@/style/tailwind/index.css";

/* 首次渲染阶梯滑入动画 */
.list-item-anim {
  animation: slideUp 0.4s cubic-bezier(0.2, 0.8, 0.2, 1) backwards;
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


:deep(.t-input__suffix) {
  @apply !flex !items-center;
}
:deep(.t-upload) {
  @apply !w-auto !inline-flex !align-middle;
}
:deep(.t-upload__content) {
  @apply !flex;
}
:deep(.t-upload__tips) {
  @apply !hidden;
}

/* 内置背景候选缩略图 */
.bg-candidate-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(120px, 1fr));
  gap: 12px;
  margin-top: 10px;
}

.bg-candidate {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  gap: 6px;
  padding: 6px;
  border-radius: 14px;
  border: 1px solid var(--td-component-border);
  background: var(--td-bg-color-container);
  cursor: pointer;
  transition: border-color 0.2s ease, box-shadow 0.2s ease, transform 0.2s ease;
}

.bg-candidate:hover {
  transform: translateY(-1px);
  border-color: var(--color-primary);
}

.bg-candidate.is-active {
  border-color: var(--color-primary);
  box-shadow: 0 0 0 2px var(--color-primary-light);
}

.bg-candidate img {
  width: 100%;
  height: 64px;
  object-fit: cover;
  border-radius: 10px;
  display: block;
}

.bg-candidate-name {
  font-size: 11px;
  line-height: 1.2;
  color: var(--td-text-color-secondary);
  text-align: center;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.bg-candidate.is-active .bg-candidate-name {
  color: var(--color-primary);
  font-weight: 600;
}
</style>
