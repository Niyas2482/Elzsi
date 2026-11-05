import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { messageFrom } from '../../../core/services/error-message';
import { Panel } from '../../../core/models/auth.models';

@Component({
  selector: 'app-reset-password-page',
  imports: [RouterLink],
  templateUrl: './reset-password-page.html',
})
export class ResetPasswordPage implements OnInit {
  private readonly http  = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);

  readonly panel: Panel = this.route.snapshot.data['panel'] || 'Admin';
  readonly token   = signal('');
  readonly newPw   = signal('');
  readonly confirm = signal('');
  readonly showPw  = signal(false);
  readonly saving  = signal(false);
  readonly done    = signal(false);
  readonly error   = signal('');

  private readonly PW_RE = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$/;

  ngOnInit(): void {
    const t = this.route.snapshot.queryParamMap.get('token');
    if (t) this.token.set(t);
    else this.error.set('The reset link is missing or invalid. Request a new one.');
  }

  onPw(e: Event)      { this.newPw.set((e.target as HTMLInputElement).value); }
  onConfirm(e: Event) { this.confirm.set((e.target as HTMLInputElement).value); }

  async submit(): Promise<void> {
    if (this.saving()) return;
    this.error.set('');
    if (!this.newPw()) { this.error.set('Enter a new password.'); return; }
    if (!this.PW_RE.test(this.newPw())) {
      this.error.set('Password needs 8+ characters, upper and lowercase, a number, and a special character.');
      return;
    }
    if (this.newPw() !== this.confirm()) { this.error.set('Passwords do not match.'); return; }
    this.saving.set(true);
    try {
      await firstValueFrom(
        this.http.post(
          `${environment.apiBaseUrl}/auth/reset-password`,
          { token: this.token(), newPassword: this.newPw(), role: this.panel }
        )
      );
      this.done.set(true);
    } catch (e) { this.error.set(messageFrom(e)); }
    finally { this.saving.set(false); }
  }
}