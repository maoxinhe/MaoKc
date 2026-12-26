<script setup lang="ts">
import { computed, onMounted, provide, ref, watch } from 'vue';
import { storeToRefs } from 'pinia';
import { useRoute } from 'vue-router';
import { useSettingStore } from '@/store';

import SettingCom from './setting.vue';
import LayoutHeader from './components/LayoutHeader.vue';
import LayoutContent from './components/LayoutContent.vue';
import LayoutSideNav from './components/LayoutSideNav.vue';

import { prefix } from '@/config/global';
import '@/style/layout.less';
import { useWindowSizeFn } from '@/hooks/event/useWindowSizeFn';
import { headerPluginActionsKey, useHeaderPluginActions } from '@/hooks/useHeaderPluginActions';

import defaultLightBg from '@/assets/bg_light_new.jpg';
import defaultDarkBg from '@/assets/bg_night_new.jpg';
import { LIGHT_BG_CANDIDATES, DARK_BG_CANDIDATES, resolveBackground } from '@/config/backgrounds';
import { useWebpanelStore } from '@/store/modules/webpanel';
import { useUserStore } from '@/store';

const route = useRoute();
const settingStore = useSettingStore();
const userStore = useUserStore();
const webpanelStore = useWebpanelStore();
const setting = storeToRefs(settingStore);
useWindowSizeFn(() => settingStore.updateConfig({ isMobileLayout: window.innerWidth < 480 }), { immediate: true });
const headerPluginActions = useHeaderPluginActions();
provide(headerPluginActionsKey, headerPluginActions);
const { panels, openPanel, closePanel } = headerPluginActions;

const getImageUrl = (fileName: string, defaultImg: string, candidates: typeof LIGHT_BG_CANDIDATES) => {
  const baseUrl = userStore.baseUrl || window.location.origin;
  return resolveBackground(fileName, candidates, defaultImg, baseUrl);
};
const customThemeVars = computed(() => {
  const s = webpanelStore.settings;

  const lightBg = getImageUrl(s.webPanelStyleLightBackground, defaultLightBg, LIGHT_BG_CANDIDATES);
  const darkBg = getImageUrl(s.webPanelStyleDarkBackground, defaultDarkBg, DARK_BG_CANDIDATES);

  return {
    '--bg-img-light': `url('${lightBg}')`,
    '--bg-img-dark': `url('${darkBg}')`,
    '--bg-op-light': s.webPanelStyleLightBackgroundOpacity,
    '--bg-op-dark': s.webPanelStyleDarkBackgroundOpacity,
    '--comp-op-light': s.webPanelStyleLightComponentsOpacity,
    '--comp-op-dark': s.webPanelStyleDarkComponentsOpacity,
    '--term-blur-light': `${s.webpPanelTerminalBlurLight ?? 5}px`,
    '--term-blur-dark': `${s.webpPanelTerminalBlurDark ?? 5}px`,
  };
});

const enableCustomTheme = computed(() => settingStore.enableCustomTheme);

const mainLayoutCls = computed(() => [{ 't-layout--with-sider': settingStore.showSidebar }]);

// 顶栏固定时会脱离文档流，内容需要让出高度，否则首屏卡片会被压在顶栏下面
const headerIsFixed = computed(() => settingStore.showHeader && settingStore.isHeaderFixed);

// 固定顶栏脱离文档流：用真实测量高度给内容让位，避免写死 56px 撑不住两行顶栏而继续压住内容
const headerOffset = ref(0);
const measureHeader = () => {
  if (!headerIsFixed.value) {
    headerOffset.value = 0;
    return;
  }
  // 固定顶栏的真身是内部这个脱离文档流的元素；.t-header 只是占位壳，高度会被压成 0
  const fixedEl = document.querySelector('.maiokc-webpanel-header-menu-fixed') as HTMLElement | null;
  const h = fixedEl ? Math.ceil(fixedEl.getBoundingClientRect().height) : 0;
  headerOffset.value = h > 8 ? h : 56;
};
const contentStyle = computed(() => (headerIsFixed.value ? { paddingTop: `${headerOffset.value}px` } : {}));

