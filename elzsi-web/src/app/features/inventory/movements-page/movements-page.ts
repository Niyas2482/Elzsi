import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, firstValueFrom, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { InventoryApi } from '../inventory.api';
import { MOVEMENT_LABEL, MOVEMENT_TYPES } from '../inventory.constants';
import { LocationDto, MovementType, StockMovementDto } from '../inventory.models';
import { InventoryTabs } from '../inventory-tabs/inventory-tabs';
import { MovementBadge } from '../movement-badge/movement-badge';

interface Query {
  page: number; search: string; type: MovementType | ''; locationId: number | null; materialId: number | null;
  from: string; to: string; sort: string;
}

const PAGE_SIZE = 20;

@Component({
  selector: 'app-movements-page',
  imports: [RouterLink, DatePipe, DecimalPipe, Pager, InventoryTabs, MovementBadge],
  templateUrl: './movements-page.html',
  styleUrl: './movements-page.scss',
})
export class MovementsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly pageSize = PAGE_SIZE;
  readonly types = MOVEMENT_TYPES;
  readonly typeLabel = (t: MovementType) => MOVEMENT_LABEL[t];
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canMove = computed(() => this.auth.hasPermission('inventory.write'));

  readonly query = signal<Query>({ page: 1, search: '', type: '', locationId: null, materialId: null, from: '', to: '', sort: '' });
  readonly items = signal<StockMovementDto[]>([]);
  readonly total = signal(0);
  readonly loaded = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly searchText = signal('');
  readonly locations = signal<LocationDto[]>([]);

  // Undoing a movement: a reason is required, and the original stays in the ledger.
  readonly reversing = signal<StockMovementDto | null>(null);
  readonly reason = signal('');
  readonly busy = signal(false);

  readonly hasFilters = computed(() => {
    const q = this.query();
    return !!q.search || !!q.type || !!q.locationId || !!q.materialId || !!q.from || !!q.to;
  });

  readonly sortOptions = [
    { value: '', text: 'Date, newest' },
    { value: 'date:asc', text: 'Date, oldest' },
    { value: 'material:asc', text: 'Material A to Z' },
    { value: 'type:asc', text: 'Type' },
    { value: 'quantity:desc', text: 'Quantity, high to low' },
  ];

  private readonly search$ = new Subject<string>();
  private readonly retry$ = new BehaviorSubject<number>(0);

  constructor() {
    void this.loadLocations();

    this.search$
      .pipe(debounceTime(300), map((s) => s.trim()), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((s) => this.navigate({ search: s || null, page: null }));

    combineLatest([this.route.queryParamMap, this.retry$])
      .pipe(
        map(([p]) => this.parse(p)),
        tap((q) => {
          this.query.set(q);
          this.loading.set(true);
          this.error.set('');
          if (this.searchText().trim() !== q.search) this.searchText.set(q.search);
        }),
        switchMap((q) => {
          const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
          return this.api.movements({
            page: q.page, pageSize: PAGE_SIZE, search: q.search, materialId: q.materialId, locationId: q.locationId,
            type: q.type, from: q.from, to: q.to, sortBy, sortDir,
          }).pipe(
            catchError((e) => {
              this.error.set(messageFrom(e));
              return of(null);
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((res) => {
        this.loading.set(false);
        if (!res) return;
        this.items.set(res.items);
        this.total.set(res.totalCount);
        this.loaded.set(true);

        const pages = Math.max(1, Math.ceil(res.totalCount / res.pageSize));
        if (res.page > pages) this.goPage(pages);
      });
  }

  private async loadLocations(): Promise<void> {
    try { this.locations.set(await firstValueFrom(this.api.locations(true))); } catch { /* the filter stays empty */ }
  }

  onSearch(e: Event): void {
    const value = (e.target as HTMLInputElement).value;
    this.searchText.set(value);
    this.search$.next(value);
  }
  onType(e: Event): void { this.navigate({ type: (e.target as HTMLSelectElement).value || null, page: null }); }
  onLocation(e: Event): void { this.navigate({ locationId: (e.target as HTMLSelectElement).value || null, page: null }); }
  onSort(e: Event): void { this.navigate({ sort: (e.target as HTMLSelectElement).value || null, page: null }); }

  onFrom(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.query();
    if (input.value && q.to && input.value > q.to) {
      this.toast.error('The from date cannot be after the to date.');
      input.value = q.from;
      return;
    }
    this.navigate({ from: input.value || null, page: null });
  }

  onTo(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.query();
    if (input.value && q.from && input.value < q.from) {
      this.toast.error('The to date cannot be before the from date.');
      input.value = q.to;
      return;
    }
    this.navigate({ to: input.value || null, page: null });
  }

  goPage(page: number): void { this.navigate({ page }); }
  clearMaterial(): void { this.navigate({ materialId: null, page: null }); }
  clearFilters(): void { this.navigate({ search: null, type: null, locationId: null, materialId: null, from: null, to: null, page: null }); }
  retry(): void { this.retry$.next(this.retry$.value + 1); }

  // ---- reverse ----
  startReverse(m: StockMovementDto): void {
    this.reversing.set(m);
    this.reason.set('');
  }

  onReason(e: Event): void {
    this.reason.set((e.target as HTMLTextAreaElement).value);
  }

  async confirmReverse(): Promise<void> {
    const m = this.reversing();
    if (!m || this.busy()) return;

    const reason = this.reason().trim();
    if (reason.length < 5) {
      this.toast.error('Give a reason of at least 5 characters.');
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.reverse(m.id, reason));
      this.toast.success('The movement was reversed. Both entries stay in the ledger.');
      this.reversing.set(null);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
      this.retry();                                   // reload: the row shows as reversed, or the stock moved
    }
  }

  private navigate(change: Params): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: change, queryParamsHandling: 'merge' });
  }

  private parse(p: ParamMap): Query {
    const num = (key: string) => {
      const n = Number(p.get(key));
      return Number.isInteger(n) && n > 0 ? n : null;
    };
    const date = (key: string) => {
      const v = p.get(key) ?? '';
      return ISO_DATE.test(v) ? v : '';
    };
    const page = Number(p.get('page'));
    const type = p.get('type') as MovementType;
    const sort = p.get('sort') ?? '';
    return {
      page: Number.isInteger(page) && page > 0 ? page : 1,
      search: (p.get('search') ?? '').trim().slice(0, 100),
      type: MOVEMENT_TYPES.includes(type) ? type : '',
      locationId: num('locationId'),
      materialId: num('materialId'),
      from: date('from'),
      to: date('to'),
      sort: this.sortOptions.some((o) => o.value === sort) ? sort : '',
    };
  }
}