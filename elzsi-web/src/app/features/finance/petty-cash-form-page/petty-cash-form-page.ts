import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { PettyCashApi } from '../petty-cash.api';
import { PettyCashAccountDto } from '../petty-cash.models';
import { FinanceApi } from '../finance.api';

@Component({
  selector: 'app-petty-cash-form-page',
  imports: [RouterLink],
  templateUrl: './petty-cash-form-page.html',
})
export class PettyCashFormPage implements OnInit, HasUnsavedChanges {
  private readonly route   = inject(ActivatedRoute);
  private readonly router  = inject(Router);
  private readonly api     = inject(PettyCashApi);
  private readonly finApi  = inject(FinanceApi);
  private readonly toast   = inject(ToastService);

  readonly account   = signal<PettyCashAccountDto | null>(null);
  readonly projects  = signal<{ id: number; code: string; name: string }[]>([]);
  readonly projectId = signal(0);
  readonly name      = signal('');
  readonly opening   = signal<number | null>(null);
  readonly notes     = signal('');
  readonly isActive  = signal(true);

  readonly loading   = signal(true);
  readonly failed    = signal(false);
  readonly saving    = signal(false);
  readonly submitted = signal(false);
  readonly dirty     = signal(false);
  readonly banner    = signal('');

  readonly isEdit   = computed(() => this.account() !== null);
  readonly base     = computed(() => `/admin`);
  readonly backLink = computed(() => this.isEdit() && this.account() ? [this.base(), 'finance', 'petty-cash', this.account()!.id] : [this.base(), 'finance', 'petty-cash']);

  readonly problems = computed(() => {
    const p: Record<string, string> = {};
    if (!this.isEdit() && !this.projectId()) p['project'] = 'Select a project.';
    if (!this.name().trim()) p['name'] = 'Account name is required.';
    if (!this.isEdit()) {
      if (this.opening() === null || this.opening()! < 0) p['opening'] = 'Opening balance must be 0 or more.';
    }
    return p;
  });
  readonly hasProblems = computed(() => Object.keys(this.problems()).length > 0);

  async ngOnInit(): Promise<void> {
    try {
      const projectsCall = typeof (this.finApi as any).projects === 'function' 
        ? (this.finApi as any).projects() 
        : (this.finApi as any).projects;

      const proj: any = await firstValueFrom(projectsCall);
      const list = proj?.items ?? proj ?? [];
      this.projects.set(
        Array.isArray(list) 
          ? list.map((p: any) => ({ id: p.id, code: p.projectCode ?? p.code, name: p.name }))
          : []
      );

      const id = this.route.snapshot.paramMap.get('id');
      if (id) {
        const led = await firstValueFrom(this.api.ledger(+id));
        const a = led.account;
        this.account.set(a); 
        this.projectId.set(a.projectId);
        this.name.set(a.name); 
        this.notes.set(a.notes ?? ''); 
        this.isActive.set(a.isActive);
      }
    } catch (e) { 
      this.banner.set(messageFrom(e)); 
      this.failed.set(true); 
    } finally { 
      this.loading.set(false); 
      this.dirty.set(false); 
    }
  }

  private touch() { this.dirty.set(true); }
  private val(e: Event) { return (e.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value; }
  
  onProject(e: Event) { this.projectId.set(+(e.target as HTMLSelectElement).value); this.touch(); }
  onName(e: Event)    { this.name.set(this.val(e)); this.touch(); }
  onOpening(e: Event) { const v = this.val(e); this.opening.set(v === '' ? null : +v); this.touch(); }
  onNotes(e: Event)   { this.notes.set(this.val(e)); this.touch(); }
  onActive(e: Event)  { this.isActive.set((e.target as HTMLInputElement).checked); this.touch(); }
  
  hasUnsavedChanges() { return this.dirty() && !this.saving(); }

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
      let saved: PettyCashAccountDto;
      if (this.isEdit() && this.account()) {
        saved = await firstValueFrom(this.api.updateAccount(this.account()!.id, {
          name: this.name().trim(), 
          notes: this.notes().trim() || null, 
          isActive: this.isActive(),
        }));
        this.toast.success('Account updated.');
      } else {
        saved = await firstValueFrom(this.api.createAccount({
          projectId: this.projectId(), 
          name: this.name().trim(),
          openingBalance: this.opening()!, 
          notes: this.notes().trim() || null,
        }));
        this.toast.success('Petty cash account created.');
      }
      this.dirty.set(false);
      await this.router.navigate([this.base(), 'finance', 'petty-cash', saved.id]);
    } catch (e) {
      this.banner.set(messageFrom(e));
    } finally { 
      this.saving.set(false); 
    }
  }
}