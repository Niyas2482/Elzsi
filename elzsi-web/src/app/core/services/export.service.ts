import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { toParams } from './http-params';
import { firstValueFrom } from 'rxjs';

type Q = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class ExportService {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  private async download(url: string, params: Q, filename: string): Promise<void> {
    const blob = await firstValueFrom(
      this.http.get(`${this.root}${url}`, { params: toParams(params), responseType: 'blob' })
    );
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = filename;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  attendance(projectId: number, year: number, month: number) {
    return this.download('/export/attendance', { projectId, year, month }, `attendance-${year}-${String(month).padStart(2,'0')}.csv`);
  }
  expenses(projectId?: number, from?: string, to?: string) {
    return this.download('/export/expenses', { projectId, from, to }, 'expenses.csv');
  }
  stock(locationId?: number, from?: string, to?: string) {
    return this.download('/export/stock', { locationId, from, to }, 'stock-movements.csv');
  }
  pettyCash(accountId: number) {
    return this.download('/export/petty-cash', { accountId }, `petty-cash-${accountId}.csv`);
  }
}