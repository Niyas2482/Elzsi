import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { FinanceApi } from '../finance.api';
import { round2 } from '../finance.constants';
import { BillableLineDto, BillDto, BillLineInput } from '../finance.models';

interface Row extends BillableLineDto { qty: number | null; price: number | null; include: boolean; }

@Component({ selector: 'app-bill-form-page', imports: [RouterLink, CurrencyPipe, DecimalPipe], templateUrl: './bill-form-page.html' })
export class BillFormPage implements OnInit, HasUnsavedChanges {
  private readonly route  = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api    = inject(FinanceApi);
  private readonly auth   = inject(AuthService);
  private readonly toast  = inject(ToastService);

  readonly today    = todayIst();
  readonly bill     = signal<BillDto | null>(null);
  readonly rows     = signal<Row[]>([]);
  readonly orderId  = signal(0);
  readonly invoice  = signal('');
  readonly billDate = signal(todayIst());
  readonly dueDate  = signal('');
  readonly notes    = signal('');
  readonly loading  = signal(true);
  readonly failed   = signal(false);
  readonly saving   = signal(false);
  readonly submitted = signal(false);
  readonly dirty    = signal(false);
  readonly banner   = signal('');
  readonly conflict = signal(false);
  readonly isEdit   = computed(() => this.bill() !== null);
  readonly base     = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() => this.isEdit() ? [this.base(), 'finance', 'bills', this.bill()!.id] : [this.base(), 'finance', 'bills']);

  calc(r: Row) {
    if (!r.include || !r.qty || r.qty <= 0 || r.price === null || r.price < 0) return null;
    const amt = round2(r.qty * r.price);
    const tax = round2(amt * r.taxPercent / 100);
    return { amt, tax, total: amt + tax };
  }

  readonly totals = computed(() => {
    let sub = 0, tax = 0, n = 0;
    for (const r of this.rows()) { const c = this.calc(r); if (c) { sub += c.amt; tax += c.tax; n++; } }
    return { sub, tax, total: sub + tax, n };
  });

  readonly problems = computed(() => {
    const p: Record<string, string> = {};
    if (!this.invoice().trim()) p['inv'] = 'Enter the supplier\'s invoice number.';
    if (!this.billDate()) p['date'] = 'Bill date is required.';
    else if (this.billDate() > this.today) p['date'] = 'Bill date cannot be in the future.';
    if (this.dueDate() && this.billDate() && this.dueDate() < this.billDate()) p['due'] = 'Due date cannot be before bill date.';
    if (!this.rows().some(r => r.include)) p['lines'] = 'Tick at least one line.';
    return p;
  });

  readonly rowProblems = computed(() => this.rows().map(r => {
    const m: Record<string, string> = {};
    if (!r.include) return m;
    if (!r.qty || r.qty <= 0) m['qty'] = 'Enter a quantity > 0.';
    else if (r.unitDecimals === 0 && !Number.isInteger(r.qty)) m['qty'] = `${r.unitCode} has no decimals.`;
    else if (r.qty > r.billableQuantity) m['qty'] = `Only ${r.billableQuantity} ${r.unitCode} can be billed.`;
    if (r.price === null || r.price < 0) m['price'] = 'Enter a price (0 or more).';
    else if (r.price > r.unitPrice) m['price'] = `Cannot exceed order price ${r.unitPrice}.`;
    return m;
  }));

  readonly hasProblems = computed(() => Object.keys(this.problems()).length > 0 || this.rowProblems().some(r => Object.keys(r).length > 0));

  async ngOnInit(): Promise<void> {
    try {
      const idParam    = this.route.snapshot.paramMap.get('id');
      const orderParam = this.route.snapshot.queryParamMap.get('orderId');
      if (idParam) {
        const id = +idParam;
        const b  = await firstValueFrom(this.api.bill(id));
        if (!b.canEdit) throw new Error(`Only a draft bill can be edited. This one is ${b.status}.`);
        this.bill.set(b); this.orderId.set(b.purchaseOrderId);
        this.invoice.set(b.supplierInvoiceNumber); this.billDate.set(b.billDate);
        this.dueDate.set(b.dueDate ?? ''); this.notes.set(b.notes ?? '');
        const bl = await firstValueFrom(this.api.billableLines(b.purchaseOrderId));
        this.rows.set(bl.map(l => {
          const ex = b.lines.find(x => x.purchaseOrderLineId === l.purchaseOrderLineId);
          return { ...l, billableQuantity: l.billableQuantity + (ex?.quantity ?? 0), include: !!ex, qty: ex?.quantity ?? null, price: ex?.unitPrice ?? l.unitPrice };
        }));
      } else {
        const oid = +(orderParam ?? '0');
        if (!oid) throw new Error('Choose an order to bill from the purchasing section.');
        this.orderId.set(oid);
        const bl = await firstValueFrom(this.api.billableLines(oid));
        this.rows.set(bl.map(l => ({ ...l, include: l.billableQuantity > 0, qty: l.billableQuantity > 0 ? l.billableQuantity : null, price: l.unitPrice })));
      }
      this.dirty.set(false);
    } catch (e) { this.banner.set(messageFrom(e)); this.failed.set(true); }
    finally { this.loading.set(false); }
  }

  private touch() { this.dirty.set(true); }
  private val(e: Event) { return (e.target as HTMLInputElement).value; }
  onInvoice(e: Event) { this.invoice.set(this.val(e)); this.touch(); }
  onDate(e: Event)    { this.billDate.set(this.val(e)); this.touch(); }
  onDue(e: Event)     { this.dueDate.set(this.val(e)); this.touch(); }
  onNotes(e: Event)   { this.notes.set(this.val(e)); this.touch(); }
  patch(i: number, change: Partial<Row>) { this.rows.update(rs => rs.map((r, idx) => idx === i ? { ...r, ...change } : r)); this.touch(); }
  onInclude(i: number, e: Event) { this.patch(i, { include: (e.target as HTMLInputElement).checked }); }
  onQty(i: number, e: Event)     { const v = this.val(e); this.patch(i, { qty: v === '' ? null : +v }); }
  onPrice(i: number, e: Event)   { const v = this.val(e); this.patch(i, { price: v === '' ? null : +v }); }
  hasUnsavedChanges() { return this.dirty() && !this.saving(); }

  async save(postAfter = false): Promise<void> {
    if (this.saving()) return;
    this.submitted.set(true); this.banner.set(''); this.conflict.set(false);
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }
    const lines: BillLineInput[] = this.rows().filter(r => r.include).map(r => ({ purchaseOrderLineId: r.purchaseOrderLineId, quantity: r.qty!, unitPrice: r.price! }));
    const body = { supplierInvoiceNumber: this.invoice().trim(), billDate: this.billDate(), dueDate: this.dueDate() || null, notes: this.notes().trim() || null, lines };
    this.saving.set(true);
    try {
      let saved = this.isEdit()
        ? await firstValueFrom(this.api.updateBill(this.bill()!.id, { ...body, rowVersion: this.bill()!.rowVersion }))
        : await firstValueFrom(this.api.createBill(this.orderId(), body));
      this.dirty.set(false);
      if (postAfter) {
        try { saved = await firstValueFrom(this.api.postBill(saved.id)); this.toast.success('Bill posted.'); }
        catch (e) { this.toast.error(`Saved as draft but posting failed: ${messageFrom(e)}`); }
      } else { this.toast.success(this.isEdit() ? 'Bill updated.' : 'Bill saved as draft.'); }
      await this.router.navigate([this.base(), 'finance', 'bills', saved.id]);
    } catch (e) {
      if ((e as HttpErrorResponse)?.status === 409) { this.conflict.set(true); this.banner.set('Conflict: someone else changed this bill or order. Reload and try again.'); }
      else { this.banner.set(messageFrom(e)); }
    } finally { this.saving.set(false); }
  }
}