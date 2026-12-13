<script setup lang="ts">
import { computed, onMounted, onUnmounted } from 'vue';
import { useSettingStore, useWebpanelStore } from '@/store';

const store = useSettingStore();
const webpanelStore = useWebpanelStore();

const mode = computed(() => store.displayMode);

// 监听主题变化的对象
const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');

// handle变更主题
const handleSystemChange = (e: MediaQueryListEvent) => {
  store.setSystemTheme(e.matches ? 'dark' : 'light');
};

onMounted(() => {
  // 挂载监听
  mediaQuery.addEventListener('change', handleSystemChange);

  // 初始化校准
  store.setSystemTheme(mediaQuery.matches ? 'dark' : 'light');
  if (!store.isThemeCustomized && webpanelStore.settings.webPanelDefaultThemeMode) {
    store.applyDefaultTheme(webpanelStore.settings);
  }
  store.changeMode(store.mode as 'dark' | 'light' | 'auto');
  store.changeFontFamily(store.fontFamily || 'nailao');
});

onUnmounted(() => {
  mediaQuery.removeEventListener('change', handleSystemChange);
});
</script>

<template>
  <router-view :class="[mode]" />
</template>

<style lang="less" scoped>
#nprogress .bar {
  background: var(--td-brand-color) !important;
}
</style>
