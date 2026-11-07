
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ManagerDto, ManagersApi, UpdateManagerBody } from '../managers.api';

@Component({
  selector: 'app-manager-form-page',
  imports: [RouterLink],
  templateUrl: './manager-form-page.html',
})
export class ManagerFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ManagersApi);
  private readonly toast = inject(ToastService);

  readonly manager = signal<ManagerDto | null>(null);
  readonly fullName = signal('');
  readonly email = signal('');
  readonly phone = signal('');
  readonly newPw = signal('');
  readonly confirmPw = signal('');
  readonly showPw = signal(false);
  readonly changingPw = signal(false);
  readonly loading = signal(true);
  readonly failed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');

  readonly isEdit = computed(() => this.manager() !== null);

  readonly backLink = computed(() =>
    this.isEdit()
      ? ['/admin/managers', this.manager()!.id]
      : ['/admin/managers']
  );

  // Must match backend password validation regex
  private readonly PW_RE =
    /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$/;

  readonly problems = computed(() => {
    const p: Record<string, string> = {};

    if (!this.fullName().trim()) {
      p['name'] = 'Full name is required.';
    }

    if (!this.email().trim()) {
      p['email'] = 'Email is required.';
    } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.email())) {
      p['email'] = 'Enter a valid email address.';
    }

    if (
      this.phone().trim() &&
      !/^\+?[0-9]{7,15}$/.test(this.phone().trim())
    ) {
      p['phone'] =
        'Phone must be 7–15 digits, optionally starting with +.';
    }

    const needsPw = !this.isEdit() || this.changingPw();

    if (needsPw) {
      if (!this.newPw()) {
        p['pw'] = 'Password is required.';
      } else if (!this.PW_RE.test(this.newPw())) {
        p['pw'] =
          'Needs 8+ characters, upper and lowercase, a number, and a special character.';
      }

      if (this.newPw() !== this.confirmPw()) {
        p['cfm'] = 'Passwords do not match.';
      }
    }

    return p;
  });

  readonly hasProblems = computed(
    () => Object.keys(this.problems()).length > 0
  );

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      try {
        const m = await firstValueFrom(this.api.get(+id));

        this.manager.set(m);
        this.fullName.set(m.fullName);
        this.email.set(m.email);
        this.phone.set(m.phone ?? '');
      } catch (e) {
        this.banner.set(messageFrom(e));
        this.failed.set(true);
      }
    }

    this.loading.set(false);
    this.dirty.set(false);
  }

  private touch(): void {
    this.dirty.set(true);
  }

  private val(e: Event): string {
    return (e.target as HTMLInputElement).value;
  }

  onName(e: Event): void {
    this.fullName.set(this.val(e));
    this.touch();
  }

  onEmail(e: Event): void {
    this.email.set(this.val(e));
    this.touch();
  }

  onPhone(e: Event): void {
    this.phone.set(this.val(e));
    this.touch();
  }

  onPw(e: Event): void {
    this.newPw.set(this.val(e));
    this.touch();
  }

  onConfirm(e: Event): void {
    this.confirmPw.set(this.val(e));
    this.touch();
  }

  startChangePw(): void {
    this.changingPw.set(true);
    this.newPw.set('');
    this.confirmPw.set('');
    this.touch();
  }

  cancelChangePw(): void {
    this.changingPw.set(false);
    this.newPw.set('');
    this.confirmPw.set('');
    this.touch();
  }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(): Promise<void> {
    if (this.saving()) return;

    this.submitted.set(true);
    this.banner.set('');

    if (this.hasProblems()) {
      this.banner.set('Please fix the highlighted fields.');
      return;
    }

    this.saving.set(true);

    try {
      let saved: ManagerDto;

      if (this.isEdit()) {
        const body: UpdateManagerBody = {
          fullName: this.fullName().trim(),
          email: this.email().trim(),
          phone: this.phone().trim() || null,
        };

        if (this.changingPw() && this.newPw()) {
          body.newPassword = this.newPw();
        }

        saved = await firstValueFrom(
          this.api.update(this.manager()!.id, body)
        );

        this.toast.success('Manager updated.');
      } else {
        saved = await firstValueFrom(
          this.api.create({
            fullName: this.fullName().trim(),
            email: this.email().trim(),
            phone: this.phone().trim() || null,
            password: this.newPw(),
            roles: ['Manager'],
          })
        );

        this.toast.success(
          'Manager created. Share the login details with them.'
        );
      }

      this.dirty.set(false);

      await this.router.navigate(['/admin/managers', saved.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;

      if (he?.status === 409) {
        this.banner.set('A user with this email already exists.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
