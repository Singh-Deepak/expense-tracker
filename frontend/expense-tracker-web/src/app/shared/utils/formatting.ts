import { environment } from '../../../environments/environment';

export const MONTH_NAMES = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December',
];

export const MONTH_SHORT_NAMES = MONTH_NAMES.map((name) => name.slice(0, 3));

const moneyFormat = new Intl.NumberFormat('en-US', { style: 'currency', currency: environment.currency });

// Same formatting as Angular's currency pipe, for places a pipe cannot be used (chart tooltips, text values).
export function formatMoney(value: number): string {
  return moneyFormat.format(value);
}

// One stable colour per category, so "Food" is the same colour on every chart.
const PALETTE = [
  '#4e79a7', '#f28e2b', '#e15759', '#76b7b2', '#59a14f',
  '#edc948', '#b07aa1', '#ff9da7', '#9c755f', '#bab0ac',
];

export function colorForCategory(categoryId: number): string {
  return PALETTE[(categoryId - 1 + PALETTE.length) % PALETTE.length];
}
