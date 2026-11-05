export type PettyCashTxType = 'Opening' | 'Funding' | 'Expense' | 'Replenishment';
export type ReplenishmentStatus = 'Requested' | 'Approved' | 'Rejected';

export interface PettyCashAccountDto {
  id: number; accountNumber: string; name: string;
  projectId: number; projectCode: string; projectName: string;
  openingBalance: number; currentBalance: number; isActive: boolean;
  notes: string | null; txCount: number; createdAt: string;
  canEdit: boolean; canFund: boolean; canExpense: boolean; canReplenish: boolean;
}
export interface PettyCashTransactionDto {
  id: number; txNumber: string; txType: PettyCashTxType; txTypeLabel: string;
  transactionDate: string; amount: number; signedAmount: number;
  description: string; referenceNumber: string | null; voucherNumber: string | null;
  balanceAfter: number; replenishStatus: ReplenishmentStatus | null;
  replenishNote: string | null; decidedByName: string | null; decidedAt: string | null;
  createdByName: string | null; createdAt: string; canDecide: boolean;
}
export interface PettyCashLedgerDto {
  account: PettyCashAccountDto;
  transactions: PettyCashTransactionDto[];
  totalFunded: number; totalSpent: number; totalReplenished: number;
}
export interface CreateAccountBody {
  projectId: number; name: string; openingBalance: number; notes: string | null;
}
export interface UpdateAccountBody { name: string; notes: string | null; isActive: boolean; }
export interface AddFundingBody { transactionDate: string; amount: number; description: string; referenceNumber: string | null; }
export interface AddExpenseBody { transactionDate: string; amount: number; description: string; referenceNumber: string | null; voucherNumber: string | null; }
export interface RequestReplenishmentBody { transactionDate: string; amount: number; description: string; }
export interface DecideReplenishmentBody { approve: boolean; note: string | null; }