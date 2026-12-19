<script setup lang="ts">
import { computed, ref } from 'vue';
import { MessagePlugin } from 'tdesign-vue-next';
import {
  inspectMigration,
  importMigration,
  type MigrationInspectItem,
  type MigrationImportResult,
} from '@/api/instance';
import { useInstanceListStore } from '@/store';

const instanceStore = useInstanceListStore();

const sourceType = ref<'dataDir' | 'instanceDir'>('dataDir');
const oldDataDir = ref('');
const oldInstanceDir = ref('');
const copyFiles = ref(false);

const inspecting = ref(false);
const importing = ref(false);
const report = ref<{ message: string; items: MigrationInspectItem[] } | null>(null);
const selected = ref<Set<number>>(new Set());
const results = ref<MigrationImportResult[] | null>(null);

const hasItems = computed(() => (report.value?.items?.length ?? 0) > 0);
const allChecked = computed(
  () => hasItems.value && report.value!.items.every((item) => selected.value.has(item.sourceId)),
);

function toggleAll() {
  if (allChecked.value) {
    selected.value.clear();
  } else {
    report.value?.items.forEach((item) => selected.value.add(item.sourceId));
  }
  selected.value = new Set(selected.value);
}

function toggleOne(id: number) {
  if (selected.value.has(id)) selected.value.delete(id);
  else selected.value.add(id);
  selected.value = new Set(selected.value);
}

async function handleInspect() {
  results.value = null;
  selected.value.clear();
  const payload =
    sourceType.value === 'instanceDir'
      ? { oldInstanceDir: oldInstanceDir.value.trim() }
      : { oldDataDir: oldDataDir.value.trim() };

  if (!payload.oldDataDir && !payload.oldInstanceDir) {
    MessagePlugin.warning('请先填写旧面板数据目录或实例目录的绝对路径');
    return;
  }

  inspecting.value = true;
  try {
    const res = await inspectMigration(payload);
    report.value = res;
    if (!hasItems.value) {
      MessagePlugin.warning(res.message || '未在该目录下找到可迁移的实例');
    } else {
      MessagePlugin.success(`预检完成，共 ${res.items.length} 个实例`);
    }
  } catch (e: any) {
    report.value = null;
    MessagePlugin.error('预检失败：' + (e?.message ?? e));
  } finally {
    inspecting.value = false;
  }
}

async function handleImport() {
  if (selected.value.size === 0) {
    MessagePlugin.warning('请先勾选要导入的实例');
    return;
  }
  importing.value = true;
  results.value = null;
  try {
    const res = await importMigration({
      oldDataDir: sourceType.value === 'dataDir' ? oldDataDir.value.trim() : undefined,
      oldInstanceDir: sourceType.value === 'instanceDir' ? oldInstanceDir.value.trim() : undefined,
      sourceIds: Array.from(selected.value),
      copyFiles: copyFiles.value,
    });
    results.value = res;
    const imported = res.filter((r) => r.status === 'imported').length;
    if (imported > 0) {
      MessagePlugin.success(`已迁移 ${imported} 个实例`);
      await instanceStore.refreshInstanceList();
    } else {
      MessagePlugin.warning('本次没有成功迁移的实例，请查看下方结果');
    }
  } catch (e: any) {
    MessagePlugin.error('迁移失败：' + (e?.message ?? e));
  } finally {
    importing.value = false;
  }
}

function statusTag(status: MigrationImportResult['status']) {
  if (status === 'imported') return 'success';
  if (status === 'skipped') return 'warning';
  return 'danger';
}
</script>

