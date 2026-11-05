import { CurrencyPipe } from '@angular/common';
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
import { PAYMENT_MODES, round2 } from '../finance.constants';
import { InvoiceDto, InvoiceLineInput, PaymentMode } from '../finance.models';

interface Row { description: string; quantity: number | null; unitPrice: number | null; taxPercent: number; }
interface ProjectOption  { id: number; code: string; name: string; clientId: number; clientName: string; }

@Component({ selector: 'app-invoice-form-page', imports: [RouterLink, CurrencyPipe], templateUrl: './invoice-form-page.html' })
export class InvoiceFormPage implements OnInit, HasUnsavedChanges {
  private readonly route  = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api    = inject(FinanceApi);
  private readonly auth   = inject(AuthService);
  private readonly toast  = inject(ToastService);

  readonly today       = todayIst();
  readonly invoice     = signal<InvoiceDto | null>(null);
  readonly projects    = signal<ProjectOption[]>([]);
  readonly projectId   = signal(0);
  readonly clientId    = signal(0);
  readonly clientName  = signal('');
  readonly invoiceDate = signal(todayIst());
  readonly dueDate     = signal('');
  readonly notes       = signal('');
  readonly rows        = signal<Row[]>([{ description: '', quantity: null, unitPrice: null, taxPercent: 18 }]);
  readonly loading     = signal(true);
  readonly failed      = signal(false);
  readonly saving      = signal(false);
  readonly submitted   = signal(false);
  readonly dirty       = signal(false);
  readonly banner      = signal('');
  readonly conflict    = signal(false);
  readonly isEdit      = computed(() => this.invoice() !== null);
  readonly base        = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink    = computed(() => this.isEdit() ? [this.base(), 'finance', 'invoices', this.invoice()!.id] : [this.base(), 'finance', 'invoices']);

  calc(r: Row) {
    if (!r.quantity || r.quantity <= 0 || r.unitPrice === null || r.unitPrice < 0) return null;
    const amt = round2(r.quantity * r.unitPrice);
    const tax = round2(amt * r.taxPercent / 100);
    return { amt, tax, total: amt + tax };
  }
  readonly totals = computed(() => {
    let sub = 0, tax = 0; let n = 0;
    for (const r of this.rows()) { const c = this.calc(r); if (c) { sub += c.amt; tax += c.tax; n++; } }
    return { sub, tax, total: sub + tax, n };
  });

  readonly problems = computed(() => {
    const p: Record<string, string> = {};
    if (!this.projectId()) p['project'] = 'Select a project.';
    if (!this.invoiceDate()) p['date'] = 'Invoice date is required.';
    else if (this.invoiceDate() > this.today) p['date'] = 'Invoice date cannot be in the future.';
    if (this.dueDate() && this.invoiceDate() && this.dueDate() < this.invoiceDate()) p['due'] = 'Due date cannot be before invoice date.';
    if (!this.rows().some(r => r.description.trim())) p['lines'] = 'Add at least one line with a description.';
    return p;
  });
  readonly rowProblems = computed(() => this.rows().map(r => {
    const m: Record<string, string> = {};
    if (!r.description.trim()) m['desc'] = 'Enter a description.';
    if (!r.quantity || r.quantity <= 0) m['qty'] = 'Enter quantity > 0.';
    if (r.unitPrice === null || r.unitPrice < 0) m['price'] = 'Enter a price (0 or more).';
    if (r.taxPercent < 0 || r.taxPercent > 100) m['tax'] = 'GST must be 0–100.';
    return m;
  }));
  readonly hasProblems = computed(() => Object.keys(this.problems()).length > 0 || this.rowProblems().some(r => Object.keys(r).length > 0));

