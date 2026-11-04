import { DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom, map, startWith } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { InventoryApi } from '../inventory.api';
import { MOVEMENT_HELP, MOVEMENT_LABEL, WINDOW_DAYS, newKey, rulesFor, scaleOk } from '../inventory.constants';
import { CreateMovementBody, LocationDto, MaterialDto, MovementType } from '../inventory.models';

type Direction = 'surplus' | 'shortage';

@Component({
  selector: 'app-movement-form-page',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe],
  templateUrl: './movement-form-page.html',
  styleUrl: './movement-form-page.scss',
})
export class MovementFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly label = (t: MovementType) => MOVEMENT_LABEL[t];

  readonly materials = signal<MaterialDto[]>([]);
  readonly locations = signal<LocationDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);
  readonly available = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly banner = signal('');

  readonly isAdmin = computed(() => this.auth.session()?.roles.includes('Admin') ?? false);
  readonly canAdjust = computed(() => this.auth.hasPermission('inventory.adjust'));
  readonly types = computed<MovementType[]>(() =>
    this.canAdjust() ? ['Receipt', 'Issue', 'Transfer', 'Return', 'Adjustment'] : ['Receipt', 'Issue', 'Transfer', 'Return'],
  );
  readonly minDate = computed(() => (this.canAdjust() ? null : addDays(this.today, -WINDOW_DAYS)));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  // One key for this form. If the button is pressed twice, the server posts only once.
  private readonly key = newKey();

  readonly form = this.fb.group({
    movementType: ['Receipt' as MovementType],
    direction: ['surplus' as Direction],
    materialId: [0],
    quantity: [null as number | null],
    transactionDate: [todayIst()],
    sourceLocationId: [0],
    destinationLocationId: [0],
    projectId: [0],
    reference: ['', [Validators.maxLength(100)]],
    reason: ['', [Validators.maxLength(500)]],
  });

  // The form's current values as a signal, so everything below updates as the person types.
  readonly v = toSignal(
    this.form.valueChanges.pipe(startWith(null), map(() => this.form.getRawValue())),
    { initialValue: this.form.getRawValue() },
  );

  readonly material = computed(() => this.materials().find((m) => m.id === this.v().materialId) ?? null);
  readonly rules = computed(() => rulesFor(this.v().movementType, this.v().direction));
  readonly help = computed(() => MOVEMENT_HELP[this.v().movementType] ?? '');

  // A manager works through his own stores. The warehouse is offered only for a transfer.
  readonly storeOptions = computed(() => {
    const all = this.locations().filter((l) => l.isActive);
    return this.isAdmin() || this.v().movementType === 'Transfer' ? all : all.filter((l) => l.locationType === 'ProjectSite');
  });
  
  readonly canMaster = computed(() => this.auth.hasPermission('inventory.master'));
  readonly noMaterials = computed(() => !this.loading() && this.materials().length === 0);
  readonly noStores = computed(() => !this.loading() && this.storeOptions().length === 0);

  private locationOf(id: number): LocationDto | undefined {
    return this.locations().find((l) => l.id === id);
  }

  // Issuing from a project store belongs to that store's project. From the warehouse, the person must choose.
  readonly issueNeedsProject = computed(() => {
    const v = this.v();
    return v.movementType === 'Issue' && this.locationOf(v.sourceLocationId)?.locationType === 'Warehouse';
  });
  readonly impliedProject = computed(() => {
    const v = this.v();
    return v.movementType === 'Issue' ? (this.locationOf(v.sourceLocationId)?.projectCode ?? null) : null;
  });

  // Everything that is wrong right now, by field. The same rules the API applies; the API has the last word.
  readonly problems = computed(() => {
    const v = this.v();
    const r = this.rules();
    const m = this.material();
    const p: Record<string, string> = {};

    if (!v.materialId) p['materialId'] = 'Choose a material.';

    const q = v.quantity;
    if (q === null || q === undefined || !(Number(q) > 0)) {
      p['quantity'] = 'Quantity must be more than zero.';
    } else if (m && !scaleOk(Number(q), m.unitDecimals)) {
      p['quantity'] = `${m.name} is counted in ${m.unitCode}, which allows ${m.unitDecimals} decimal place(s).`;
    } else if (r.source && this.available() !== null && Number(q) > (this.available() as number)) {
      p['quantity'] = `Only ${this.available()} ${m?.unitCode ?? ''} available in that store.`;
    }

    if (r.source && !v.sourceLocationId) p['sourceLocationId'] = 'Choose the store.';
    if (r.destination && !v.destinationLocationId) p['destinationLocationId'] = 'Choose the store.';

    if (v.movementType === 'Transfer' && v.sourceLocationId && v.sourceLocationId === v.destinationLocationId) {
      p['destinationLocationId'] = 'The two stores must be different.';
    }
    if (v.movementType === 'Transfer' && !this.isAdmin() && v.sourceLocationId && v.destinationLocationId &&
        this.locationOf(v.sourceLocationId)?.locationType === 'Warehouse' && this.locationOf(v.destinationLocationId)?.locationType === 'Warehouse') {
      p['destinationLocationId'] = 'Choose one of your own project stores as one side of the transfer.';
    }

    if (this.issueNeedsProject() && !v.projectId) p['projectId'] = 'Choose the project the material is issued to.';
    if (v.movementType === 'Adjustment' && !v.reason.trim()) p['reason'] = 'Give a reason for the adjustment.';

    if (!v.transactionDate) p['transactionDate'] = 'Date is required.';
    else if (v.transactionDate > this.today) p['transactionDate'] = 'The date cannot be in the future.';
    else if (this.minDate() && v.transactionDate < (this.minDate() as string)) {
      p['transactionDate'] = `Only an admin can enter movements older than ${WINDOW_DAYS} days.`;
    }
    return p;
  });

  // The "available" lookup runs only when the material or the source store changes, not on every key press.
  private readonly availKey = computed(() => {
    const v = this.v();
    return this.rules().source && v.materialId && v.sourceLocationId ? `${v.materialId}:${v.sourceLocationId}` : '';
  });
  private seq = 0;

  constructor() {
    effect(() => {
      const k = this.availKey();
      untracked(() => void this.loadAvailable(k));
    });

    // Changing the type clears the store fields, so a stale choice can never be sent.
    this.form.controls.movementType.valueChanges.subscribe(() => {
      this.form.patchValue({ sourceLocationId: 0, destinationLocationId: 0, projectId: 0, direction: 'surplus' }, { emitEvent: true });
    });
    this.form.controls.direction.valueChanges.subscribe(() => {
      this.form.patchValue({ sourceLocationId: 0, destinationLocationId: 0 }, { emitEvent: true });
    });
  }

  async ngOnInit(): Promise<void> {
    try {
      const [materials, locations] = await Promise.all([
        firstValueFrom(this.api.materials({ pageSize: 100, isActive: true, sortBy: 'name' })),
        firstValueFrom(this.api.locations(false)),
      ]);
      this.materials.set(materials.items);
      this.locations.set(locations);

      try {
        this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items.filter((p) => p.status !== 'Completed'));
      } catch { /* only needed for an issue from the warehouse */ }

      this.applyPresets();
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  // Links from other pages can open this form with a type, a material or a store already chosen.
  private applyPresets(): void {
    const qp = this.route.snapshot.queryParamMap;
    const type = qp.get('type') as MovementType;
    if (this.types().includes(type)) this.form.controls.movementType.setValue(type);

    const mid = Number(qp.get('materialId'));
    if (mid && this.materials().some((m) => m.id === mid)) this.form.controls.materialId.setValue(mid);

    const lid = Number(qp.get('locationId'));
    if (lid && this.locations().some((l) => l.id === lid)) {
      const r = this.rules();
      if (r.source) this.form.controls.sourceLocationId.setValue(lid);
      else if (r.destination) this.form.controls.destinationLocationId.setValue(lid);
    }
    this.form.markAsPristine();
  }

  private async loadAvailable(key: string): Promise<void> {
    const my = ++this.seq;
    if (!key) {
      this.available.set(null);
      return;
    }
    const [materialId, locationId] = key.split(':').map(Number);
    try {
      const res = await firstValueFrom(this.api.balances({ materialId, locationId, pageSize: 1 }));
      if (my === this.seq) this.available.set(res.items.length ? res.items[0].quantity : 0);
    } catch {
      if (my === this.seq) this.available.set(null);
    }
  }

  shown(name: string): boolean {
    return this.submitted() || !!this.form.get(name)?.touched;
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;                           // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    if (Object.keys(this.problems()).length > 0) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    const v = this.form.getRawValue();
    const r = this.rules();
    const body: CreateMovementBody = {
      movementType: v.movementType,
      materialId: v.materialId,
      projectId: this.issueNeedsProject() ? v.projectId : null,
      sourceLocationId: r.source ? v.sourceLocationId : null,
      destinationLocationId: r.destination ? v.destinationLocationId : null,
      quantity: Number(v.quantity),
      transactionDate: v.transactionDate,
      reference: v.reference.trim() || null,
      reason: v.reason.trim() || null,
      idempotencyKey: this.key,
    };

    this.saving.set(true);
    try {
      await firstValueFrom(this.api.postMovement(body));
      this.form.markAsPristine();
      this.toast.success(`${MOVEMENT_LABEL[v.movementType]} saved.`);
      await this.router.navigate([this.base(), 'inventory', 'movements']);
    } catch (e) {
      this.banner.set(messageFrom(e));
    } finally {
      this.saving.set(false);
    }
  }
}