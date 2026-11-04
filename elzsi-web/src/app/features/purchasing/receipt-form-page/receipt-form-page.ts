import { HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { InventoryApi } from '../../inventory/inventory.api';
import { WINDOW_DAYS, newKey, scaleOk } from '../../inventory/inventory.constants';
import { LocationDto } from '../../inventory/inventory.models';
import { PurchasingApi } from '../purchasing.api';
import { clean } from '../purchasing.constants';
import { OrderDto } from '../purchasing.models';

interface Row {
  lineId: number; code: string; name: string; unit: string; decimals: number;
  ordered: number; received: number; remaining: number;
  acc: number | null; rej: number | null; reason: string;
}

@Component({
  selector: 'app-receipt-form-page',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './receipt-form-page.html',
})
export class ReceiptFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly inventory = inject(InventoryApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly order = signal<OrderDto | null>(null);
  readonly locations = signal<LocationDto[]>([]);

  readonly locationId = signal(0);
  readonly receiptDate = signal(todayIst());
  readonly deliveryNote = signal('');
  readonly notes = signal('');
  readonly rows = signal<Row[]>([]);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');

  // One key for this form. If the button is pressed twice, the server posts only once.
  private readonly key = newKey();

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canWarehouse = computed(() => this.auth.hasPermission('purchasing.approve'));

  // A manager receives into his own project store. An admin may also receive into a warehouse.
  readonly storeOptions = computed(() => {
    const o = this.order();
    if (!o) return [];
    return this.locations().filter((l) => l.isActive &&
      ((l.locationType === 'ProjectSite' && l.projectId === o.projectId) || (l.locationType === 'Warehouse' && this.canWarehouse())));
  });

  readonly minDate = computed(() => {
    const orderDate = this.order()?.orderDate ?? '';
    const windowStart = this.canWarehouse() ? '' : addDays(this.today, -WINDOW_DAYS);
    return windowStart > orderDate ? windowStart : orderDate;
  });

  readonly blocked = computed(() => {
    const o = this.order();
    if (!o) return '';
    if (!o.canReceive) {
      return o.status === 'Draft' ? 'This order is still a draft. Goods can be received only after it is approved.' : `Goods cannot be received on an order that is ${o.status}.`;
    }
    return '';
  });

  private isActive(r: Row): boolean { return (r.acc ?? 0) !== 0 || (r.rej ?? 0) !== 0; }

  // Everything that is wrong right now. The same rules the API applies; the API has the last word.
  readonly problems = computed(() => {
    const p: { store?: string; date?: string; list?: string; rows: Record<string, string>[] } = { rows: [] };
    if (!this.locationId()) p.store = 'Choose the store the goods went into.';

    const d = this.receiptDate();
    if (!d) p.date = 'Receipt date is required.';
    else if (d > this.today) p.date = 'The receipt date cannot be in the future.';
    else if (d < this.minDate()) p.date = this.canWarehouse() ? 'The goods cannot be received before the order date.' : `Only an admin can enter receipts older than ${WINDOW_DAYS} days, and not before the order date.`;

    if (!this.rows().some((r) => this.isActive(r))) p.list = 'Enter what was received on at least one line.';

    for (const r of this.rows()) {
      const m: Record<string, string> = {};
      if (this.isActive(r)) {
        const acc = r.acc ?? 0;
        const rej = r.rej ?? 0;
        if (acc < 0) m['acc'] = 'The accepted quantity cannot be negative.';
        else if (!scaleOk(acc, r.decimals)) m['acc'] = `${r.unit} allows ${r.decimals} decimal place(s).`;
        else if (acc > r.remaining) m['acc'] = r.remaining <= 0 ? 'This line is already fully received.' : `Only ${r.remaining} ${r.unit} are still expected.`;

        if (rej < 0) m['rej'] = 'The rejected quantity cannot be negative.';
        else if (!scaleOk(rej, r.decimals)) m['rej'] = `${r.unit} allows ${r.decimals} decimal place(s).`;
        else if (rej > 0 && !r.reason.trim()) m['reason'] = 'Say why the goods were rejected.';
      }
      p.rows.push(m);
    }
    return p;
  });
  readonly hasProblems = computed(() => {
    const p = this.problems();
    return !!(p.store || p.date || p.list) || p.rows.some((r) => Object.keys(r).length > 0);
  });

  async ngOnInit(): Promise<void> {
    try {
      const id = Number(this.route.snapshot.paramMap.get('orderId'));
      if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Order not found.' } };

      const [order, locations] = await Promise.all([firstValueFrom(this.api.order(id)), firstValueFrom(this.inventory.locations(false))]);
      this.order.set(order);
      this.locations.set(locations);
      this.rows.set(order.lines.map((l) => ({
        lineId: l.id, code: l.materialCode, name: l.materialName, unit: l.unitCode, decimals: l.unitDecimals,
        ordered: l.orderedQuantity, received: l.acceptedQuantity, remaining: l.remainingQuantity, acc: null, rej: null, reason: '',
      })));

      // Choose the store for the person when there is only one sensible choice.
      const sites = this.storeOptions().filter((l) => l.locationType === 'ProjectSite');
      if (sites.length === 1) this.locationId.set(sites[0].id);
      else if (this.storeOptions().length === 1) this.locationId.set(this.storeOptions()[0].id);
      this.dirty.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  // ---- editing ----
  private touch(): void { this.dirty.set(true); }
  private value(e: Event): string { return (e.target as HTMLInputElement).value; }
  private num(e: Event): number | null { const v = this.value(e); return v === '' ? null : Number(v); }

  onLocation(e: Event): void { this.locationId.set(Number(this.value(e))); this.touch(); }
  onDate(e: Event): void { this.receiptDate.set(this.value(e)); this.touch(); }
  onNote(e: Event): void { this.deliveryNote.set(this.value(e)); this.touch(); }
  onNotes(e: Event): void { this.notes.set(this.value(e)); this.touch(); }

  patch(i: number, change: Partial<Row>): void {
    this.rows.update((rs) => rs.map((r, idx) => (idx === i ? { ...r, ...change } : r)));
    this.touch();
  }
  onAcc(i: number, e: Event): void { this.patch(i, { acc: this.num(e) }); }
  onRej(i: number, e: Event): void { this.patch(i, { rej: this.num(e) }); }
  onReason(i: number, e: Event): void { this.patch(i, { reason: this.value(e) }); }

  /** Fills every line with everything that is still expected (the truck brought it all). */
  fillAll(): void {
    this.rows.update((rs) => rs.map((r) => (r.remaining > 0 ? { ...r, acc: r.remaining } : r)));
    this.touch();
  }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(): Promise<void> {
    const o = this.order();
    if (!o || this.saving() || this.blocked()) return;       // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }

    const lines = this.rows().filter((r) => this.isActive(r)).map((r) => ({
      purchaseOrderLineId: r.lineId,
      acceptedQuantity: r.acc ?? 0,
      rejectedQuantity: r.rej ?? 0,
      rejectionReason: (r.rej ?? 0) > 0 ? r.reason.trim() : null,
    }));
    const body = {
      locationId: this.locationId(), receiptDate: this.receiptDate(),
      deliveryNoteNumber: clean(this.deliveryNote()), notes: clean(this.notes()),
      idempotencyKey: this.key, lines,
    };

    this.saving.set(true);
    try {
      const saved = await firstValueFrom(this.api.createReceipt(o.id, body));
      this.dirty.set(false);
      this.toast.success(`Goods received. Receipt ${saved.grnNumber} posted and the stock is updated.`);
      await this.router.navigate([this.base(), 'purchasing', 'receipts', saved.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;
      this.banner.set(he?.status === 409
        ? 'Another change happened at the same moment. Reload the order to see what is still expected, then try again.'
        : messageFrom(e));
    } finally {
      this.saving.set(false);
    }
  }
}