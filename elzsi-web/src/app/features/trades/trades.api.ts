import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { TradeDto } from './trade.models';

@Injectable({ providedIn: 'root' })
export class TradesApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/worker-trades`;

  list(includeInactive = false) {
    return this.http.get<TradeDto[]>(this.url, { params: new HttpParams().set('includeInactive', includeInactive) });
  }

  create(name: string) {
    return this.http.post<TradeDto>(this.url, { name });
  }

  rename(id: number, name: string) {
    return this.http.put<TradeDto>(`${this.url}/${id}`, { name });
  }

  deactivate(id: number) {
    return this.http.post<void>(`${this.url}/${id}/deactivate`, {});
  }

  activate(id: number) {
    return this.http.post<void>(`${this.url}/${id}/activate`, {});
  }
}