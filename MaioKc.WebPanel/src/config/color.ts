/* eslint-disable indent */
import { Color } from 'tvision-color';

export type TColorToken = Record<string, string>;
export type TColorSeries = Record<string, TColorToken>;

export const defaultLightColor = [
  '#0052d9',
  '#0594fa',
  '#00a870',
  '#ebb105',
  '#ed7b2f',
  '#e34d59',
  '#ed49b4',
  '#834ec2',
];
export const defaultDarkColor = [
  '#4582e6',
  '#29a4fb',
  '#03a56f',
  '#ca8d03',
  '#ed7b2f',
  '#ea7b84',
  '#f172c5',
  '#ab87d5',
];

export const COLOR_TOKEN: TColorSeries = {
  DEFAULT: {
    '--td-brand-color': '#0052d9',
    '--td-brand-color-1': '#f2f3ff',
    '--td-brand-color-2': '#d9e1ff',
    '--td-brand-color-3': '#b5c7ff',
    '--td-brand-color-4': '#8eabff',
    '--td-brand-color-5': '#618dff',
    '--td-brand-color-6': '#366ef4',
    '--td-brand-color-7': '#0052d9',
    '--td-brand-color-8': '#003cab',
    '--td-brand-color-9': '#002a7c',
    '--td-brand-color-10': '#001a57',
  },

  CYAN: {
    '--td-brand-color': '#0594FA',
    '--td-brand-color-1': '#d7eefe',
    '--td-brand-color-2': '#aeddfd',
    '--td-brand-color-3': '#84cafd',
    '--td-brand-color-4': '#58b8fc',
    '--td-brand-color-5': '#29a4fb',
    '--td-brand-color-6': '#0594FA',
    '--td-brand-color-7': '#29a4fb',
    '--td-brand-color-8': '#0594FA',
    '--td-brand-color-9': '#0378df',
    '--td-brand-color-10': '#01409b',
  },
  GREEN: {
    '--td-brand-color': '#00A870',
    '--td-brand-color-1': '#8dffd9',
    '--td-brand-color-2': '#00f2a2',
    '--td-brand-color-3': '#00dc92',
    '--td-brand-color-4': '#00c583',
    '--td-brand-color-5': '#00A870',
    '--td-brand-color-6': '#009a5d',
    '--td-brand-color-7': '#00c583',
    '--td-brand-color-8': '#00A870',
    '--td-brand-color-9': '#009a5d',
    '--td-brand-color-10': '#004a14',
  },
  ORANGE: {
    '--td-brand-color': '#ED7B2F',
    '--td-brand-color-1': '#fce5d7',
    '--td-brand-color-2': '#f8cdaf',
    '--td-brand-color-3': '#f4b285',
    '--td-brand-color-4': '#f19659',
    '--td-brand-color-5': '#ED7B2F',
    '--td-brand-color-6': '#e75510',
    '--td-brand-color-7': '#f19659',
    '--td-brand-color-8': '#ED7B2F',
    '--td-brand-color-9': '#e75510',
    '--td-brand-color-10': '#7f0a02',
  },
  RED: {
    '--td-brand-color': '#E34D59',
    '--td-brand-color-1': '#fbe5e7',
    '--td-brand-color-2': '#f7ccd0',
    '--td-brand-color-3': '#f3b2b8',
    '--td-brand-color-4': '#ef989f',
    '--td-brand-color-5': '#ea7b84',
    '--td-brand-color-6': '#E34D59',
    '--td-brand-color-7': '#ea7b84',
    '--td-brand-color-8': '#E34D59',
    '--td-brand-color-9': '#e42c3a',
    '--td-brand-color-10': '#8d0309',
  },
  PINK: {
    '--td-brand-color': '#ED49B4',
    '--td-brand-color-1': '#fce5f4',
    '--td-brand-color-2': '#facae9',
    '--td-brand-color-3': '#f7aede',
    '--td-brand-color-4': '#f491d2',
    '--td-brand-color-5': '#f172c5',
    '--td-brand-color-6': '#ED49B4',
    '--td-brand-color-7': '#f172c5',
    '--td-brand-color-8': '#ED49B4',
    '--td-brand-color-9': '#e80f9d',
    '--td-brand-color-10': '#8f025e',
  },
  PURPLE: {
    '--td-brand-color': '#834EC2',
    '--td-brand-color-1': '#eee6f7',
    '--td-brand-color-2': '#ddceee',
    '--td-brand-color-3': '#ccb6e6',
    '--td-brand-color-4': '#bb9edc',
    '--td-brand-color-5': '#ab87d5',
    '--td-brand-color-6': '#9a6fce',
    '--td-brand-color-7': '#9a6fce',
    '--td-brand-color-8': '#834EC2',
    '--td-brand-color-9': '#783ac3',
    '--td-brand-color-10': '#4c1397',
  },
  YELLOW: {
    '--td-brand-color': '#EBB105',
    '--td-brand-color-1': '#fde9ab',
    '--td-brand-color-2': '#fbd152',
    '--td-brand-color-3': '#EBB105',
    '--td-brand-color-4': '#dda204',
    '--td-brand-color-5': '#ca8d03',
    '--td-brand-color-6': '#b67803',
    '--td-brand-color-7': '#fbd152',
    '--td-brand-color-8': '#EBB105',
    '--td-brand-color-9': '#dda204',
    '--td-brand-color-10': '#603100',
  },
};

