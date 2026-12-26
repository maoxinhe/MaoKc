#!/usr/bin/env python3
"""把内置中文字体按 unicode-range 切成分片，浏览器只下载当前页面真正用到的字。

用法：
    python3 scripts/build-font-shards.py

输入：public/fonts/maioKc-<name>.woff2（原始整包字体，字符集保持完整）
输出：
    public/fonts/maioKc-<name>/shard-XX.woff2     分片字体
    public/fonts/maioKc-<name>.css                带 unicode-range 的 @font-face 集合

分片顺序按「界面用字频率」优先：dist 里出现次数多的字排在前面，保证首屏只需拉 1~2 个分片。
"""
import collections
import glob
import os
import subprocess
import sys

from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT_DIR = os.path.join(ROOT, 'public', 'fonts')
SHARD_SIZE = 700
FONTS = [
    ('nailao', 'MaioKcNaiLao'),
    ('cheese', 'MaioKcCheese'),
]
CJK_START, CJK_END = 0x4E00, 0x9FFF

# 每页必须能显示的基本拉丁 / 标点，永远放进第一个分片
BASE_RANGES = [
    (0x0020, 0x007E),  # ASCII
    (0x00A0, 0x00FF),  # Latin-1
    (0x2000, 0x206F),  # 常规标点
    (0x3000, 0x303F),  # CJK 标点
    (0xFF00, 0xFFEF),  # 全角字符
]


def collect_ui_chars():
    """从构建产物里统计界面真正用到的汉字及其出现频率。"""
    counter = collections.Counter()
    patterns = [
        'dist/assets/js/*.js', 'dist/assets/css/*.css', 'dist/*.html',
        'dist/*.json', 'dist/*.md',
    ]
    for pattern in patterns:
        for path in glob.glob(os.path.join(ROOT, pattern)):
            try:
                text = open(path, encoding='utf-8', errors='ignore').read()
            except OSError:
                continue
            counter.update(ch for ch in text if CJK_START <= ord(ch) <= CJK_END)
    return counter


def chunk(seq, size):
    for i in range(0, len(seq), size):
        yield seq[i:i + size]


def fmt_range(cp):
    return f'U+{cp:04X}'


def fmt_unicode_range(codepoints):
    """把码点合并成连续区间写法，减少 CSS 体积。"""
    points = sorted(codepoints)
    parts, start, prev = [], None, None
    for cp in points:
        if start is None:
            start = prev = cp
            continue
        if cp == prev + 1:
            prev = cp
            continue
        parts.append(fmt_range(start) if start == prev else f'U+{start:04X}-{prev:04X}')
        start = prev = cp
    if start is not None:
        parts.append(fmt_range(start) if start == prev else f'U+{start:04X}-{prev:04X}')
    return ','.join(parts)


def build(name, family, ui_counter):
    # 优先用 font-source 里的 TTF（subset 速度快 15 倍），没有则退回 public 里的 woff2
    ttf_src = os.path.join(ROOT, 'font-source', f'maioKc-{name}.ttf')
    src = ttf_src if os.path.exists(ttf_src) else os.path.join(FONT_DIR, f'maioKc-{name}.woff2')
    if not os.path.exists(src):
        sys.exit(f'缺少字体源文件: {src}')

    font = TTFont(src)
    available = set(font.getBestCmap().keys())
    total_glyphs = len(available)

    ui = [ord(ch) for ch, _ in ui_counter.most_common() if ord(ch) in available]
    seen = set(ui)
    rest = sorted(cp for cp in available if cp not in seen and cp >= 0x20)

    groups = []
    # 第一个分片永远包含基础拉丁与标点，保证英文/数字/标点立刻可读
    base = [cp for cp in available if any(lo <= cp <= hi for lo, hi in BASE_RANGES)]
    base_set = set(base)
    ui = [cp for cp in ui if cp not in base_set]
    rest = [cp for cp in rest if cp not in base_set]
    groups.append(base)

    for part in chunk(ui, SHARD_SIZE):
        groups.append(part)
    for part in chunk(rest, SHARD_SIZE):
        groups.append(part)

    out_dir = os.path.join(FONT_DIR, f'maioKc-{name}')
    os.makedirs(out_dir, exist_ok=True)
    for old in glob.glob(os.path.join(out_dir, 'shard-*.woff2')):
        os.remove(old)

    css = [
        '/* 由 scripts/build-font-shards.py 自动生成，请勿手工修改 */',
        '/* 分片顺序：基础字符 → 界面高频用字 → 其余全字符集（完整保留） */',
    ]
    kept = 0
    covered = set()
    for index, group in enumerate(groups, start=1):
        if not group:
            continue
        unicode_arg = ','.join(f'U+{cp:04X}' for cp in group)
        out_file = os.path.join(out_dir, f'shard-{index:02d}.woff2')
        cmd = [
            sys.executable, '-m', 'fontTools.subset', src,
            f'--unicodes={unicode_arg}',
            '--flavor=woff2',
            '--layout-features=*',
            '--no-hinting',
            '--desubroutinize',
            f'--output-file={out_file}',
        ]
        result = subprocess.run(cmd, capture_output=True, text=True)
        if result.returncode != 0 or not os.path.exists(out_file):
            sys.exit(f'分片失败 {name} #{index}: {result.stderr[-400:]}')
        kept += 1
        covered.update(group)
        css.append(
            '@font-face {\n'
            f'  font-family: \'{family}\';\n'
            f'  src: url(\'/fonts/maioKc-{name}/shard-{index:02d}.woff2\') format(\'woff2\');\n'
            '  font-weight: normal;\n'
            '  font-style: normal;\n'
            '  font-display: swap;\n'
            f'  unicode-range: {fmt_unicode_range(group)};\n'
            '}'
        )

    css_path = os.path.join(FONT_DIR, f'maioKc-{name}.css')
    with open(css_path, 'w', encoding='utf-8') as fp:
        fp.write('\n'.join(css) + '\n')

    missing = available - covered
    print(f'{name}: 原字符 {total_glyphs} → {kept} 个分片，未覆盖 {len(missing)} 个码点，CSS {os.path.getsize(css_path) // 1024} KB')


def main():
    ui_counter = collect_ui_chars()
    print(f'界面用字统计：{len(ui_counter)} 个不同汉字')
    for name, family in FONTS:
        build(name, family, ui_counter)


if __name__ == '__main__':
    main()
