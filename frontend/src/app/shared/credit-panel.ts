import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { CreditView } from '../core/api/models';

/**
 * Cupo tal como lo entrega GET /api/v1/credit (RF-F6, SUP-10). No calcula nada:
 * solo formatea los textos decimales del backend con CurrencyPipe USD.
 */
@Component({
  selector: 'app-credit-panel',
  imports: [CurrencyPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let c = credit();
    @if (c.view === 'SUPPLIER') {
      <dl class="credit-grid">
        <div><dt>Cupo del pagador</dt><dd>{{ c.payerLimit | currency: 'USD' }}</dd></div>
        <div><dt>Disponible del pagador</dt><dd class="strong">{{ c.payerAvailable | currency: 'USD' }}</dd></div>
        <div><dt>Su límite</dt><dd>{{ c.supplier.limit ? (c.supplier.limit | currency: 'USD') : 'Sin límite propio' }}</dd></div>
        <div><dt>Su reservado</dt><dd>{{ c.supplier.reserved | currency: 'USD' }}</dd></div>
        <div><dt>Su utilizado</dt><dd>{{ c.supplier.used | currency: 'USD' }}</dd></div>
        @if (c.supplier.available) {
          <div><dt>Su disponible</dt><dd>{{ c.supplier.available | currency: 'USD' }}</dd></div>
        }
      </dl>
    } @else {
      <p class="subhead">Pagador: {{ c.payer.name }} ({{ c.payer.id }})</p>
      <dl class="credit-grid">
        <div><dt>Límite</dt><dd>{{ c.payer.limit | currency: 'USD' }}</dd></div>
        <div><dt>Reservado</dt><dd>{{ c.payer.reserved | currency: 'USD' }}</dd></div>
        <div><dt>Utilizado</dt><dd>{{ c.payer.used | currency: 'USD' }}</dd></div>
        <div><dt>Disponible</dt><dd class="strong">{{ c.payer.available | currency: 'USD' }}</dd></div>
      </dl>
      @if (c.suppliers.length === 0) {
        <p>No hay proveedores.</p>
      } @else {
        <div class="table-wrap" role="region" tabindex="0" aria-label="Cupo por proveedor (desplazable)">
          <table>
            <caption>Cupo por proveedor</caption>
            <thead>
              <tr><th scope="col">Proveedor</th><th scope="col">Límite</th><th scope="col">Reservado</th><th scope="col">Utilizado</th><th scope="col">Disponible</th></tr>
            </thead>
            <tbody>
              @for (s of c.suppliers; track s.supplierId) {
                <tr>
                  <th scope="row">{{ s.name ?? s.supplierId }}</th>
                  <td class="num">{{ s.limit ? (s.limit | currency: 'USD') : 'Sin límite' }}</td>
                  <td class="num">{{ s.reserved | currency: 'USD' }}</td>
                  <td class="num">{{ s.used | currency: 'USD' }}</td>
                  <td class="num">{{ s.available ? (s.available | currency: 'USD') : '-' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    }
  `,
})
export class CreditPanel {
  readonly credit = input.required<CreditView>();
}
