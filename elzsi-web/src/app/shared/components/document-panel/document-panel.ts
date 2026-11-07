
import { Component, OnInit, input, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { environment } from '../../../../environments/environment';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { firstValueFrom } from 'rxjs';

interface VersionDto {
  id: number;
  versionNumber: number;
  fileName: string;
  fileSizeBytes: number;
  uploadedByName: string;
  uploadedAt: string;
  downloadUrl: string;
}

interface DocDto {
  id: number;
  title: string;
  description: string | null;
  createdByName: string;
  createdAt: string;
  versionCount: number;
  latestVersion: VersionDto | null;
  allVersions: VersionDto[];
}

@Component({
  selector: 'app-document-panel',
  imports: [DatePipe],
  templateUrl: './document-panel.html',
  styleUrl: './document-panel.scss',
})
export class DocumentPanel implements OnInit {
  readonly entityType = input.required<string>();
  readonly entityId = input.required<number>();

  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly root = environment.apiBaseUrl;

  readonly docs = signal<DocDto[]>([]);
  readonly loading = signal(true);
  readonly expanded = signal<number | null>(null);
  readonly uploading = signal(false);

  // New document form
  readonly newTitle = signal('');
  readonly newDesc = signal('');
  readonly showForm = signal(false);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);

    try {
      const r = await firstValueFrom(
        this.http.get<DocDto[]>(`${this.root}/documents`, {
          params: {
            entityType: this.entityType(),
            entityId: this.entityId()
          }
        })
      );

      this.docs.set(r);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  toggleVersions(id: number): void {
    this.expanded.set(this.expanded() === id ? null : id);
  }

  async upload(event: Event, existingDocId?: number): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    if (!file) return;

    this.uploading.set(true);

    try {
      const form = new FormData();

      if (existingDocId) {
        form.append('file', file);

        await firstValueFrom(
          this.http.post(
            `${this.root}/documents/${existingDocId}/versions`,
            form
          )
        );

        this.toast.success('New version uploaded.');
      } else {
        if (!this.newTitle().trim()) {
          this.toast.error('Enter a title first.');
          return;
        }

        form.append('entityType', this.entityType());
        form.append('entityId', String(this.entityId()));
        form.append('title', this.newTitle().trim());

        if (this.newDesc().trim()) {
          form.append('description', this.newDesc().trim());
        }

        form.append('file', file);

        await firstValueFrom(
          this.http.post(`${this.root}/documents`, form)
        );

        this.toast.success('Document uploaded.');

        this.newTitle.set('');
        this.newDesc.set('');
        this.showForm.set(false);
      }

      await this.load();
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.uploading.set(false);
      input.value = '';
    }
  }

  async download(url: string, fileName: string): Promise<void> {
    try {
      const blob = await firstValueFrom(
        this.http.get(`${this.root}${url}`, {
          responseType: 'blob'
        })
      );

      const objectUrl = URL.createObjectURL(blob);
      const link = document.createElement('a');

      link.href = objectUrl;
      link.download = fileName;
      link.style.display = 'none';

      document.body.appendChild(link);
      link.click();
      link.remove();

      window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
    } catch (e) {
      this.toast.error(messageFrom(e));
    }
  }

  async deleteDoc(id: number): Promise<void> {
    if (!confirm('Delete this document and all its versions?')) return;

    try {
      await firstValueFrom(
        this.http.delete(`${this.root}/documents/${id}`)
      );

      this.toast.success('Document deleted.');
      await this.load();
    } catch (e) {
      this.toast.error(messageFrom(e));
    }
  }

  formatBytes(b: number): string {
    if (b < 1024) return `${b} B`;
    if (b < 1048576) return `${(b / 1024).toFixed(1)} KB`;

    return `${(b / 1048576).toFixed(1)} MB`;
  }
}
