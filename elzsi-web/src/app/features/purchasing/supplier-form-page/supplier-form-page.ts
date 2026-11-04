import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { applyServerErrors, errorText } from '../../../shared/validators/form-errors';
import { GST_PATTERN, PAN_PATTERN, PHONE_PATTERN } from '../../subcontractors/subcontractor.constants';
import { PurchasingApi } from '../purchasing.api';
import { clean } from '../purchasing.constants';
import { SupplierDto } from '../purchasing.models';

const LABELS: Record<string, string> = {
  name: 'Supplier name', contactPerson: 'Contact person', phone: 'Phone', email: 'Email',
  gstNumber: 'GST number', panNumber: 'PAN', address: 'Address', paymentTermsDays: 'Payment terms',
};
const OVERRIDES: Record<string, Record<string, string>> = {
  phone: { pattern: 'Phone must be 7 to 15 digits, optionally starting with +.' },
  email: { email: 'Enter a valid email address.' },
  gstNumber: { pattern: 'Enter a valid 15-character GST number.' },
  panNumber: { pattern: 'Enter a valid 10-character PAN, for example ABCDE1234F.' },
  paymentTermsDays: { min: 'Payment terms must be 0 to 365 days.', max: 'Payment terms must be 0 to 365 days.' },
};

@Component({
  selector: 'app-supplier-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './supplier-form-page.html',
})
export class SupplierFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly optional = [
    { name: 'contactPerson', type: 'text', span: false }, { name: 'phone', type: 'tel', span: false },
    { name: 'email', type: 'email', span: false }, { name: 'gstNumber', type: 'text', span: false },
    { name: 'panNumber', type: 'text', span: false }, { name: 'address', type: 'text', span: true },
  ];
  readonly label = (n: string) => LABELS[n];

  readonly id = signal<number | null>(null);
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');

  readonly isEdit = computed(() => this.id() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    contactPerson: ['', [Validators.maxLength(150)]],
    phone: ['', [Validators.maxLength(20), Validators.pattern(PHONE_PATTERN)]],
    email: ['', [Validators.email, Validators.maxLength(256)]],
    gstNumber: ['', [Validators.pattern(GST_PATTERN)]],
    panNumber: ['', [Validators.pattern(PAN_PATTERN)]],
    address: ['', [Validators.maxLength(500)]],
    paymentTermsDays: [30, [Validators.required, Validators.min(0), Validators.max(365)]],
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Supplier not found.' } };
        this.fill(await firstValueFrom(this.api.supplier(id)));
        this.id.set(id);
      }
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  err(name: string): string | null {
    return errorText(this.form.get(name), LABELS[name] ?? name, OVERRIDES[name]);
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;                           // stops double submits
    this.banner.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    this.saving.set(true);
    try {
      const v = this.form.getRawValue();
      const body = {
        name: v.name.trim(), contactPerson: clean(v.contactPerson), phone: clean(v.phone), email: clean(v.email),
        gstNumber: clean(v.gstNumber)?.toUpperCase() ?? null, panNumber: clean(v.panNumber)?.toUpperCase() ?? null,
        address: clean(v.address), paymentTermsDays: Number(v.paymentTermsDays),
      };
      if (this.isEdit()) await firstValueFrom(this.api.updateSupplier(this.id()!, body));
      else await firstValueFrom(this.api.createSupplier(body));

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Supplier updated.' : 'Supplier added.');
      await this.router.navigate([this.base(), 'purchasing', 'suppliers']);
    } catch (e) {
      const he = e as HttpErrorResponse;
      if (he?.status === 400 && he.error?.errors) {
        const unmatched = applyServerErrors(this.form, he.error.errors as Record<string, string[]>);
        this.banner.set(unmatched[0] ?? 'Please fix the highlighted fields.');
      } else if (he?.status === 409) {
        this.form.controls.name.setErrors({ server: he.error?.detail ?? 'A supplier with this name already exists.' });
        this.form.controls.name.markAsTouched();
        this.banner.set(he.error?.detail ?? 'A supplier with this name already exists.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }

  private fill(s: SupplierDto): void {
    this.form.reset({
      name: s.name, contactPerson: s.contactPerson ?? '', phone: s.phone ?? '', email: s.email ?? '',
      gstNumber: s.gstNumber ?? '', panNumber: s.panNumber ?? '', address: s.address ?? '', paymentTermsDays: s.paymentTermsDays,
    });
  }
}