onMounted(() => {
  webpanelStore.fetchSettings();
  // 顶栏高度随端(手机/桌面)与用户布局变化，挂载后测量并监听变化
  requestAnimationFrame(measureHeader);
  window.addEventListener('resize', measureHeader);
  const headerEl = document.querySelector('.maiokc-webpanel-header-menu-fixed') || document.querySelector('.t-layout .t-header');
  if (headerEl && 'ResizeObserver' in window) {
    new ResizeObserver(() => measureHeader()).observe(headerEl);
  }
  // 进入主界面后再加载品牌字体分片，登录页保持系统字体、首屏零字体下载
  settingStore.changeFontFamily(settingStore.fontFamily || 'nailao');
});

watch(
  () => route.path,
  () => {
    document.querySelector(`.${prefix}-layout`)?.scrollTo({ top: 0, behavior: 'smooth' });
    requestAnimationFrame(measureHeader);
  },
);
</script>

<template>
  <div
    class="global-layout-bg"
    :class="{ 'custom-theme-enabled': enableCustomTheme, 'header-fixed': headerIsFixed }"
    :style="customThemeVars"
  >
    <!-- 注入终端开启背景美化后的毛玻璃 不会被lightningcss干掉喵 -->
    <component :is="'style'" v-if="enableCustomTheme">
      .global-layout-bg.custom-theme-enabled .terminal-wrapper {
      backdrop-filter: blur(var(--term-blur-light)) !important;
      -webkit-backdrop-filter: blur(var(--term-blur-light)) !important;
      }
      html[theme-mode='dark'] .global-layout-bg.custom-theme-enabled .terminal-wrapper,
      .global-layout-bg.custom-theme-enabled.dark .terminal-wrapper {
      backdrop-filter: blur(var(--term-blur-dark)) !important;
      -webkit-backdrop-filter: blur(var(--term-blur-dark)) !important;
      }
    </component>
    <template v-if="setting.effectiveLayout.value === 'side'">
      <t-layout key="side" :class="mainLayoutCls">
        <t-aside><layout-side-nav /></t-aside>
        <t-layout>
          <t-header><layout-header /></t-header>
          <t-content :style="contentStyle"><layout-content /></t-content>
        </t-layout>
      </t-layout>
    </template>

    <template v-else>
      <t-layout key="no-side">
        <t-header><layout-header /> </t-header>
        <t-layout :class="mainLayoutCls" :style="contentStyle">
          <layout-side-nav />
          <layout-content />
        </t-layout>
      </t-layout>
    </template>
    <setting-com />
    <teleport to="body">
      <component
        :is="panel.component"
        v-for="panel in panels"
        :key="panel.key"
        :visible="openPanel === panel"
        @update:visible="!$event && closePanel(panel)"
      />
    </teleport>
  </div>
</template>

<style lang="less" scoped>
.header-offset {
  padding-top: var(--td-comp-size-xxxl);
}

@media (max-width: 480px) {
  .header-offset {
    padding-top: 56px;
  }
}

.global-layout-bg {
  width: 100%;
  min-height: 100vh;
  position: relative;
  z-index: 1;
  background-color: var(--td-bg-color-page);
  transition: background-color 0.3s ease;
}

