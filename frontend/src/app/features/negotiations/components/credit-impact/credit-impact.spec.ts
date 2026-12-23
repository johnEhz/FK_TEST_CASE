import { ComponentFixture, TestBed } from '@angular/core/testing';

import { CreditImpact } from '../../../../core/api/models';
import { CreditImpactView } from './credit-impact';

const impact: CreditImpact = {
  asOf: '2026-03-02T10:00:00-05:00',
  toReserve: '12485.50',
  payer: { availableBefore: '50000.00', availableAfter: '37514.50', shortfall: '0.00' },
  supplier: { limit: '20000.00', availableBefore: '20000.00', availableAfter: '7514.50', shortfall: '0.00' },
  sufficient: true,
  shortfall: '0.00',
};

describe('CreditImpactView', () => {
  let fixture: ComponentFixture<CreditImpactView>;
  const el = () => fixture.nativeElement as HTMLElement;

  function render(value: CreditImpact): void {
    fixture = TestBed.createComponent(CreditImpactView);
    fixture.componentRef.setInput('impact', value);
    fixture.detectChanges();
  }

  it('muestra_ValoresDelBackendTalCual_ParaPagadorYProveedor', () => {
    render(impact);
    const t = el().textContent!;
    for (const v of ['$50,000.00', '$12,485.50', '$37,514.50', '$20,000.00', '$7,514.50']) expect(t).toContain(v);
    expect(el().querySelectorAll('.group').length).toBe(2);
    expect(el().querySelector('table')).toBeNull();
    expect(el().querySelector('.notice')).toBeNull();
  });

  it('muestraTresFilasEtiquetaValor_ConLaEtiquetaCompleta_YLaNotaEnTooltip', () => {
    render(impact);
    const labels = Array.from(el().querySelectorAll('.group:first-of-type dt')).map((d) => d.textContent?.trim());
    expect(labels).toEqual(['Disponible antes', 'A reservar', 'Disponible después']);
    expect(el().querySelector('.note')).toBeNull();
    expect(el().querySelector('[role="tooltip"]')!.textContent).toContain('Cálculo del sistema');
  });

  it('sinLimiteDelProveedor_MuestraSoloElPagador', () => {
    render({ ...impact, supplier: null });
    expect(el().querySelectorAll('.group').length).toBe(1);
  });

  it('insuficiente_MuestraBarraAlertaYQueHacer_SinNegativos', () => {
    render({ ...impact, sufficient: false, shortfall: '7485.50', payer: { availableBefore: '5000.00', availableAfter: '0.00', shortfall: '7485.50' } });
    const alert = el().querySelector('[aria-live="polite"] [role="alert"]')!;
    expect(alert.textContent).toContain('Faltan $7,485.50 de cupo');
    expect(alert.textContent).toContain('Quite facturas hasta llegar a $5,000.00');
    const segs = el().querySelectorAll<HTMLElement>('.seg');
    expect(segs[0].style.flexGrow).toBe('5000');
    expect(segs[1].style.flexGrow).toBe('7485.5');
    expect(el().textContent).not.toContain('-$');
    expect(el().textContent).not.toContain('el sistema revisa el cupo y decide');
  });
});