<template>
  <div class="mx-auto pb-6 text-[var(--td-text-color-primary)]">
    <div
      class="design-card bg-[var(--td-bg-color-container)]/80 rounded-3xl border border-[var(--td-component-border)] shadow-sm p-6 sm:p-8 transition-all duration-300 flex flex-col gap-6"
    >
      <t-alert theme="info" title="从上游面板迁移实例" class="!mb-0">
        读取旧面板的实例清单与世界存档，保留原实例文件原位接管；已下线的隧道、容器、皮肤站等配置不会迁移。
        默认原位引用旧目录，勾选「复制文件」才会把实例目录复制到新面板数据目录下。
      </t-alert>

      <div class="flex flex-col gap-4">
        <t-radio-group v-model="sourceType" variant="default-filled" size="small">
          <t-radio-button value="dataDir">旧面板数据目录（含实例清单）</t-radio-button>
          <t-radio-button value="instanceDir">单个实例目录（裸目录）</t-radio-button>
        </t-radio-group>

        <t-input
          v-if="sourceType === 'dataDir'"
          v-model="oldDataDir"
          label="数据目录"
          placeholder="例如 /opt/mslx/DaemonData 或旧面板配置所在目录"
          clearable
        />
        <t-input
          v-else
          v-model="oldInstanceDir"
          label="实例目录"
          placeholder="例如 /opt/mslx/Servers/我的服务器"
          clearable
        />

        <div class="flex items-center gap-6">
          <t-checkbox v-model="copyFiles">复制实例文件到新面板目录（默认原位接管）</t-checkbox>
          <t-button theme="primary" :loading="inspecting" @click="handleInspect">预检实例</t-button>
        </div>
      </div>

      <div v-if="report" class="flex flex-col gap-3">
        <div class="flex items-center justify-between">
          <span class="text-sm font-medium">
            可迁移实例（{{ report.items.length }}）
          </span>
          <t-checkbox v-if="hasItems" :checked="allChecked" @change="toggleAll">全选</t-checkbox>
        </div>

        <div v-if="!hasItems" class="text-sm text-[var(--td-text-color-secondary)]">
          {{ report.message || '未找到可迁移实例' }}
        </div>

        <div v-for="item in report.items" :key="item.sourceId" class="design-card border border-[var(--td-component-border)] rounded-2xl p-4 flex flex-col gap-3">
          <div class="flex items-start gap-3">
            <t-checkbox :checked="selected.has(item.sourceId)" @change="toggleOne(item.sourceId)" />
            <div class="flex-1 min-w-0">
              <div class="flex items-center gap-2 flex-wrap">
                <span class="font-medium truncate">{{ item.name }}</span>
                <t-tag theme="primary" size="small" variant="light">
                  {{ item.launchMode === 'custom' ? '自定义脚本' : 'Java 启动' }}
                </t-tag>
                <t-tag v-if="item.baseExists" theme="success" size="small" variant="light">目录就位</t-tag>
                <t-tag v-else theme="danger" size="small" variant="light">目录缺失</t-tag>
                <t-tag v-if="item.coreExists" theme="success" size="small" variant="light">核心就位</t-tag>
                <t-tag v-else-if="item.core" theme="warning" size="small" variant="light">核心待确认</t-tag>
                <t-tag v-if="item.javaOk" theme="success" size="small" variant="light">Java 可用</t-tag>
                <t-tag v-else theme="warning" size="small" variant="light">Java 待选</t-tag>
                <t-tag v-if="item.worldExists" theme="success" size="small" variant="light">世界存档</t-tag>
                <t-tag v-else theme="warning" size="small" variant="light">存档待确认</t-tag>
                <t-tag v-if="item.autoRestart" theme="success" size="small" variant="light">崩溃自动重启</t-tag>
                <t-tag v-if="item.forceAutoRestart" theme="success" size="small" variant="light">强制保活</t-tag>
              </div>
              <div v-if="item.base" class="text-xs text-[var(--td-text-color-secondary)] mt-1 break-all">{{ item.base }}</div>
              <div v-if="item.args" class="text-xs text-[var(--td-text-color-secondary)] mt-1 break-all">启动命令：{{ item.args }}</div>
              <div v-if="item.scriptFiles?.length" class="text-xs text-[var(--td-text-color-secondary)] mt-1">
                脚本/参数文件：{{ item.scriptFiles.join('、') }}
              </div>
              <div v-if="item.guardFiles?.length" class="text-xs text-[var(--td-text-color-secondary)] mt-1">
                守护/补丁载体：{{ item.guardFiles.join('、') }}
              </div>
              <div v-if="item.externalGuardRefs?.length" class="text-xs text-[var(--td-warning-color)] mt-1">
                目录外进程/文件需手动保留：{{ item.externalGuardRefs.join('、') }}
              </div>
              <div v-if="item.removedKeys?.length" class="text-xs text-[var(--td-text-color-secondary)] mt-1">
                已忽略下线模块：{{ item.removedKeys.join('、') }}
              </div>
              <ul v-if="item.warnings?.length" class="mt-1.5 flex flex-col gap-0.5">
                <li v-for="(w, i) in item.warnings" :key="i" class="text-xs text-[var(--td-warning-color)]">· {{ w }}</li>
              </ul>
            </div>
          </div>
        </div>

        <div v-if="hasItems" class="flex items-center gap-3">
          <t-button theme="primary" :loading="importing" :disabled="selected.size === 0" @click="handleImport">
            导入选中（{{ selected.size }}）
          </t-button>
          <span class="text-xs text-[var(--td-text-color-secondary)]">
            未勾选的实例不会被登记，原目录文件保持不变
          </span>
        </div>
      </div>

      <div v-if="results" class="flex flex-col gap-3">
        <h3 class="text-sm font-medium m-0">迁移结果</h3>
        <div
          v-for="r in results"
          :key="`${r.sourceId}-${r.name}`"
          class="design-card border border-[var(--td-component-border)] rounded-2xl px-4 py-3 flex items-center gap-3"
        >
          <t-tag :theme="statusTag(r.status)" size="small" variant="light">
            {{ r.status === 'imported' ? '已导入' : r.status === 'skipped' ? '已跳过' : '失败' }}
          </t-tag>
          <span class="font-medium">{{ r.name }}</span>
          <span class="text-xs text-[var(--td-text-color-secondary)] break-all">{{ r.message }}</span>
        </div>
      </div>
    </div>
  </div>
</template>
