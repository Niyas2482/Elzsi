import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { messageFrom } from '../../../core/services/error-message';
import { Panel } from '../../../core/models/auth.models';

@Component({
  selector: 'app-forgot-password-page',
  imports: [RouterLink],
  templateUrl: './forgot-password-page.html',
})
export class ForgotPasswordPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);

  readonly panel: Panel = this.route.snapshot.data['panel'] || 'Admin';
  readonly email   = signal('');
  readonly sending = signal(false);
  readonly sent    = signal(false);
  readonly error   = signal('');

  onEmail(e: Event) { this.email.set((e.target as HTMLInputElement).value); }

  async submit(): Promise<void> {
    if (this.sending()) return;
    const em = this.email().trim();
    if (!em || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(em)) {
      this.error.set('Enter a valid email address.'); return;
    }
    this.sending.set(true); this.error.set('');
    try {
      await firstValueFrom(
        this.http.post(`${environment.apiBaseUrl}/auth/forgot-password`, { email: em, role: this.panel })
      );
      this.sent.set(true);
    } catch (e) { this.error.set(messageFrom(e)); }
    finally { this.sending.set(false); }
  }
}