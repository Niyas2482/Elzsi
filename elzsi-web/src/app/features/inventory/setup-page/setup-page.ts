import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { InventoryApi } from '../inventory.api';
import { CategoryDto, LocationDto, LocationType, UnitDto } from '../inventory.models';
import { InventoryTabs } from '../inventory-tabs/inventory-tabs';

type Tab = 'stores' | 'units' | 'categories';

@Component({
  selector: 'app-setup-page',
  imports: [ReactiveFormsModule, InventoryTabs],
  templateUrl: './setup-page.html',
  styleUrl: './setup-page.scss',
})
export class SetupPage implements OnInit {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly api = inject(InventoryApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly toast = inject(ToastService);

  readonly tab = signal<Tab>('stores');
  readonly stores = signal<LocationDto[]>([]);
  readonly units = signal<UnitDto[]>([]);
  readonly categories = signal<CategoryDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);

  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly formError = signal('');

  readonly editingStoreId = signal<number | null>(null);
  readonly editingCategoryId = signal<number | null>(null);
  readonly editName = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] });

  readonly storeForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    locationType: ['ProjectSite' as LocationType],
    projectId: [0],
  });
  readonly unitForm = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(/^[A-Za-z0-9]{1,10}$/)]],
    name: ['', [Validators.required, Validators.maxLength(50)]],
    decimalPlaces: [0, [Validators.required, Validators.min(0), Validators.max(3)]],
  });
  readonly categoryForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
  });

  ngOnInit(): void {
    void this.load();
  }

  setTab(t: Tab): void {
    this.tab.set(t);
    this.formError.set('');
    this.editingStoreId.set(null);
    this.editingCategoryId.set(null);
  }

  async load(): Promise<void> {
    this.error.set('');
    try {
      const [stores, units, categories] = await Promise.all([
        firstValueFrom(this.api.locations(true)),
        firstValueFrom(this.api.units(true)),
        firstValueFrom(this.api.categories(true)),
      ]);
      this.stores.set(stores);
      this.units.set(units);
      this.categories.set(categories);
      try {
        this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items.filter((p) => p.status !== 'Completed'));
      } catch { /* only needed to add a project store */ }
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  /** Runs an action, shows the result, and reloads the lists. */
  private async run(action: () => Promise<void>, success: string, onFail?: (e: unknown) => void): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    try {
      await action();
      this.toast.success(success);
      await this.load();
      return true;
    } catch (e) {
      if (onFail) onFail(e); else this.toast.error(messageFrom(e));
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  // ---------- stores ----------
  async addStore(): Promise<void> {
    this.formError.set('');
    this.storeForm.markAllAsTouched();
    const v = this.storeForm.getRawValue();
    if (this.storeForm.invalid) { this.formError.set('Enter a store name (up to 100 characters).'); return; }
    if (v.locationType === 'ProjectSite' && !v.projectId) { this.formError.set('Choose the project this store belongs to.'); return; }

    const ok = await this.run(
      async () => { await firstValueFrom(this.api.createLocation({ name: v.name.trim(), locationType: v.locationType, projectId: v.locationType === 'ProjectSite' ? v.projectId : null })); },
      'Store added.',
      (e) => this.formError.set(messageFrom(e)),
    );
    if (ok) this.storeForm.reset({ name: '', locationType: 'ProjectSite', projectId: 0 });
  }

  startEditStore(s: LocationDto): void {
    this.editingStoreId.set(s.id);
    this.editName.setValue(s.name);
  }

  async saveStore(s: LocationDto): Promise<void> {
    if (this.editName.invalid) { this.toast.error('Enter a store name (up to 100 characters).'); return; }
    const ok = await this.run(
      async () => { await firstValueFrom(this.api.updateLocation(s.id, { name: this.editName.value.trim(), locationType: s.locationType, projectId: s.projectId })); },
      'Store renamed.',
    );
    if (ok) this.editingStoreId.set(null);
  }

  toggleStore(s: LocationDto): Promise<boolean> {
    return this.run(
      async () => { await firstValueFrom(s.isActive ? this.api.deactivateLocation(s.id) : this.api.activateLocation(s.id)); },
      s.isActive ? 'Store switched off.' : 'Store switched on.',
    );
  }

  // ---------- units ----------
  async addUnit(): Promise<void> {
    this.formError.set('');
    this.unitForm.markAllAsTouched();
    if (this.unitForm.invalid) { this.formError.set('Enter a code of 1 to 10 letters or digits, a name, and 0 to 3 decimal places.'); return; }

    const v = this.unitForm.getRawValue();
    const ok = await this.run(
      async () => { await firstValueFrom(this.api.createUnit({ code: v.code.trim(), name: v.name.trim(), decimalPlaces: Number(v.decimalPlaces) })); },
      'Unit added.',
      (e) => this.formError.set(messageFrom(e)),
    );
    if (ok) this.unitForm.reset({ code: '', name: '', decimalPlaces: 0 });
  }

  toggleUnit(u: UnitDto): Promise<boolean> {
    return this.run(
      async () => { await firstValueFrom(u.isActive ? this.api.deactivateUnit(u.id) : this.api.activateUnit(u.id)); },
      u.isActive ? 'Unit switched off.' : 'Unit switched on.',
    );
  }

  // ---------- categories ----------
  async addCategory(): Promise<void> {
    this.formError.set('');
    this.categoryForm.markAllAsTouched();
    if (this.categoryForm.invalid) { this.formError.set('Enter a category name (up to 100 characters).'); return; }

    const ok = await this.run(
      async () => { await firstValueFrom(this.api.createCategory(this.categoryForm.getRawValue().name.trim())); },
      'Category added.',
      (e) => this.formError.set(messageFrom(e)),
    );
    if (ok) this.categoryForm.reset({ name: '' });
  }

  startEditCategory(c: CategoryDto): void {
    this.editingCategoryId.set(c.id);
    this.editName.setValue(c.name);
  }

  async saveCategory(c: CategoryDto): Promise<void> {
    if (this.editName.invalid) { this.toast.error('Enter a category name (up to 100 characters).'); return; }
    const ok = await this.run(
      async () => { await firstValueFrom(this.api.renameCategory(c.id, this.editName.value.trim())); },
      'Category renamed.',
    );
    if (ok) this.editingCategoryId.set(null);
  }

  toggleCategory(c: CategoryDto): Promise<boolean> {
    return this.run(
      async () => { await firstValueFrom(c.isActive ? this.api.deactivateCategory(c.id) : this.api.activateCategory(c.id)); },
      c.isActive ? 'Category switched off.' : 'Category switched on.',
    );
  }
}