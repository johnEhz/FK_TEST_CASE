import { Injectable } from '@angular/core';

/** Entrega un archivo al navegador. Revoca el URL temporal después de usarlo. */
@Injectable({ providedIn: 'root' })
export class FileSaver {
  save(blob: Blob, filename: string): void {
    const url = URL.createObjectURL(blob);
    try {
      const link = document.createElement('a');
      link.href = url;
      link.download = filename;
      link.rel = 'noopener';
      link.style.display = 'none';
      document.body.append(link);
      link.click();
      link.remove();
    } finally {
      // Un respiro para que el navegador inicie la descarga antes de soltar el URL.
      setTimeout(() => URL.revokeObjectURL(url), 0);
    }
  }
}