export const LIGHT_CHART_COLORS = {
  textColor: 'rgba(0, 0, 0, 0.9)',
  placeholderColor: 'rgba(0, 0, 0, 0.35)',
  borderColor: '#dcdcdc',
  containerColor: '#fff',
};

export const DARK_CHART_COLORS = {
  textColor: 'rgba(255, 255, 255, 0.9)',
  placeholderColor: 'rgba(255, 255, 255, 0.35)',
  borderColor: '#5e5e5e',
  containerColor: '#242424',
};

export type TChartColor = typeof LIGHT_CHART_COLORS;

function toUnderline(name: string): string {
  return name.replace(/([A-Z])/g, '_$1').toUpperCase();
}

export function getBrandColor(type: string, colorList: TColorSeries): TColorToken {
  const name = /^#[A-F\d]{6}$/i.test(type) ? type : toUnderline(type);
  return colorList[name || 'DEFAULT'];
}

export function getColorList(colorArray: Array<TColorToken>): Array<string> {
  const pureColorList = [];
  colorArray.map((colorToken) => Object.keys(colorToken).map((key) => pureColorList.push(colorToken[key])));

  return pureColorList;
}

/** 相对亮度（0-1），用于判断品牌色是否过浅 */
export function getRelativeLuminance(hex: string): number {
  const channels = [1, 3, 5].map((start) => parseInt(hex.slice(start, start + 2), 16) / 255);
  const [r, g, b] = channels.map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** 品牌色与白色文字的对比度 */
export function getContrastWithWhite(hex: string): number {
  return 1.05 / (getRelativeLuminance(hex) + 0.05);
}

function hexToRgb(hex: string): [number, number, number] {
  return [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)) as [number, number, number];
}

function rgbToHex(rgb: [number, number, number]): string {
  return `#${rgb
    .map((v) => Math.round(Math.min(255, Math.max(0, v))).toString(16).padStart(2, '0'))
    .join('')}`.toUpperCase();
}

function hexToHsl(hex: string): [number, number, number] {
  const [r0, g0, b0] = hexToRgb(hex).map((v) => v / 255);
  const max = Math.max(r0, g0, b0);
  const min = Math.min(r0, g0, b0);
  const l = (max + min) / 2;
  if (max === min) return [0, 0, l * 100];
  const d = max - min;
  const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
  let h = 0;
  if (max === r0) h = ((g0 - b0) / d + (g0 < b0 ? 6 : 0)) / 6;
  else if (max === g0) h = ((b0 - r0) / d + 2) / 6;
  else h = ((r0 - g0) / d + 4) / 6;
  return [h * 360, s * 100, l * 100];
}

function hslToHex(h: number, s: number, l: number): string {
  const sn = s / 100;
  const ln = l / 100;
  const c = (1 - Math.abs(2 * ln - 1)) * sn;
  const x = c * (1 - Math.abs(((h / 60) % 2) - 1));
  const m = ln - c / 2;
  const seg = Math.floor(h / 60) % 6;
  const table: Array<[number, number, number]> = [
    [c, x, 0],
    [x, c, 0],
    [0, c, x],
    [0, x, c],
    [x, 0, c],
    [c, 0, x],
  ];
  const [r, g, b] = table[seg];
  return rgbToHex([(r + m) * 255, (g + m) * 255, (b + m) * 255]);
}

/**
 * 品牌色被当作“文字/图标前景色”使用时，浅色（如 #facae8）在白底上对比度不足。
 * 这里保持色相与饱和度，仅逐步降低明度，直到与白底对比度达到 4.5:1。
 */
export function getReadableBrandTextColor(hex: string): string {
  if (getContrastWithWhite(hex) >= 4.5) return hex;
  const [h, s, l0] = hexToHsl(hex);
  let color = hex;
  for (let l = l0; l >= 12; l -= 2) {
    color = hslToHex(h, s, l);
    if (getContrastWithWhite(color) >= 4.5) return color;
  }
  return '#C0187D';
}

