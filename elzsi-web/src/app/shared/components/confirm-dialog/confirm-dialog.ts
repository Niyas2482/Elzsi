import { ApplicationRef, Component, ElementRef, inject, signal, viewChild } from '@angular/core';

export interface ConfirmOptions {
  title: string;
  message: string;
  confirmLabel?: string;
  danger?: boolean;
}

@Component({
  selector: 'app-confirm-dialog',
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.scss',
})
export class ConfirmDialog {
  private readonly appRef = inject(ApplicationRef);
  private readonly dlg = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');
  readonly opts = signal<ConfirmOptions>({ title: '', message: '' });

  /** Opens the dialog. Resolves true if the user confirms, false otherwise. */
  ask(options: ConfirmOptions): Promise<boolean> {
    this.opts.set(options);
    this.appRef.tick();                    // show the new text before opening
    const d = this.dlg().nativeElement;
    d.returnValue = '';
    return new Promise<boolean>((resolve) => {
      d.addEventListener('close', () => resolve(d.returnValue === 'ok'), { once: true });
      d.showModal();
    });
  }
}