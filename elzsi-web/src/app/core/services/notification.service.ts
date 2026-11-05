import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { firstValueFrom } from 'rxjs';
import { toParams } from './http-params';

export interface NotificationDto {
  id: number; type: string; title: string; message: string;
  linkUrl: string | null; linkLabel: string | null;
  isRead: boolean; createdAt: string;
}
export interface NotificationListDto {
  items: NotificationDto[]; totalCount: number; page: number; pageSize: number; unreadCount: number;
}

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  readonly unreadCount = signal(0);
  readonly items       = signal<NotificationDto[]>([]);
  readonly loading     = signal(false);
  readonly open        = signal(false);

  private pollTimer = 0;

  startPolling(intervalMs = 30_000): void {
    void this.fetchCount();
    clearInterval(this.pollTimer);
    this.pollTimer = window.setInterval(() => void this.fetchCount(), intervalMs);
  }

  stopPolling(): void { clearInterval(this.pollTimer); }

  private async fetchCount(): Promise<void> {
    try {
      const n = await firstValueFrom(this.http.get<number>(`${this.root}/notifications/unread-count`));
      this.unreadCount.set(n);
    } catch { /* silent */ }
  }

  async loadItems(): Promise<void> {
    this.loading.set(true);
    try {
      const r = await firstValueFrom(this.http.get<NotificationListDto>(`${this.root}/notifications`));
      this.items.set(r.items);
      this.unreadCount.set(r.unreadCount);
    } catch { /* silent */ }
    finally { this.loading.set(false); }
  }

  async markRead(id: number): Promise<void> {
    await firstValueFrom(this.http.post(`${this.root}/notifications/${id}/read`, {}));
    this.items.update(items => items.map(n => n.id === id ? { ...n, isRead: true } : n));
    this.unreadCount.update(c => Math.max(0, c - 1));
  }

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.http.post(`${this.root}/notifications/read-all`, {}));
    this.items.update(items => items.map(n => ({ ...n, isRead: true })));
    this.unreadCount.set(0);
  }

  async delete(id: number): Promise<void> {
    await firstValueFrom(this.http.delete(`${this.root}/notifications/${id}`));
    this.items.update(items => items.filter(n => n.id !== id));
  }

  toggleOpen(): void {
    this.open.update(v => !v);
    if (this.open()) void this.loadItems();
  }
}