/** 品牌色作为底色时，文字应使用的颜色：深色底用白字，浅色底用深字 */
export function getOnBrandTextColor(hex: string): string {
  return getRelativeLuminance(hex) > 0.5 ? '#4a2438' : '#ffffff';
}

export function generateColorMap(theme: string, colorPalette: Array<string>, mode: 'light' | 'dark') {
  const isDarkMode = mode === 'dark';
  let brandColorIdx = colorPalette.indexOf(theme);

  if (isDarkMode) {
    // eslint-disable-next-line no-use-before-define
    colorPalette.reverse().map((color) => {
      const [h, s, l] = Color.colorTransform(color, 'hex', 'hsl');
      return Color.colorTransform([h, Number(s) - 4, l], 'hsl', 'hex');
    });
    brandColorIdx = 5;
    colorPalette[0] = `${colorPalette[brandColorIdx]}20`;
  }

  const colorMap = {
    '--td-brand-color': colorPalette[brandColorIdx], // 主题色
    '--td-brand-color-1': colorPalette[0], // light
    '--td-brand-color-2': colorPalette[1], // focus
    '--td-brand-color-3': colorPalette[2], // disabled
    '--td-brand-color-4': colorPalette[3],
    '--td-brand-color-5': colorPalette[4],
    '--td-brand-color-6': colorPalette[5],
    '--td-brand-color-7': brandColorIdx > 0 ? colorPalette[brandColorIdx - 1] : theme, // hover
    '--td-brand-color-8': colorPalette[brandColorIdx], // 主题色
    '--td-brand-color-9': brandColorIdx > 8 ? theme : colorPalette[brandColorIdx + 1], // click
    '--td-brand-color-10': colorPalette[9],
    // 品牌色当文字/前景用时的可读色（浅色品牌色会被压暗）
    '--td-brand-color-text': isDarkMode ? colorPalette[brandColorIdx] : getReadableBrandTextColor(theme),
    // 品牌色当底色时的文字色（浅色底用深字，避免白字看不见）
    '--td-text-color-anti': getOnBrandTextColor(theme),
  };
  return colorMap;
}
export function insertThemeStylesheet(theme: string, colorMap: TColorToken, mode: 'light' | 'dark') {
  const isDarkMode = mode === 'dark';
  const root = !isDarkMode ? `:root[theme-color='${theme}']` : `:root[theme-color='${theme}'][theme-mode='dark']`;
  const styleId = `theme-style-${theme.replace('#', 'hex-')}-${mode}`;

  let styleSheet = document.getElementById(styleId) as HTMLStyleElement | null;
  if (!styleSheet) {
    styleSheet = document.createElement('style');
    styleSheet.id = styleId;
    styleSheet.type = 'text/css';
    document.head.appendChild(styleSheet);
  }

  styleSheet.innerText = `${root}{
    --td-brand-color: ${colorMap['--td-brand-color']};
    --td-brand-color-1: ${colorMap['--td-brand-color-1']};
    --td-brand-color-2: ${colorMap['--td-brand-color-2']};
    --td-brand-color-3: ${colorMap['--td-brand-color-3']};
    --td-brand-color-4: ${colorMap['--td-brand-color-4']};
    --td-brand-color-5: ${colorMap['--td-brand-color-5']};
    --td-brand-color-6: ${colorMap['--td-brand-color-6']};
    --td-brand-color-7: ${colorMap['--td-brand-color-7']};
    --td-brand-color-8: ${colorMap['--td-brand-color-8']};
    --td-brand-color-9: ${colorMap['--td-brand-color-9']};
    --td-brand-color-10: ${colorMap['--td-brand-color-10']};
    --td-brand-color-text: ${colorMap['--td-brand-color-text'] || colorMap['--td-brand-color']};
    --td-text-color-anti: ${colorMap['--td-text-color-anti'] || '#ffffff'};
  }`;
}

export function applyBrandThemeStyle(
  theme: string,
  mode: 'light' | 'dark',
  onAddColor?: (payload: TColorSeries) => void,
) {
  document.documentElement.setAttribute('theme-color', theme);
  if (/^#[A-F\d]{6}$/i.test(theme)) {
    const newPalette = Color.getPaletteByGradation({ colors: [theme], step: 10 })[0];
    const colorMap = generateColorMap(theme, newPalette, mode);
    if (onAddColor) {
      onAddColor({ [theme]: colorMap });
    }
    insertThemeStylesheet(theme, colorMap, mode);
  }
}
