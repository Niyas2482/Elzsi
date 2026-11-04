import { HttpErrorResponse } from '@angular/common/http';
import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { scaleOk } from '../../inventory/inventory.constants';
import { PurchasingApi } from '../purchasing.api';
import { DEFAULT_GST, clean, lineAmounts } from '../purchasing.constants';
import { OrderDto, OrderingLineDto, QuotationDto, RequestDto, SupplierDto } from '../purchasing.models';

interface Row {
  lineId: number; code: string; name: string; unit: string; decimals: number;
  requested: number; max: number;               // max = what is still free to order (plus this order's own quantity when editing)
  quoted: boolean; include: boolean; qty: number | null; price: number | null; tax: number | null;
}

@Component({
  selector: 'app-order-form-page',
  imports: [RouterLink, CurrencyPipe],
  templateUrl: './order-form-page.html',
})
export class OrderFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly request = signal<RequestDto | null>(null);
  readonly order = signal<OrderDto | null>(null);
  readonly suppliers = signal<SupplierDto[]>([]);
  readonly quotations = signal<QuotationDto[]>([]);

  readonly supplierId = signal(0);
  readonly quotationId = signal(0);
  readonly expected = signal('');
  readonly terms = signal<number | null>(30);
  readonly notes = signal('');
  readonly rows = signal<Row[]>([]);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.order() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'purchasing', 'orders', this.order()!.id] : [this.base(), 'purchasing', 'requests', this.request()?.id ?? ''],
  );

  // The form can be used only while the server would accept it.
  readonly blocked = computed(() => {
    const r = this.request();
    const o = this.order();
    if (!r) return '';
    if (o) return o.canEdit ? '' : `Only a draft order can be edited. This one is ${o.status}.`;
    if (r.status !== 'Approved' && r.status !== 'Ordered') return `Orders can only be placed for an approved request. This one is ${r.status}.`;
    if (r.projectCompleted) return 'The project is completed, so orders cannot be placed.';
    if (this.rows().length > 0 && this.rows().every((x) => x.max <= 0)) return 'Everything on this request is already on an order. Nothing is left to order.';
    return '';
  });

  canInclude(r: Row): boolean { return r.max > 0 && (!this.quotationId() || r.quoted); }
  calc(r: Row) { return r.include && r.qty !== null && r.qty > 0 && r.price !== null && r.price >= 0 ? lineAmounts(r.qty, r.price, r.tax ?? 0) : null; }

  readonly totals = computed(() => {
    let sub = 0, tax = 0, count = 0;
    for (const r of this.rows()) {
      const c = this.calc(r);
      if (c) { sub += c.amount; tax += c.tax; count++; }
    }
    return { sub, tax, total: sub + tax, count };
  });

  // Everything that is wrong right now. The same rules the API applies; the API has the last word.
  readonly problems = computed(() => {
    const p: { supplier?: string; expected?: string; terms?: string; list?: string; rows: Record<string, string>[] } = { rows: [] };
    if (!this.isEdit() && !this.supplierId()) p.supplier = 'Choose a supplier.';

    const e = this.expected();
    if (e && e < this.today) p.expected = 'The expected delivery date cannot be in the past.';
    else if (e && e > addDays(this.today, 730)) p.expected = 'The expected delivery date is too far away.';

    const t = this.terms();
    if (t === null || !Number.isInteger(t) || t < 0 || t > 365) p.terms = 'Payment terms must be 0 to 365 days.';
    if (!this.rows().some((r) => r.include)) p.list = 'Add at least one line.';

    for (const r of this.rows()) {
      const m: Record<string, string> = {};
      if (r.include) {
        if (r.qty === null || !(r.qty > 0)) m['qty'] = 'Quantity must be more than zero.';
        else if (!scaleOk(r.qty, r.decimals)) m['qty'] = `${r.unit} allows ${r.decimals} decimal place(s).`;
        else if (r.qty > r.max) m['qty'] = `Only ${r.max} ${r.unit} left to order.`;

        if (!r.quoted) {
          if (r.price === null || r.price < 0) m['price'] = 'Enter the price (0 or more).';
          else if (Math.abs(Math.round(r.price * 10000) / 10000 - r.price) > 1e-9) m['price'] = 'At most 4 decimal places.';
          if (r.tax === null || r.tax < 0 || r.tax > 100) m['tax'] = 'GST must be 0 to 100.';
        }
      }
      p.rows.push(m);
    }
    return p;
  });
  readonly hasProblems = computed(() => {
    const p = this.problems();
    return !!(p.supplier || p.expected || p.terms || p.list) || p.rows.some((r) => Object.keys(r).length > 0);
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.loadFailed.set(false);
    try {
      const orderParam = this.route.snapshot.paramMap.get('id');
      let order: OrderDto | null = null;
      let requestId: number;

      if (orderParam !== null) {
        const oid = Number(orderParam);
        if (!Number.isInteger(oid) || oid < 1) throw { status: 404, error: { detail: 'Order not found.' } };
        order = await firstValueFrom(this.api.order(oid));
        requestId = order.purchaseRequestId;
      } else {
        requestId = Number(this.route.snapshot.paramMap.get('requestId'));
        if (!Number.isInteger(requestId) || requestId < 1) throw { status: 404, error: { detail: 'Request not found.' } };
      }

      const [request, remaining] = await Promise.all([firstValueFrom(this.api.request(requestId)), firstValueFrom(this.api.remaining(requestId))]);
      this.request.set(request);
      this.order.set(order);
      this.rows.set(this.buildRows(remaining, order));

      if (order) {
        this.supplierId.set(order.supplierId);
        this.expected.set(order.expectedDeliveryDate ?? '');
        this.terms.set(order.paymentTermsDays);
        this.notes.set(order.notes ?? '');
      } else {
        this.suppliers.set((await firstValueFrom(this.api.suppliers({ pageSize: 100, isActive: true, sortBy: 'name' }))).items);
        this.quotations.set(await firstValueFrom(this.api.quotations(requestId)));

        // A link from a selected quotation opens the form with that quotation already chosen.
        const qid = Number(this.route.snapshot.queryParamMap.get('quotationId'));
        const q = qid ? this.quotations().find((x) => x.id === qid && !x.isExpired) : undefined;
        if (q) this.applyQuotation(q);
      }
      this.dirty.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private buildRows(remaining: OrderingLineDto[], order: OrderDto | null): Row[] {
    return remaining.map((l) => {
      const own = order?.lines.find((x) => x.purchaseRequestLineId === l.purchaseRequestLineId);
      const max = l.remainingQuantity + (own?.orderedQuantity ?? 0);   // this order's own quantity is free for itself
      return {
        lineId: l.purchaseRequestLineId, code: l.materialCode, name: l.materialName, unit: l.unitCode, decimals: l.unitDecimals,
        requested: l.requestedQuantity, max, quoted: false,
        include: order ? !!own : max > 0,
        qty: order ? (own?.orderedQuantity ?? null) : max > 0 ? max : null,
        price: own ? own.unitPrice : null,
        tax: own ? own.taxPercent : DEFAULT_GST,
      };
    });
  }

  // ---- quotation and supplier ----
  private applyQuotation(q: QuotationDto): void {
    this.quotationId.set(q.id);
    this.supplierId.set(q.supplierId);
    if (q.paymentTermsDays !== null) this.terms.set(q.paymentTermsDays);
    this.rows.update((rs) => rs.map((r) => {
      const ql = q.lines.find((x) => x.purchaseRequestLineId === r.lineId);
      return ql
        ? { ...r, quoted: true, price: ql.unitPrice, tax: ql.taxPercent, include: r.max > 0, qty: r.max > 0 ? (r.qty ?? r.max) : null }
        : { ...r, quoted: false, include: false, qty: null };
    }));
  }

  private clearQuotation(): void {
    this.quotationId.set(0);
    this.rows.update((rs) => rs.map((r) => ({ ...r, quoted: false, price: null, tax: DEFAULT_GST, include: r.max > 0, qty: r.max > 0 ? (r.qty ?? r.max) : null })));
  }

  // ---- editing ----
  private touch(): void { this.dirty.set(true); }
  private value(e: Event): string { return (e.target as HTMLInputElement).value; }
  private num(e: Event): number | null { const v = this.value(e); return v === '' ? null : Number(v); }

  onQuotation(e: Event): void {
    const q = this.quotations().find((x) => x.id === Number(this.value(e)));
    if (q) this.applyQuotation(q); else this.clearQuotation();
    this.touch();
  }
  onSupplier(e: Event): void {
    const id = Number(this.value(e));
    this.supplierId.set(id);
    const s = this.suppliers().find((x) => x.id === id);
    if (s) this.terms.set(s.paymentTermsDays);              // default from the supplier
    this.touch();
  }
  onExpected(e: Event): void { this.expected.set(this.value(e)); this.touch(); }
  onTerms(e: Event): void { this.terms.set(this.num(e)); this.touch(); }
  onNotes(e: Event): void { this.notes.set(this.value(e)); this.touch(); }

  patch(i: number, change: Partial<Row>): void {
    this.rows.update((rs) => rs.map((r, idx) => (idx === i ? { ...r, ...change } : r)));
    this.touch();
  }
  onInclude(i: number, e: Event): void {
    const on = (e.target as HTMLInputElement).checked;
    const r = this.rows()[i];
    this.patch(i, { include: on, qty: on && r.qty === null ? r.max : r.qty });
  }
  onQty(i: number, e: Event): void { this.patch(i, { qty: this.num(e) }); }
  onPrice(i: number, e: Event): void { this.patch(i, { price: this.num(e) }); }
  onTax(i: number, e: Event): void { this.patch(i, { tax: this.num(e) }); }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving() || this.blocked()) return;           // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    this.conflict.set(false);
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }

    const quoted = this.quotationId() > 0;
    const lines = this.rows().filter((r) => r.include).map((r) => ({
      purchaseRequestLineId: r.lineId,
      quantity: Number(r.qty),
      unitPrice: quoted ? null : Number(r.price),
      taxPercent: quoted ? null : Number(r.tax),
    }));
    const body = { expectedDeliveryDate: this.expected() || null, paymentTermsDays: Number(this.terms()), notes: clean(this.notes()), lines };

    this.saving.set(true);
    try {
      const saved = this.isEdit()
        ? await firstValueFrom(this.api.updateOrder(this.order()!.id, { ...body, rowVersion: this.order()!.rowVersion }))
        : await firstValueFrom(this.api.createOrder(this.request()!.id, { ...body, supplierId: this.supplierId(), quotationId: quoted ? this.quotationId() : null }));

      this.dirty.set(false);
      this.toast.success(this.isEdit() ? 'Order updated.' : `Order ${saved.poNumber} created as a draft.`);
      await this.router.navigate([this.base(), 'purchasing', 'orders', saved.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;
      if (he?.status === 409 && he.error?.code === 'concurrency_conflict') {
        this.conflict.set(true);
        this.banner.set(this.isEdit()
          ? 'Someone else changed this order while you were editing.'
          : 'Someone else ordered from this request at the same moment, so what is left has changed.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }

  async reload(): Promise<void> {
    this.banner.set('');
    this.conflict.set(false);
    await this.load();
  }
}