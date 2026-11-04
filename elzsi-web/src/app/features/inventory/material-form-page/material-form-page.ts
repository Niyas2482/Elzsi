import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { maxDecimals } from '../../../shared/validators/money.validator';
import { InventoryApi } from '../inventory.api';
import { scaleOk } from '../inventory.constants';
import { CategoryDto, MaterialDto, SaveMaterialBody, UnitDto } from '../inventory.models';

const LABELS: Record<string, string> = {
  name: 'Material name', categoryId: 'Category', unitId: 'Unit', standardUnitCost: 'Cost',
  minimumStock: 'Minimum stock', description: 'Description',
};

const OVERRIDES: Record<string, Record<string, string>> = {
  categoryId: { min: 'Choose a category.' },
  unitId: { min: 'Choose a unit.' },
  standardUnitCost: { min: 'Cost cannot be negative.', required: 'Cost is required.' },
  minimumStock: { min: 'Minimum stock cannot be negative.', required: 'Minimum stock is required.' },
};

@Component({
  selector: 'app-material-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './material-form-page.html',
  styleUrl: './material-form-page.scss',
})
export class MaterialFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly categories = signal<CategoryDto[]>([]);
  readonly units = signal<UnitDto[]>([]);
  readonly material = signal<MaterialDto | null>(null);
  readonly materialId = signal<number | null>(null);

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.materialId() !== null);
    // A material needs at least one category and one unit.
  readonly missingSetup = computed(() => !this.loading() && (this.categories().length === 0 || this.units().length === 0));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'inventory', 'materials', this.materialId()] : [this.base(), 'inventory', 'materials'],
  );

  // The minimum stock must fit the unit: bags allow no decimals, kilograms allow two.
  private readonly fitsUnit = (c: AbstractControl): ValidationErrors | null => {
    const value = Number(c.value);
    return c.value === null || c.value === '' || scaleOk(value, this.unitDecimals()) ? null : { scale: true };
  };

  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    categoryId: [0, [Validators.min(1)]],
    unitId: [0, [Validators.min(1)]],
    standardUnitCost: [0, [Validators.required, Validators.min(0), Validators.max(1_000_000_000), maxDecimals(4)]],
    minimumStock: [0, [Validators.required, Validators.min(0), Validators.max(1_000_000_000), maxDecimals(3), this.fitsUnit]],
    description: ['', [Validators.maxLength(500)]],
  });

  constructor() {
    // Changing the unit changes how many decimals the minimum stock may have.
    this.form.controls.unitId.valueChanges.subscribe(() => this.form.controls.minimumStock.updateValueAndValidity());
  }

  unitDecimals(): number {
    const id = this.form?.controls.unitId.value;
    return this.units().find((u) => u.id === id)?.decimalPlaces ?? 3;
  }

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const [categories, units] = await Promise.all([firstValueFrom(this.api.categories(false)), firstValueFrom(this.api.units(false))]);
      this.categories.set(categories);
      this.units.set(units);

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Material not found.' } };
        const detail = await firstValueFrom(this.api.material(id));
        const m = detail.material;
        this.materialId.set(id);
        // Keep the current category and unit visible even if they were switched off later.
        if (!categories.some((c) => c.id === m.categoryId))
          this.categories.update((l) => [...l, { id: m.categoryId, name: m.categoryName, isActive: false, materialCount: 0 }]);
        if (!units.some((u) => u.id === m.unitId))
          this.units.update((l) => [...l, { id: m.unitId, code: m.unitCode, name: m.unitCode, decimalPlaces: m.unitDecimals, isActive: false }]);
        if (m.hasMovements) this.form.controls.unitId.disable({ emitEvent: false });   // the API refuses a unit change once stock has moved
        this.fill(m);
      }
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  err(name: string): string | null {
    const own = errorText(this.form.get(name), LABELS[name], OVERRIDES[name]);
    if (own) return own;
    const c = this.form.get(name);
    if (name === 'minimumStock' && c?.hasError('scale') && (c.touched || c.dirty)) {
      const d = this.unitDecimals();
      return d === 0 ? 'This unit allows whole numbers only.' : `This unit allows at most ${d} decimal place(s).`;
    }
    return null;
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;                           // stops double submits
    this.banner.set('');
    this.conflict.set(false);
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    this.saving.set(true);
    try {
      const v = this.form.getRawValue();
      const body: SaveMaterialBody = {
        name: v.name.trim(),
        categoryId: v.categoryId,
        unitId: v.unitId,
        standardUnitCost: Number(v.standardUnitCost),
        minimumStock: Number(v.minimumStock),
        description: v.description.trim() || null,
      };

      const saved = this.isEdit()
        ? await firstValueFrom(this.api.updateMaterial(this.materialId()!, { ...body, rowVersion: this.material()!.rowVersion }))
        : await firstValueFrom(this.api.createMaterial(body));

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Material updated.' : `Material ${saved.material.materialCode} created.`);
      await this.router.navigate([this.base(), 'inventory', 'materials', saved.material.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
    }
  }

  /** Loads the latest version after someone else changed the material. */
  async reload(): Promise<void> {
    const id = this.materialId();
    if (id === null) return;
    try {
      this.fill((await firstValueFrom(this.api.material(id))).material);
      this.banner.set('');
      this.conflict.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
    }
  }

  private handleSaveError(err: unknown): void {
    const e = err as HttpErrorResponse;
    const body = e?.error;

    if (e?.status === 400 && body?.errors) {
      const unmatched = applyServerErrors(this.form, body.errors as Record<string, string[]>);
      this.banner.set(unmatched[0] ?? 'Please fix the highlighted fields.');
      return;
    }
    if (e?.status === 409 && body?.code === 'concurrency_conflict') {
      this.conflict.set(true);
      this.banner.set('Someone else changed this material while you were editing.');
      return;
    }
    if (e?.status === 409) {
      const name = this.form.controls.name;
      name.setErrors({ server: body?.detail ?? 'A material with this name already exists.' });
      name.markAsTouched();
      this.banner.set(body?.detail ?? 'A material with this name already exists.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(m: MaterialDto): void {
    this.material.set(m);
    this.form.reset({
      name: m.name,
      categoryId: m.categoryId,
      unitId: m.unitId,
      standardUnitCost: m.standardUnitCost,
      minimumStock: m.minimumStock,
      description: m.description ?? '',
    });
  }
}