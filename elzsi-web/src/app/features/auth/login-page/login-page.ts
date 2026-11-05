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
    <div class="login">
      <section class="brand-panel">
        <p class="logo">ELZSI</p>
        <p class="tagline">Plan. Build. Track. Deliver.</p>
        <ul class="points">
          <li>Projects, site teams and budgets in one place</li>
          <li>Materials, purchases and payments under control</li>
          <li>Every important change kept in an audit trail</li>
        </ul>
      </section>

      <section class="form-panel">
        <form class="login-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <h1>{{ panel }} sign in</h1>
          <p class="sub">Enter your email and password to continue.</p>

          @if (error()) {
            <div class="alert" role="alert">{{ error() }}</div>
          }

          <div class="field">
            <label for="email">Email</label>
            <input id="email" type="email" formControlName="email" autocomplete="username" inputmode="email"
                   [attr.aria-invalid]="emailError() ? true : null"
                   [attr.aria-describedby]="emailError() ? 'email-error' : null" />
            @if (emailError(); as m) { <small id="email-error" class="err">{{ m }}</small> }
          </div>

          <div class="field">
            <label for="password">Password</label>
            <div class="pw">
              <input id="password" [type]="showPassword() ? 'text' : 'password'" formControlName="password"
                     autocomplete="current-password"
                     [attr.aria-invalid]="passwordError() ? true : null"
                     [attr.aria-describedby]="passwordError() ? 'password-error' : null" />
              <button type="button" class="toggle" [attr.aria-pressed]="showPassword()"
                      (click)="showPassword.set(!showPassword())">
                {{ showPassword() ? 'Hide' : 'Show' }}
              </button>
            </div>
            @if (passwordError(); as m) { <small id="password-error" class="err">{{ m }}</small> }
          </div>

          <button type="submit" class="btn primary submit" [disabled]="busy()">
            {{ busy() ? 'Signing in…' : 'Sign in' }}
          </button>

          <p class="other">
            @if (panel === 'Admin') {
              Site manager? <a routerLink="/manager/login">Manager sign in</a>
              <div class="auth-links">
                <a routerLink="/admin/forgot-password">Forgot password?</a>
              </div>
            } @else {
              Administrator? <a routerLink="/admin/login">Admin sign in</a>
              <div class="auth-links">
                <a routerLink="/manager/forgot-password">Forgot password?</a>
              </div>
            }
          </p>
        </form>
      </section>
    </div>
  `,
  styles: `
    .login { min-height: 100vh; min-height: 100dvh; display: grid; grid-template-columns: 1.05fr 1fr; }

    /* ---------- brand side ---------- */
    .brand-panel {
      position: relative; overflow: hidden; display: flex; flex-direction: column; justify-content: center; gap: 8px;
      padding: 48px; color: var(--white);
      background: linear-gradient(160deg, var(--navy) 0%, var(--navy-soft) 100%);
    }
    .brand-panel::after {
      content: ''; position: absolute; right: -120px; bottom: -120px; width: 420px; height: 420px;
      border-radius: 50%; background: var(--orange); opacity: 0.14;
    }
    .logo { margin: 0; font-size: 44px; font-weight: 800; letter-spacing: 9px; }
    .tagline { margin: 0; color: var(--orange); font-weight: 700; letter-spacing: 0.5px; }
    .points { list-style: none; margin: 28px 0 0; padding: 0; display: grid; gap: 12px; color: #d5dbe6; max-width: 420px; position: relative; z-index: 1; }
    .points li::before { content: '✔'; margin-right: 10px; color: var(--orange); }

    /* ---------- form side ---------- */
    .form-panel { display: grid; place-items: center; padding: 24px; }
    .login-card {
      width: 100%; max-width: 420px; padding: 32px; background: var(--white);
      border-radius: 16px; box-shadow: var(--shadow); display: flex; flex-direction: column; gap: 16px;
    }
    h1 { margin: 0; color: var(--navy); font-size: 26px; }
    .sub { margin: -8px 0 0; color: var(--muted); }
    .alert { margin: 0; }

    .pw { position: relative; }
    .pw input { padding-right: 76px; }
    .toggle {
      position: absolute; right: 6px; top: 50%; transform: translateY(-50%);
      min-height: 34px; padding: 0 12px; border: 0; border-radius: 8px; background: transparent;
      color: var(--navy); font-weight: 700; font-size: 14px;
    }
    .toggle:hover { background: var(--bg); }

    .submit { width: 100%; margin-top: 4px; }
    .other { margin: 0; text-align: center; color: var(--muted); font-size: 14px; }
    .other a { font-weight: 700; }
    .auth-links { margin-top: 6px; }

    /* ---------- phones and small tablets ---------- */
    @media (max-width: 860px) {
      .login { grid-template-columns: 1fr; grid-template-rows: auto 1fr; }
      .brand-panel { padding: 28px 20px 40px; }
      .brand-panel::after { width: 240px; height: 240px; right: -90px; bottom: -130px; }
      .logo { font-size: 30px; letter-spacing: 6px; }
      .points { display: none; }
      .form-panel { align-items: start; padding: 0 16px 32px; }
      .login-card { margin-top: -22px; padding: 24px 20px; position: relative; z-index: 1; }
    }
  `,
})
export class LoginPage {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly panel: Panel = this.route.snapshot.data['panel'] || 'Admin';
  readonly busy = signal(false);
  readonly error = signal('');
  readonly showPassword = signal(false);

  readonly form = this.fb.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.maxLength(128)]],
  });

  get email() { return this.form.controls.email; }
  get password() { return this.form.controls.password; }

  emailError(): string | null {
    if (this.email.touched && this.email.invalid) {
      if (this.email.hasError('required')) return 'Email is required.';
      if (this.email.hasError('email')) return 'Enter a valid email address.';
      return 'Email is too long.';
    }
    return null;
  }

  passwordError(): string | null {
    if (this.password.touched && this.password.invalid) {
      if (this.password.hasError('required')) return 'Password is required.';
      return 'Password is too long.';
    }
    return null;
  }

  async submit(): Promise<void> {
    if (this.busy()) return;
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