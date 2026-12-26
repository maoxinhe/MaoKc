<script setup lang="ts">
import { ref, onMounted, watch } from 'vue';
import { Loading as TLoading, Icon as TIcon } from 'tdesign-vue-next';
import { CLOUD_BASE } from '@/api/mslapi/cloud';
import { MdPreview, type Themes } from 'md-editor-v3';
import 'md-editor-v3/lib/preview.css';
import { useDark } from '@vueuse/core';

const loading = ref(true);
const notice = ref('');

// 暗黑模式逻辑
const isDark = useDark();
const mdTheme = ref(isDark.value ? 'dark' : 'light');
watch(isDark, () => {
  mdTheme.value = isDark.value ? 'dark' : 'light';
});

async function fetchAnnouncement() {
  loading.value = true;
  const fallbackMarkdown = '## 暂无公告\n- 欢迎使用猫慧云。';

  // 公告优先取公开仓库 raw 静态文件，不可达时回落面板内置的同名文件（运维可直接替换）
  const sources = [
    `${CLOUD_BASE.raw}/MaioKc.WebPanel/public/announcement.md`,
    `/announcement.md?t=${Date.now()}`,
  ];
  // 云端尚未更新的上游占位公告不采用（匹配旧版团队标识、上游域名与赞助外链）
  const staleMarkdown = /MSLX|MSLTeam|mslmc\.cn|xiaoyululu|afdian|爱发电/i;

  notice.value = '';
  for (const url of sources) {
    // 每个来源最多等 3 秒，避免公告源不可达时一直转圈
    const controller = new AbortController();
    const timer = window.setTimeout(() => controller.abort(), 3000);
    try {
      const res = await fetch(url, { cache: 'no-store', signal: controller.signal });
      if (!res.ok) continue;
      const contentType = res.headers.get('content-type') || '';
      // SPA 回退会把未命中的路径返回 index.html，这里直接丢弃 HTML，避免把页面源码当公告渲染
      if (/text\/html/i.test(contentType)) continue;
      const text = (await res.text()).trim();
      if (text && !text.startsWith('<') && !staleMarkdown.test(text)) {
        notice.value = text;
        break;
      }
    } catch (err) {
      console.error('获取公告失败:', url, err);
    } finally {
      window.clearTimeout(timer);
    }
  }

  if (!notice.value) notice.value = fallbackMarkdown;
  loading.value = false;
}

onMounted(() => {
  fetchAnnouncement();
});

const handleMdClick = (e: MouseEvent) => {
  const target = e.target as HTMLElement;
  const a = target.closest('a');
  if (a && a.href) {
    e.preventDefault();
    window.open(a.href, '_blank');
  }
};
</script>

<template>
  <div class="design-card w-full bg-white dark:bg-zinc-800 rounded-2xl border border-[var(--td-component-border)] shadow-sm transition-all duration-300 flex flex-col relative overflow-hidden">

    <div class="flex items-center gap-2 p-5 sm:px-6 pb-4  dark:border-zinc-700/50 text-left">
      <t-icon name="system-messages" class="text-[var(--color-primary)] text-lg" />
      <h3 class="text-[16px] font-bold text-[var(--td-text-color-primary)] m-0">系统公告</h3>
    </div>

    <div class="p-5 sm:px-6 text-left w-full min-h-[150px]">
      <t-loading :loading="loading" text="加载中..." size="small" class="w-full">
        <div class="w-full overflow-y-auto custom-scrollbar" @click="handleMdClick">
          <md-preview
            editor-id="announcement-preview"
            :model-value="notice"
            :theme="mdTheme as Themes"
            :no-katex="true"
            :no-mermaid="true"
            :no-echarts="true"
            class="custom-md-preview bg-transparent text-left !p-0"
          />
        </div>
      </t-loading>
    </div>

  </div>
</template>

<style scoped lang="less">
@reference "@/style/tailwind/index.css";

// 自定义滚动条样式
.custom-scrollbar {
  &::-webkit-scrollbar {
    width: 6px;
  }
  &::-webkit-scrollbar-thumb {
  @apply bg-zinc-300 dark:bg-zinc-600 rounded-full;
  }
}

// ================= Markdown 组件样式 =================

// 强制背景透明与左对齐
:deep(.custom-md-preview) {
  --md-bk-color: transparent !important;
  --md-color: inherit !important;
  text-align: left !important;
}

// 覆盖MD编辑器链接颜色，使用主题色
:deep(.md-editor-preview a) {
  color: var(--color-primary);
  text-decoration: none;
  &:hover {
    text-decoration: underline;
  }
}

// 覆盖行内代码块颜色，采用微透明质感
:deep(.md-editor-preview code:not([class*="language-"])) {
  color: var(--color-primary);
  background-color: color-mix(in srgb, var(--color-primary), transparent 90%);
  border-radius: 4px;
  padding: 2px 4px;
}

:deep(.md-editor-preview blockquote){
  background: none;
}

// 引用块左边框颜色
:deep(.md-editor div.default-theme) {
  --md-theme-quote-border: 4px solid var(--color-primary);
}

// 颜色模式适配，跟随外层文字颜色
:deep(.md-editor-preview) {
  --md-color: inherit !important;
}

:deep(.md-editor-preview table tr:nth-child(2n)){
  background-color: transparent;
}


:deep(.md-editor-preview table tr:nth-child(n)){
  background-color: transparent;
}
</style>
