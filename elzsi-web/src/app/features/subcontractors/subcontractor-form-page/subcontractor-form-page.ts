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
import { GST_PATTERN, PAN_PATTERN, PHONE_PATTERN } from '../subcontractor.constants';
import { SaveSubcontractorBody, SubcontractorDto } from '../subcontractor.models';
import { SubcontractorsApi } from '../subcontractors.api';

const OVERRIDES: Record<string, Record<string, string>> = {
  phone: { pattern: 'Phone must be 7 to 15 digits, optionally starting with +.' },
  email: { email: 'Enter a valid email address.' },
  gstNumber: { pattern: 'Enter a valid 15-character GST number.' },
  panNumber: { pattern: 'Enter a valid 10-character PAN, for example ABCDE1234F.' },
};

@Component({
  selector: 'app-subcontractor-form-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './subcontractor-form-page.html',
  styleUrl: './subcontractor-form-page.scss',
})
export class SubcontractorFormPage implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SubcontractorsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  // The optional fields are drawn from this list, so the page stays short.
  readonly fields = [
    { name: 'contactPerson', label: 'Contact person', type: 'text', span: false },
    { name: 'phone', label: 'Phone', type: 'tel', span: false },
    { name: 'email', label: 'Email', type: 'email', span: false },
    { name: 'gstNumber', label: 'GST number', type: 'text', span: false },
    { name: 'panNumber', label: 'PAN', type: 'text', span: false },
    { name: 'address', label: 'Address', type: 'text', span: true },
  ];

  readonly id = signal<number | null>(null);
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly banner = signal('');

  readonly isEdit = computed(() => this.id() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() =>
    this.isEdit() ? [this.base(), 'subcontractors', this.id()] : [this.base(), 'subcontractors'],
  );

  // The same rules the API applies. The API's answer is the final word.
  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    contactPerson: ['', [Validators.maxLength(150)]],
    phone: ['', [Validators.maxLength(20), Validators.pattern(PHONE_PATTERN)]],
    email: ['', [Validators.email, Validators.maxLength(256)]],
    gstNumber: ['', [Validators.pattern(GST_PATTERN)]],
    panNumber: ['', [Validators.pattern(PAN_PATTERN)]],
    address: ['', [Validators.maxLength(500)]],
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Subcontractor not found.' } };
        this.fill(await firstValueFrom(this.api.get(id)));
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
    const labels: Record<string, string> = { name: 'Company name', contactPerson: 'Contact person', phone: 'Phone', email: 'Email', gstNumber: 'GST number', panNumber: 'PAN', address: 'Address' };
    return errorText(this.form.get(name), labels[name] ?? name, OVERRIDES[name]);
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
      const clean = (s: string) => s.trim() || null;
      const body: SaveSubcontractorBody = {
        name: v.name.trim(),
        contactPerson: clean(v.contactPerson),
        phone: clean(v.phone),
        email: clean(v.email),
        gstNumber: v.gstNumber.trim().toUpperCase() || null,
        panNumber: v.panNumber.trim().toUpperCase() || null,
        address: clean(v.address),
      };

      const saved = this.isEdit()
        ? await firstValueFrom(this.api.update(this.id()!, body))
        : await firstValueFrom(this.api.create(body));

      this.form.markAsPristine();
      this.toast.success(this.isEdit() ? 'Subcontractor updated.' : 'Subcontractor added.');
      await this.router.navigate([this.base(), 'subcontractors', saved.id]);
    } catch (e) {
      this.handleSaveError(e);
    } finally {
      this.saving.set(false);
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
    if (e?.status === 409) {
      const name = this.form.controls.name;
      name.setErrors({ server: body?.detail ?? 'A company with this name already exists.' });
      name.markAsTouched();
      this.banner.set(body?.detail ?? 'A company with this name already exists.');
      return;
    }
    this.banner.set(messageFrom(err));
  }

  private fill(s: SubcontractorDto): void {
    this.form.reset({
      name: s.name,
      contactPerson: s.contactPerson ?? '',
      phone: s.phone ?? '',
      email: s.email ?? '',
      gstNumber: s.gstNumber ?? '',
      panNumber: s.panNumber ?? '',
      address: s.address ?? '',
    });
  }
}