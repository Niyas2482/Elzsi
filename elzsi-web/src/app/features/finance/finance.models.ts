export type ExpenseStatus = 'Draft' | 'Submitted' | 'Approved' | 'Rejected' | 'Cancelled';
export type PaymentMode = 'Cash' | 'Bank' | 'Upi' | 'Cheque' | 'Card';

export interface ExpenseCategoryDto { id: number; name: string; isActive: boolean; expenseCount: number; }

export interface BudgetCategoryDto {
  categoryId: number; categoryName: string; categoryActive: boolean; hasBudget: boolean;
  budget: number; approved: number; pending: number; remaining: number; percentUsed: number; rowVersion: string | null;
}
export interface BudgetSummaryDto {
  projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  approvedBudget: number; allocated: number; unallocated: number; totalApproved: number; totalPending: number;
  percentUsed: number; categories: BudgetCategoryDto[]; canEdit: boolean;
}
export interface BudgetRevisionDto {
  id: number; categoryId: number; categoryName: string; oldAmount: number; newAmount: number;
  reason: string; changedByName: string | null; changedAt: string;
}
export interface SetBudgetBody { amount: number; reason: string | null; rowVersion: string | null; }

export interface ApprovalLimitDto { userId: number; userName: string; limit: number; updatedAt: string; }
export interface MyApprovalDto { isAdmin: boolean; limit: number | null; }
export interface UserLite { id: number; fullName?: string; email?: string; roles?: string[]; }

export interface ExpenseDto {
  id: number; expenseNumber: string; projectId: number; projectCode: string; projectName: string; projectCompleted: boolean;
  categoryId: number; categoryName: string; expenseDate: string; amount: number; description: string;
  vendor: string | null; paymentMode: PaymentMode; referenceNumber: string | null; status: ExpenseStatus;
  submittedAt: string | null; decidedByName: string | null; decidedAt: string | null; decisionNote: string | null;
  budgetOverridden: boolean; createdById: number; createdByName: string | null; createdAt: string; rowVersion: string;
  hasBudget: boolean; categoryBudget: number | null; categoryApproved: number | null; categoryRemaining: number | null;
  wouldExceedBudget: boolean;
  isMine: boolean; canEdit: boolean; canSubmit: boolean; canDiscard: boolean; canReopen: boolean; canCancel: boolean;
  canDecide: boolean; canOverride: boolean; cannotDecideReason: string | null;
}
export interface ExpenseBody {
  categoryId: number; expenseDate: string; amount: number; description: string;
  vendor: string | null; paymentMode: PaymentMode; referenceNumber: string | null;
}
export interface CreateExpenseBody extends ExpenseBody { projectId: number; }
export interface UpdateExpenseBody extends ExpenseBody { rowVersion: string; }