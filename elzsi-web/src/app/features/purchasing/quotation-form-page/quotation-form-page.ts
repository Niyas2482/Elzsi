import { HttpErrorResponse } from '@angular/common/http';
import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { PurchasingApi } from '../purchasing.api';
import { DEFAULT_GST, clean, lineAmounts } from '../purchasing.constants';
import { QuotationDto, RequestDto, SupplierDto } from '../purchasing.models';

interface QRow { lineId: number; code: string; name: string; unit: string; qty: number; include: boolean; price: number | null; tax: number | null; }

@Component({
  selector: 'app-quotation-form-page',
  imports: [RouterLink, CurrencyPipe],
  templateUrl: './quotation-form-page.html',
})
export class QuotationFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly request = signal<RequestDto | null>(null);
  readonly quotation = signal<QuotationDto | null>(null);
  readonly suppliers = signal<SupplierDto[]>([]);
  readonly taken = signal<number[]>([]);

  readonly supplierId = signal(0);
  readonly quotationDate = signal(todayIst());
  readonly validUntil = signal('');
  readonly delivery = signal<number | null>(null);
  readonly terms = signal<number | null>(null);
  readonly notes = signal('');
  readonly rows = signal<QRow[]>([]);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.quotation() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() => [this.base(), 'purchasing', 'requests', this.request()?.id ?? '']);

  calc(r: QRow) { return r.include && r.price !== null && r.price >= 0 ? lineAmounts(r.qty, r.price, r.tax ?? 0) : null; }

  readonly totals = computed(() => {
    let sub = 0, tax = 0, count = 0;
    for (const r of this.rows()) {
      const c = this.calc(r);
      if (c) { sub += c.amount; tax += c.tax; count++; }
    }
    return { sub, tax, total: sub + tax, count };
  });

  readonly problems = computed(() => {
    const p: { supplier?: string; date?: string; valid?: string; delivery?: string; terms?: string; list?: string; rows: Record<string, string>[] } = { rows: [] };
    if (!this.isEdit() && !this.supplierId()) p.supplier = 'Choose a supplier.';
    const d = this.quotationDate();
    if (!d) p.date = 'Quotation date is required.';
    else if (d > this.today) p.date = 'The quotation date cannot be in the future.';
    if (this.validUntil() && d && this.validUntil() < d) p.valid = 'Valid-until cannot be earlier than the quotation date.';
    const dl = this.delivery();
    if (dl !== null && (!Number.isInteger(dl) || dl < 0 || dl > 365)) p.delivery = 'Delivery days must be 0 to 365.';
    const tm = this.terms();
    if (tm !== null && (!Number.isInteger(tm) || tm < 0 || tm > 365)) p.terms = 'Payment terms must be 0 to 365 days.';
    if (!this.rows().some((r) => r.include)) p.list = 'Quote at least one line.';

    for (const r of this.rows()) {
      const e: Record<string, string> = {};
      if (r.include) {
        if (r.price === null || r.price < 0) e['price'] = 'Enter the price (0 or more).';
        else if (Math.abs(Math.round(r.price * 10000) / 10000 - r.price) > 1e-9) e['price'] = 'At most 4 decimal places.';
        if (r.tax === null || r.tax < 0 || r.tax > 100) e['tax'] = 'GST must be 0 to 100.';
      }
      p.rows.push(e);
    }
    return p;
  });
  readonly hasProblems = computed(() => {
    const p = this.problems();
    return !!(p.supplier || p.date || p.valid || p.delivery || p.terms || p.list) || p.rows.some((r) => Object.keys(r).length > 0);
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const reqParam = this.route.snapshot.paramMap.get('requestId');
      let request: RequestDto;
      let q: QuotationDto | null = null;

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Quotation not found.' } };
        q = await firstValueFrom(this.api.quotation(id));
        request = await firstValueFrom(this.api.request(q.purchaseRequestId));
      } else {
        const rid = Number(reqParam);
        if (!Number.isInteger(rid) || rid < 1) throw { status: 404, error: { detail: 'Request not found.' } };
        request = await firstValueFrom(this.api.request(rid));
      }
      this.request.set(request);
      this.suppliers.set((await firstValueFrom(this.api.suppliers({ pageSize: 100, isActive: true, sortBy: 'name' }))).items);

      if (q) {
        this.quotation.set(q);
        this.quotationDate.set(q.quotationDate);
        this.validUntil.set(q.validUntil ?? '');
        this.delivery.set(q.deliveryDays);
        this.terms.set(q.paymentTermsDays);
        this.notes.set(q.notes ?? '');
      } else {
        this.taken.set((await firstValueFrom(this.api.quotations(request.id))).map((x) => x.supplierId));
      }

      this.rows.set(request.lines.map((l) => {
        const ql = q?.lines.find((x) => x.purchaseRequestLineId === l.id);
        return {
          lineId: l.id, code: l.materialCode, name: l.materialName, unit: l.unitCode, qty: l.quantity,
          include: q ? !!ql : true, price: ql ? ql.unitPrice : null, tax: ql ? ql.taxPercent : DEFAULT_GST,
        };
      }));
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

  onSupplier(e: Event): void {
    const id = Number(this.value(e));
    this.supplierId.set(id);
    const s = this.suppliers().find((x) => x.id === id);
    if (s && this.terms() === null) this.terms.set(s.paymentTermsDays);   // default from the supplier
    this.touch();
  }
  onDate(e: Event): void { this.quotationDate.set(this.value(e)); this.touch(); }
  onValid(e: Event): void { this.validUntil.set(this.value(e)); this.touch(); }
  onDelivery(e: Event): void { this.delivery.set(this.num(e)); this.touch(); }
  onTerms(e: Event): void { this.terms.set(this.num(e)); this.touch(); }
  onNotes(e: Event): void { this.notes.set(this.value(e)); this.touch(); }

  patch(i: number, change: Partial<QRow>): void {
    this.rows.update((rs) => rs.map((r, idx) => (idx === i ? { ...r, ...change } : r)));
    this.touch();
  }
  onInclude(i: number, e: Event): void { this.patch(i, { include: (e.target as HTMLInputElement).checked }); }
  onPrice(i: number, e: Event): void { this.patch(i, { price: this.num(e) }); }
  onTax(i: number, e: Event): void { this.patch(i, { tax: this.num(e) }); }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;                           // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    this.conflict.set(false);
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }

    const request = this.request()!;
    const lines = this.rows().filter((r) => r.include).map((r) => ({ purchaseRequestLineId: r.lineId, unitPrice: Number(r.price), taxPercent: Number(r.tax) }));
    const body = {
      quotationDate: this.quotationDate(), validUntil: this.validUntil() || null,
      deliveryDays: this.delivery(), paymentTermsDays: this.terms(), notes: clean(this.notes()), lines,
    };

    this.saving.set(true);
    try {
      if (this.isEdit()) await firstValueFrom(this.api.updateQuotation(this.quotation()!.id, { ...body, rowVersion: this.quotation()!.rowVersion }));
      else await firstValueFrom(this.api.createQuotation(request.id, { ...body, supplierId: this.supplierId() }));

      this.dirty.set(false);
      this.toast.success(this.isEdit() ? 'Quotation updated.' : 'Quotation recorded.');
      await this.router.navigate([this.base(), 'purchasing', 'requests', request.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;
      if (he?.status === 409 && he.error?.code === 'concurrency_conflict') {
        this.conflict.set(true);
        this.banner.set('Someone else changed this quotation while you were editing.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }

  async reload(): Promise<void> {
    const q = this.quotation();
    if (!q) return;
    try {
      const fresh = await firstValueFrom(this.api.quotation(q.id));
      this.quotation.set(fresh);
      this.rows.update((rs) => rs.map((r) => {
        const ql = fresh.lines.find((x) => x.purchaseRequestLineId === r.lineId);
        return { ...r, include: !!ql, price: ql ? ql.unitPrice : null, tax: ql ? ql.taxPercent : DEFAULT_GST };
      }));
      this.quotationDate.set(fresh.quotationDate);
      this.validUntil.set(fresh.validUntil ?? '');
      this.delivery.set(fresh.deliveryDays);
      this.terms.set(fresh.paymentTermsDays);
      this.notes.set(fresh.notes ?? '');
      this.dirty.set(false);
      this.banner.set('');
      this.conflict.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
    }
  }
}