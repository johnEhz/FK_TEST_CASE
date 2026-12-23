import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';

import { toDisplayError } from '../../../../core/api/api-error';
import { readBlobError } from '../../../../core/api/blob-error';
import { NegotiationStatus } from '../../../../core/api/models';
import { FileSaver } from '../../../../core/files/file-saver';
import { PdfFile } from '../../../../core/files/pdf-file';
import { DialogService } from '../../../../core/ui/dialog.service';
import { Icon } from '../../../../shared/components/icon/icon';
import { Spinner } from '../../../../shared/components/spinner/spinner';
import { NegotiationsService } from '../../services/negotiations.service';

/**
 * Botón "Descargar PDF" (ADR-025). Con `negotiationId` baja el PDF de esa negociación; sin él, el del listado con el
 * filtro de estado activo (sin página ni tamaño). Queda deshabilitado mientras descarga, para evitar el doble clic.
 */
@Component({
  selector: 'app-pdf-download-button',
  imports: [Icon, Spinner],
  templateUrl: './pdf-download-button.html',
  styleUrl: './pdf-download-button.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PdfDownloadButton {
  private readonly negotiations = inject(NegotiationsService);
  private readonly saver = inject(FileSaver);
  private readonly dialogs = inject(DialogService);

  readonly negotiationId = input<string | null>(null);
  readonly status = input<NegotiationStatus | null>(null);
  readonly busy = signal(false);

  download(): void {
    if (this.busy()) return;
    this.busy.set(true);
    const id = this.negotiationId();
    const request = id ? this.negotiations.downloadPdf(id) : this.negotiations.downloadListPdf(this.status());
    request.subscribe({
      next: (file: PdfFile) => {
        this.saver.save(file.blob, file.filename);
        this.busy.set(false);
      },
      error: (err: unknown) => {
        this.busy.set(false);
        void this.fail(err);
      },
    });
  }

  private async fail(err: unknown): Promise<void> {
    const shown = toDisplayError(await readBlobError(err));
    const ctx = shown.body?.context;
    const detail = shown.code === 'EXPORT_TOO_LARGE' && ctx?.['count'] && ctx['limit'] ? ` Hay ${ctx['count']} negociaciones y el máximo es ${ctx['limit']}.` : '';
    this.dialogs.error({ message: shown.message + detail, correlationId: shown.correlationId });
  }
}
