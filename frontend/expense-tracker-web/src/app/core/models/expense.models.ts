export type PaymentMethod = 'Cash' | 'CreditCard' | 'DebitCard' | 'Upi' | 'BankTransfer' | 'Other';

export const PAYMENT_METHODS: { value: PaymentMethod; label: string }[] = [
  { value: 'Cash', label: 'Cash' },
  { value: 'CreditCard', label: 'Credit card' },
  { value: 'DebitCard', label: 'Debit card' },
  { value: 'Upi', label: 'UPI' },
  { value: 'BankTransfer', label: 'Bank transfer' },
  { value: 'Other', label: 'Other' },
];

export interface Expense {
  expenseId: string;
  title: string;
  description: string | null;
  amount: number;
  categoryId: number;
  categoryName: string;
  expenseDate: string; // "yyyy-MM-dd": a calendar date with no time zone
  paymentMethod: PaymentMethod;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ExpenseRequest {
  title: string;
  description: string | null;
  amount: number;
  categoryId: number;
  expenseDate: string;
  paymentMethod: PaymentMethod;
  notes: string | null;
}

export interface Category {
  id: number;
  name: string;
  sortOrder: number;
  expenseCount: number; // a category with expenses cannot be deleted
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export type SortField = 'date' | 'amount';
export type SortDirection = 'asc' | 'desc';

export interface CategoryBreakdownItem {
  categoryId: number;
  categoryName: string;
  total: number;
  count: number;
  percentage: number;
}

export interface DailyBreakdownItem {
  date: string;
  total: number;
  count: number;
}

// totalAmount, expenseCount, dailyBreakdown and expenses follow the category filter;
// categoryBreakdown always covers the whole month.
export interface MonthlyReport {
  year: number;
  month: number;
  categoryId: number | null;
  totalAmount: number;
  expenseCount: number;
  categoryBreakdown: CategoryBreakdownItem[];
  dailyBreakdown: DailyBreakdownItem[];
  expenses: Expense[];
}

export interface ExpenseQuery {
  search?: string;
  categoryId?: number;
  dateFrom?: string;
  dateTo?: string;
  sortBy: SortField;
  sortDirection: SortDirection;
  page: number;
  pageSize: number;
}

// What an export needs from the list's query: the filters and sort order, but no paging.
export type ExpenseFilter = Partial<Pick<ExpenseQuery, 'search' | 'categoryId' | 'dateFrom' | 'dateTo' | 'sortBy' | 'sortDirection'>>;

export type ExportFormat = 'xlsx' | 'csv';

export interface ExportedFile {
blob: Blob;
fileName: string;
}
