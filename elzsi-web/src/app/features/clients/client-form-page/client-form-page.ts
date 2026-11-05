import { Component, OnInit, inject, signal, computed } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ClientsApi, ClientDto } from '../clients.api';
import { ToastService } from '../../../core/services/toast.service';
import { messageFrom } from '../../../core/services/error-message';

@Component({
  selector: 'app-client-form-page',
  imports: [RouterLink],
  templateUrl: './client-form-page.html',
})
export class ClientFormPage implements OnInit {
  private readonly route  = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api    = inject(ClientsApi);
  private readonly toast  = inject(ToastService);

  readonly client    = signal<ClientDto | null>(null);
  readonly loading   = signal(true);
  readonly saving    = signal(false);
  readonly submitted = signal(false);
  readonly banner    = signal('');

  readonly name          = signal('');
  readonly contactPerson = signal('');
  readonly phone         = signal('');
  readonly email         = signal('');
  readonly gstNumber     = signal('');
  readonly address       = signal('');

  readonly isEdit = computed(() => this.client() !== null);

  readonly problems = computed(() => {
    const p: Record<string, string> = {};
    if (!this.name().trim()) p['name'] = 'Client name is required.';
    if (this.phone().trim() && !/^\+?[0-9]{7,15}$/.test(this.phone().trim()))
      p['phone'] = 'Phone must be 7–15 digits, optionally starting with +.';
    if (this.email().trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.email().trim()))
      p['email'] = 'Enter a valid email address.';
    if (this.gstNumber().trim() && !/^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/i.test(this.gstNumber().trim()))
      p['gst'] = 'Enter a valid 15-character GST number.';
    return p;
  });

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      try {
        const c = await firstValueFrom(this.api.get(+id));
        this.client.set(c);
        this.name.set(c.name);
        this.contactPerson.set(c.contactPerson ?? '');
        this.phone.set(c.phone ?? '');
        this.email.set(c.email ?? '');
        this.gstNumber.set(c.gstNumber ?? '');
        this.address.set(c.address ?? '');
      } catch (e) { this.banner.set(messageFrom(e)); }
    }
    this.loading.set(false);
  }

  val(e: Event) { return (e.target as HTMLInputElement | HTMLTextAreaElement).value; }
  onName(e: Event)    { this.name.set(this.val(e)); }
  onContact(e: Event) { this.contactPerson.set(this.val(e)); }
  onPhone(e: Event)   { this.phone.set(this.val(e)); }
  onEmail(e: Event)   { this.email.set(this.val(e)); }
  onGst(e: Event)     { this.gstNumber.set(this.val(e)); }
  onAddress(e: Event) { this.address.set(this.val(e)); }

  async save(): Promise<void> {
    if (this.saving()) return;
    this.submitted.set(true); this.banner.set('');
    if (Object.keys(this.problems()).length > 0) { this.banner.set('Please fix the highlighted fields.'); return; }
    this.saving.set(true);
    const dto = {
      name:          this.name().trim(),
      contactPerson: this.contactPerson().trim() || null,
      phone:         this.phone().trim() || null,
      email:         this.email().trim() || null,
      gstNumber:     this.gstNumber().trim().toUpperCase() || null,
      address:       this.address().trim() || null,
    };
    try {
      const saved = this.isEdit()
        ? await firstValueFrom(this.api.update(this.client()!.id, dto))
        : await firstValueFrom(this.api.create(dto));
      this.toast.success(this.isEdit() ? 'Client updated.' : 'Client created.');
      await this.router.navigate(['/admin/clients', saved.id]);
    } catch (e: any) {
      if (e?.status === 409) this.banner.set('A client with this name already exists.');
      else this.banner.set(messageFrom(e));
    } finally { this.saving.set(false); }
  }
}