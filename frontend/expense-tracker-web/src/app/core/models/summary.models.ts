import { CategoryBreakdownItem, DailyBreakdownItem, Expense } from './expense.models';

export interface MonthTotalItem {
  month: number;
  total: number;
  count: number;
}

export interface MonthlySummary {
  year: number;
  month: number;
  totalAmount: number;
  transactionCount: number;
  highestCategory: CategoryBreakdownItem | null;
  averageDailySpending: number;
  daysCounted: number; // days the average is based on: whole month if past, days elapsed if current
  categoryBreakdown: CategoryBreakdownItem[];
  dailyBreakdown: DailyBreakdownItem[];
  recentTransactions: Expense[];
}

export interface YearlySummary {
  year: number;
  totalAmount: number;
  transactionCount: number;
  highestMonth: MonthTotalItem | null;
  lowestMonth: MonthTotalItem | null;
  averageMonthlyAmount: number; // averaged over months that have at least one expense
  activeMonths: number;
  monthlyBreakdown: MonthTotalItem[]; // always 12 entries
  categoryBreakdown: CategoryBreakdownItem[];
}
