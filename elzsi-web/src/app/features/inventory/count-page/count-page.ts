import { DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom, map, startWith } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { InventoryApi } from '../inventory.api';
import { newKey, scaleOk } from '../inventory.constants';
import { LocationDto, MaterialDto } from '../inventory.models';

@Component({
  selector: 'app-count-page',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe],
  templateUrl: './count-page.html',
  styleUrl: './count-page.scss',
})
export class CountPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly materials = signal<MaterialDto[]>([]);
  readonly locations = signal<LocationDto[]>([]);
  readonly system = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly banner = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  private readonly key = newKey();

  readonly form = this.fb.group({
    materialId: [0],
    locationId: [0],
    countedQuantity: [null as number | null],
    reason: [''],
  });

  readonly v = toSignal(
    this.form.valueChanges.pipe(startWith(null), map(() => this.form.getRawValue())),
    { initialValue: this.form.getRawValue() },
  );

  readonly material = computed(() => this.materials().find((m) => m.id === this.v().materialId) ?? null);

  // How far the shelf is from the system: the amount a count would post.
  readonly difference = computed(() => {
    const counted = this.v().countedQuantity;
    const system = this.system();
    return counted === null || counted === undefined || system === null ? null : Number(counted) - system;
  });

  readonly problems = computed(() => {
    const v = this.v();
    const m = this.material();
    const p: Record<string, string> = {};
    if (!v.materialId) p['materialId'] = 'Choose a material.';
    if (!v.locationId) p['locationId'] = 'Choose the store you counted.';
    const q = v.countedQuantity;
    if (q === null || q === undefined || Number(q) < 0 || Number.isNaN(Number(q))) p['countedQuantity'] = 'Enter the quantity you counted (0 or more).';
    else if (m && !scaleOk(Number(q), m.unitDecimals)) p['countedQuantity'] = `${m.name} is counted in ${m.unitCode}, which allows ${m.unitDecimals} decimal place(s).`;
    return p;
  });

  private readonly systemKey = computed(() => {
    const v = this.v();
    return v.materialId && v.locationId ? `${v.materialId}:${v.locationId}` : '';
  });
  private seq = 0;

  constructor() {
    effect(() => {
      const k = this.systemKey();
      untracked(() => void this.loadSystem(k));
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
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private async loadSystem(key: string): Promise<void> {
    const my = ++this.seq;
    if (!key) {
      this.system.set(null);
      return;
    }
    const [materialId, locationId] = key.split(':').map(Number);
    try {
      const res = await firstValueFrom(this.api.balances({ materialId, locationId, pageSize: 1 }));
      if (my === this.seq) this.system.set(res.items.length ? res.items[0].quantity : 0);
    } catch {
      if (my === this.seq) this.system.set(null);
    }
  }

  shown(name: string): boolean {
    return this.submitted() || !!this.form.get(name)?.touched;
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;
    this.submitted.set(true);
    this.banner.set('');
    if (Object.keys(this.problems()).length > 0) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    const v = this.form.getRawValue();
    this.saving.set(true);
    try {
      const result = await firstValueFrom(this.api.count({
        materialId: v.materialId,
        locationId: v.locationId,
        countedQuantity: Number(v.countedQuantity),
        reason: v.reason.trim() || null,
        idempotencyKey: this.key,
      }));

      this.form.markAsPristine();
      if (result.noDifference) {
        this.toast.info('The count matches the system. Nothing was posted.');
      } else {
        const d = result.countedQuantity - result.systemQuantity;
        this.toast.success(`Stock count saved: ${d > 0 ? 'surplus' : 'shortage'} of ${Math.abs(d)} ${this.material()?.unitCode ?? ''} posted.`);
      }
      await this.router.navigate([this.base(), 'inventory', 'movements']);
    } catch (e) {
      this.banner.set(messageFrom(e));
    } finally {
      this.saving.set(false);
    }
  }
}