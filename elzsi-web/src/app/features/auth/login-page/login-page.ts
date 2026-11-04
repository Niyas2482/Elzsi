import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { Panel } from '../../../core/models/auth.models';
import { messageFrom } from '../../../core/services/error-message';

@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="wrap">
      <form class="card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <h1>ELZSI</h1>
        <p class="tag">Plan. Build. Track. Deliver.</p>
        <h2>{{ panel }} sign in</h2>

        <label for="email">Email</label>
        <input id="email" type="email" formControlName="email" autocomplete="username"
               [attr.aria-invalid]="email.touched && email.invalid" />
        @if (email.touched && email.invalid) {
          <small class="err">
            @if (email.hasError('required')) { Email is required. }
            @else if (email.hasError('email')) { Enter a valid email address. }
            @else { Email is too long. }
          </small>
        }

        <label for="password">Password</label>
        <input id="password" type="password" formControlName="password" autocomplete="current-password"
               [attr.aria-invalid]="password.touched && password.invalid" />
        @if (password.touched && password.invalid) {
          <small class="err">
            @if (password.hasError('required')) { Password is required. } @else { Password is too long. }
          </small>
        }

        @if (error()) {
          <div class="alert" role="alert">{{ error() }}</div>
        }

        <button type="submit" [disabled]="busy()">{{ busy() ? 'Signing in...' : 'Sign in' }}</button>

        <p class="other">
          @if (panel === 'Admin') {
            Site manager? <a routerLink="/manager/login">Manager sign in</a>
          } @else {
            Administrator? <a routerLink="/admin/login">Admin sign in</a>
          }
        </p>
      </form>
    </div>
  `,
  styles: `
    .wrap { min-height: 100vh; display: grid; place-items: center; padding: 16px; }
    .card { width: 100%; max-width: 380px; background: var(--white); padding: 32px; border-radius: 12px;
            box-shadow: 0 6px 24px rgba(23, 36, 58, .12); display: flex; flex-direction: column; gap: 6px; }
    h1 { margin: 0; color: var(--navy); letter-spacing: 3px; }
    .tag { margin: 0 0 12px; color: var(--muted); font-size: 13px; }
    h2 { margin: 0 0 8px; font-size: 18px; color: var(--navy); }
    label { font-weight: 600; font-size: 14px; margin-top: 8px; }
    input { padding: 10px 12px; border: 1px solid var(--border); border-radius: 8px; font: inherit; }
    input[aria-invalid='true'] { border-color: var(--danger); }
    .err { color: var(--danger); }
    .alert { margin-top: 10px; padding: 10px 12px; border-radius: 8px; background: #fdecea; color: var(--danger); }
    button { margin-top: 16px; padding: 12px; border: 0; border-radius: 8px; background: var(--orange);
             color: var(--white); font-weight: 600; }
    button:disabled { opacity: .6; cursor: not-allowed; }
    .other { margin: 14px 0 0; font-size: 14px; color: var(--muted); text-align: center; }
    .other a { color: var(--navy); font-weight: 600; }
  `,
})
export class LoginPage {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly panel: Panel = this.route.snapshot.data['panel'];
  readonly busy = signal(false);
  readonly error = signal('');

  readonly form = this.fb.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  get email() { return this.form.controls.email; }
  get password() { return this.form.controls.password; }

  async submit(): Promise<void> {
    if (this.busy()) return;                 // stops double clicks
    this.form.markAllAsTouched();
    if (this.form.invalid) return;

    this.busy.set(true);
    this.error.set('');
    try {
      await this.auth.login(this.panel, this.form.getRawValue());
      await this.router.navigateByUrl(`/${this.panel.toLowerCase()}/dashboard`);
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }
}