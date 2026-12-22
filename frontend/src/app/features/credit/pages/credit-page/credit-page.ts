import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';

import { DisplayError, toDisplayError } from '../../../../core/api/api-error';
import { CreditView } from '../../../../core/api/models';
import { CreditPanel } from '../../../../shared/components/credit-panel/credit-panel';
import { ErrorAlert } from '../../../../shared/components/error-alert/error-alert';
import { CreditService } from '../../services/credit.service';

/** Vista del cupo para el operador (RF-07, RF-F6): pagador completo y todos los proveedores. */
@Component({
  selector: 'app-credit-page',
  imports: [CreditPanel, ErrorAlert],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './credit-page.html',
  styleUrl: './credit-page.css',
})
export class CreditPage implements OnInit {
  private readonly credits = inject(CreditService);
  readonly credit = signal<CreditView | null>(null);
  readonly loading = signal(false);
  readonly error = signal<DisplayError | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.credits.get().subscribe({
      next: (c) => {
        this.credit.set(c);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(toDisplayError(err));
        this.loading.set(false);
      },
    });
  }
}
