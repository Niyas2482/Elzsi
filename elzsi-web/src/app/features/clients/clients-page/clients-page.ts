import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, distinctUntilChanged, switchMap, startWith } from 'rxjs';
import { ClientsApi, ClientDto } from '../clients.api';

@Component({
  selector: 'app-clients-page',
  imports: [RouterLink],
  templateUrl: './clients-page.html',
})
export class ClientsPage {
  private readonly api = inject(ClientsApi);

  readonly clients  = signal<ClientDto[]>([]);
  readonly total    = signal(0);
  readonly loading  = signal(true);
  readonly search   = signal('');
  readonly page     = signal(1);
  readonly pageSize = 25;

  private readonly search$ = new Subject<string>();

  constructor() {
    this.search$.pipe(
      startWith(''),
      debounceTime(300),
      distinctUntilChanged(),
      switchMap(s => {
        this.loading.set(true);
        return this.api.list({ search: s, page: this.page(), pageSize: this.pageSize });
      }),
      takeUntilDestroyed(),
    ).subscribe(r => {
      this.clients.set(r.items);
      this.total.set(r.totalCount);
      this.loading.set(false);
    });
  }

  onSearch(e: Event) {
    const v = (e.target as HTMLInputElement).value;
    this.search.set(v);
    this.page.set(1);
    this.search$.next(v);
  }

  totalPages() { return Math.ceil(this.total() / this.pageSize); }
  prevPage()   { if (this.page() > 1) { this.page.update(p => p - 1); this.search$.next(this.search()); } }
  nextPage()   { if (this.page() < this.totalPages()) { this.page.update(p => p + 1); this.search$.next(this.search()); } }
}