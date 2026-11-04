import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { InventoryApi } from '../../inventory/inventory.api';
import { scaleOk } from '../../inventory/inventory.constants';
import { MaterialDto } from '../../inventory/inventory.models';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { PurchasingApi } from '../purchasing.api';
import { clean } from '../purchasing.constants';
import { Priority, RequestDto } from '../purchasing.models';

interface Row { materialId: number; quantity: number | null; note: string; }

@Component({
  selector: 'app-request-form-page',
  imports: [RouterLink],
  templateUrl: './request-form-page.html',
})
export class RequestFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly inventory = inject(InventoryApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly materials = signal<MaterialDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);
  readonly request = signal<RequestDto | null>(null);

  readonly projectId = signal(0);
  readonly requiredBy = signal(addDays(todayIst(), 7));
  readonly priority = signal<Priority>('Normal');
  readonly notes = signal('');
  readonly rows = signal<Row[]>([{ materialId: 0, quantity: null, note: '' }]);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.request() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() => (this.isEdit() ? [this.base(), 'purchasing', 'requests', this.request()!.id] : [this.base(), 'purchasing', 'requests']));

  mat(id: number): MaterialDto | undefined { return this.materials().find((m) => m.id === id); }

  // Everything that is wrong right now. The same rules the API applies; the API has the last word.
  readonly problems = computed(() => {
    const p: { project?: string; date?: string; rows: Record<string, string>[] } = { rows: [] };
    if (!this.isEdit() && !this.projectId()) p.project = 'Select a project.';
    const d = this.requiredBy();
    if (!d) p.date = 'Required-by date is required.';
    else if (d < this.today) p.date = 'The required-by date cannot be in the past.';

    const seen = new Set<number>();
    for (const r of this.rows()) {
      const e: Record<string, string> = {};
      if (!r.materialId) e['material'] = 'Choose a material.';
      else if (seen.has(r.materialId)) e['material'] = 'This material is already on the list.';
      else seen.add(r.materialId);

      const m = this.mat(r.materialId);
      if (r.quantity === null || !(r.quantity > 0)) e['quantity'] = 'Quantity must be more than zero.';
      else if (m && !scaleOk(r.quantity, m.unitDecimals)) e['quantity'] = `${m.unitCode} allows ${m.unitDecimals} decimal place(s).`;
      p.rows.push(e);
    }
    return p;
  });
  readonly hasProblems = computed(() => {
    const p = this.problems();
    return !!p.project || !!p.date || p.rows.some((r) => Object.keys(r).length > 0);
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const [materials, projects] = await Promise.all([
        firstValueFrom(this.inventory.materials({ pageSize: 100, isActive: true, sortBy: 'name' })),
        firstValueFrom(this.projectsApi.list({ pageSize: 100 })),
      ]);
      this.materials.set(materials.items);
      this.projects.set(projects.items.filter((p) => p.status !== 'Completed'));

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Request not found.' } };
        this.fill(await firstValueFrom(this.api.request(id)));
      } else if (this.projects().length === 1) {
        this.projectId.set(this.projects()[0].id);
      }
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private fill(r: RequestDto): void {
    this.request.set(r);
    this.projectId.set(r.projectId);
    this.requiredBy.set(r.requiredByDate < this.today ? this.today : r.requiredByDate);
    this.priority.set(r.priority);
    this.notes.set(r.notes ?? '');
    this.rows.set(r.lines.map((l) => ({ materialId: l.materialId, quantity: l.quantity, note: l.note ?? '' })));
    this.dirty.set(false);
  }

  // ---- editing ----
  private touch(): void { this.dirty.set(true); }
  private value(e: Event): string { return (e.target as HTMLInputElement).value; }

  onProject(e: Event): void { this.projectId.set(Number(this.value(e))); this.touch(); }
  onDate(e: Event): void { this.requiredBy.set(this.value(e)); this.touch(); }
  onPriority(e: Event): void { this.priority.set(this.value(e) as Priority); this.touch(); }
  onNotes(e: Event): void { this.notes.set(this.value(e)); this.touch(); }

  patch(i: number, change: Partial<Row>): void {
    this.rows.update((rs) => rs.map((r, idx) => (idx === i ? { ...r, ...change } : r)));
    this.touch();
  }
  onMaterial(i: number, e: Event): void { this.patch(i, { materialId: Number(this.value(e)) }); }
  onQuantity(i: number, e: Event): void { const v = this.value(e); this.patch(i, { quantity: v === '' ? null : Number(v) }); }
  onNote(i: number, e: Event): void { this.patch(i, { note: this.value(e) }); }
  addRow(): void { this.rows.update((rs) => [...rs, { materialId: 0, quantity: null, note: '' }]); this.touch(); }
  removeRow(i: number): void { this.rows.update((rs) => rs.filter((_, idx) => idx !== i)); this.touch(); }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(submitAfter: boolean): Promise<void> {
    if (this.saving()) return;                           // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    this.conflict.set(false);
    if (this.rows().length === 0) { this.banner.set('Add at least one material.'); return; }
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }

    const lines = this.rows().map((r) => ({ materialId: r.materialId, quantity: Number(r.quantity), note: clean(r.note) }));
    const body = { requiredByDate: this.requiredBy(), priority: this.priority(), notes: clean(this.notes()), lines };

    this.saving.set(true);
    try {
      let saved = this.isEdit()
        ? await firstValueFrom(this.api.updateRequest(this.request()!.id, { ...body, rowVersion: this.request()!.rowVersion }))
        : await firstValueFrom(this.api.createRequest({ ...body, projectId: this.projectId() }));
      this.dirty.set(false);

      if (submitAfter) {
        try {
          saved = await firstValueFrom(this.api.submitRequest(saved.id));
          this.toast.success('Request submitted for approval.');
        } catch (e) {
          this.toast.error(`Saved, but it could not be submitted: ${messageFrom(e)}`);
        }
      } else {
        this.toast.success(this.isEdit() ? 'Request updated.' : 'Draft saved.');
      }
      await this.router.navigate([this.base(), 'purchasing', 'requests', saved.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;
      if (he?.status === 409 && he.error?.code === 'concurrency_conflict') {
        this.conflict.set(true);
        this.banner.set('Someone else changed this request while you were editing.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }

  async reload(): Promise<void> {
    const r = this.request();
    if (!r) return;
    try {
      this.fill(await firstValueFrom(this.api.request(r.id)));
      this.banner.set('');
      this.conflict.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
    }
  }
}