body .global-layout-bg.custom-theme-enabled,
.global-layout-bg.custom-theme-enabled {
  color: var(--td-text-color-primary);
  --current-comp-op: var(--comp-op-light);

  &::before {
    content: '';
    position: fixed;
    top: 0;
    left: 0;
    width: 100%;
    height: 100%;
    z-index: -1;
    background-repeat: no-repeat;
    background-position: center center;
    background-size: cover;
    background-image: var(--bg-img-light);
    opacity: var(--bg-op-light);
    transition: background-image 0.3s ease, opacity 0.3s ease;
  }

  &.dark::before {
    background-image: var(--bg-img-dark) !important;
    opacity: var(--bg-op-dark) !important;
  }

  // 布局透明
  :deep(.t-layout),
  :deep(.t-layout__content),
  :deep(.t-content),
  :deep(.t-layout__header),
  :deep(.t-header),
  :deep(.t-layout__sider),
  :deep(.t-aside) {
    background: transparent !important;
    border: none !important;
    box-shadow: none !important;
  }

  // 清除内部背景
  :deep(.t-menu),
  :deep(.t-head-menu),
  :deep(.t-default-menu),
  :deep(.t-default-menu__inner),
  :deep(.t-head-menu__inner),
  :deep(.t-menu__scroll),
  :deep(.maiokc-webpanel-side-nav),
  :deep(.maiokc-webpanel-header-layout),
  :deep(.t-card__header),
  :deep(.t-card__footer),
  :deep(.t-card__body) {
    background: transparent !important;
    box-shadow: none !important;
    --td-bg-color-container: transparent !important;
    --td-bg-color-secondarycontainer: color-mix(
      in srgb,
      var(--td-bg-color-container-hover) calc(var(--current-comp-op) * 100%),
      transparent
    ) !important;
    --td-component-stroke: transparent !important;
    --td-gray-color-13: transparent !important;
  }

  :deep(.t-menu--dark) {
    background: transparent !important;
    --td-bg-color-container: transparent !important;
  }

  // 恢复单选框组件背景变量，防止滑块变透明
  :deep(.t-radio-group) {
    --td-bg-color-container: #ffffff !important;
  }
  &.dark {
    :deep(.t-radio-group) {
      --td-bg-color-container: #3f3f46 !important;
    }
  }

  // 白天组件样式
  :deep(.t-card),
  :deep(.design-card),
  :deep(.t-textarea__inner),
  :deep(.t-input-number),
  :deep(.t-input) {
    background-color: rgba(255, 255, 255, var(--comp-op-light)) !important;
    border-color: rgba(255, 255, 255, 0.3) !important;

    backdrop-filter: none !important;
    -webkit-backdrop-filter: none !important;
    transition: background-color 0.3s, border-color 0.3s;
  }

  :deep(.t-input),
  :deep(.t-textarea__inner),
  :deep(.t-input-number) {
    border-color: var(--td-component-border) !important;
  }

  // 终端
  :deep(.terminal-wrapper) {
    background-color: rgba(255, 255, 255, var(--comp-op-light)) !important;
    border: 1px solid rgba(255, 255, 255, 0.3) !important;
  }

  // 黑夜组件样式
  &.dark {
    --current-comp-op: var(--comp-op-dark);

    :deep(.design-card),
    :deep(.t-card) {
      background-color: rgba(20, 20, 20, var(--comp-op-dark)) !important;
      border-color: rgba(255, 255, 255, 0.08) !important;
    }

    :deep(.t-input),
    :deep(.t-textarea__inner),
    :deep(.t-input-number) {
      background-color: transparent !important;
      border-color: var(--td-component-border) !important;
    }

    // 终端
    :deep(.terminal-wrapper) {
      background-color: rgba(20, 20, 20, var(--comp-op-dark)) !important;
      border: 1px solid rgba(255, 255, 255, 0.08) !important;
      --td-component-stroke: rgba(255, 255, 255, 0.1) !important;
    }
  }

  :deep(.md-editor-preview blockquote) {
    background-color: color-mix(in srgb, var(--md-theme-quote-bg-color), transparent 80%) !important;
  }
}

:global(html[theme-mode='dark']),
:global(html.dark) {
  border: 0 !important;
  outline: none !important;
}
// 固定顶栏已经脱离文档流，外层 .t-header 只是占位壳。
// 不再让它自带高度占位，改由内容的 paddingTop（= 顶栏真实高度）精确让位，避免顶部多出一大块空白。
.global-layout-bg.header-fixed {
  :deep(.t-header),
  :deep(.t-layout__header) {
    height: 0 !important;
    min-height: 0 !important;
    padding-top: 0 !important;
    padding-bottom: 0 !important;
    margin: 0 !important;
    overflow: visible !important;
  }
}
</style>