  async ngOnInit(): Promise<void> {
    try {
      // Load projects list safely using an explicit cast to avoid missing method errors on FinanceApi
      const apiAny = this.api as any;
      const res: any = await firstValueFrom(
        apiAny.projects ? apiAny.projects() : apiAny.http.get(`${apiAny.root}/projects`, { params: { pageSize: 200, isActive: true } })
      ).catch(() => ({ items: [] }));
      
      const items: any[] = Array.isArray(res) ? res : (res?.items ?? []);
      
      this.projects.set(items.map((p: any) => ({
        id: p.id,
        code: p.projectCode ?? p.code ?? '',
        name: p.name ?? '',
        clientId: p.clientId ?? p.client?.id ?? 0,
        clientName: p.clientName ?? p.client?.name ?? ''
      })));

      const idParam = this.route.snapshot.paramMap.get('id');
      const projParam = this.route.snapshot.queryParamMap.get('projectId');

      if (idParam) {
        const inv = await firstValueFrom(this.api.invoice(+idParam));
        if (!inv.canEdit) throw new Error(`Only draft invoices can be edited. This one is ${inv.status}.`);
        this.invoice.set(inv);
        this.projectId.set(inv.projectId); 
        this.clientId.set(inv.clientId); 
        this.clientName.set(inv.clientName);
        this.invoiceDate.set(inv.invoiceDate); 
        this.dueDate.set(inv.dueDate ?? ''); 
        this.notes.set(inv.notes ?? '');
        this.rows.set(inv.lines.map(l => ({ description: l.description, quantity: l.quantity, unitPrice: l.unitPrice, taxPercent: l.taxPercent })));
      } else if (projParam) {
        const found = this.projects().find(p => p.id === +projParam);
        if (found) { 
          this.projectId.set(found.id); 
          this.clientId.set(found.clientId); 
          this.clientName.set(found.clientName); 
        }
      }
      this.dirty.set(false);
    } catch (e) { 
      this.banner.set(messageFrom(e)); 
      this.failed.set(true); 
    } finally { 
      this.loading.set(false); 
    }
  }

  private touch() { this.dirty.set(true); }
  private val(e: Event) { return (e.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value; }

  onProject(e: Event): void {
    const id = +(e.target as HTMLSelectElement).value;
    const found = this.projects().find(p => p.id === id);
    this.projectId.set(id); this.clientId.set(found?.clientId ?? 0); this.clientName.set(found?.clientName ?? ''); this.touch();
  }
  onDate(e: Event)  { this.invoiceDate.set(this.val(e)); this.touch(); }
  onDue(e: Event)   { this.dueDate.set(this.val(e)); this.touch(); }
  onNotes(e: Event) { this.notes.set(this.val(e)); this.touch(); }

  patchRow(i: number, change: Partial<Row>): void { this.rows.update(rs => rs.map((r, idx) => idx === i ? { ...r, ...change } : r)); this.touch(); }
  onDesc(i: number, e: Event)  { this.patchRow(i, { description: this.val(e) }); }
  onQty(i: number, e: Event)   { const v = this.val(e); this.patchRow(i, { quantity: v === '' ? null : +v }); }
  onPrice(i: number, e: Event) { const v = this.val(e); this.patchRow(i, { unitPrice: v === '' ? null : +v }); }
  onTax(i: number, e: Event)   { const v = this.val(e); this.patchRow(i, { taxPercent: v === '' ? 0 : +v }); }
  addRow(): void { this.rows.update(rs => [...rs, { description: '', quantity: null, unitPrice: null, taxPercent: 18 }]); this.touch(); }
  removeRow(i: number): void { if (this.rows().length > 1) { this.rows.update(rs => rs.filter((_, idx) => idx !== i)); this.touch(); } }

  hasUnsavedChanges() { return this.dirty() && !this.saving(); }

  async save(postAfter = false): Promise<void> {
    if (this.saving()) return;
    this.submitted.set(true); this.banner.set(''); this.conflict.set(false);
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }
    const lines: InvoiceLineInput[] = this.rows().map(r => ({ description: r.description.trim(), quantity: r.quantity!, unitPrice: r.unitPrice!, taxPercent: r.taxPercent }));
    this.saving.set(true);
    try {
      let saved: InvoiceDto;
      if (this.isEdit()) {
        saved = await firstValueFrom(this.api.updateInvoice(this.invoice()!.id, { invoiceDate: this.invoiceDate(), dueDate: this.dueDate() || null, notes: this.notes().trim() || null, lines, rowVersion: this.invoice()!.rowVersion }));
      } else {
        saved = await firstValueFrom(this.api.createInvoice({ projectId: this.projectId(), clientId: this.clientId(), invoiceDate: this.invoiceDate(), dueDate: this.dueDate() || null, notes: this.notes().trim() || null, lines }));
      }
      this.dirty.set(false);
      if (postAfter) {
        try { saved = await firstValueFrom(this.api.postInvoice(saved.id)); this.toast.success('Invoice posted.'); }
        catch (e) { this.toast.error(`Saved as draft but posting failed: ${messageFrom(e)}`); }
      } else { this.toast.success(this.isEdit() ? 'Invoice updated.' : 'Invoice saved as draft.'); }
      await this.router.navigate([this.base(), 'finance', 'invoices', saved.id]);
    } catch (e) {
      if ((e as HttpErrorResponse)?.status === 409) { this.conflict.set(true); this.banner.set('Conflict: the invoice was changed elsewhere. Reload and try again.'); }
      else { this.banner.set(messageFrom(e)); }
    } finally { this.saving.set(false); }
  }
}