import { ComponentFixture, TestBed } from '@angular/core/testing';

import { CreditImpact } from '../../../../core/api/models';
import { CreditImpactView } from './credit-impact';

const impact: CreditImpact = {
  asOf: '2026-03-02T10:00:00-05:00',
  toReserve: '12485.50',
  payer: { availableBefore: '50000.00', availableAfter: '37514.50' },
  supplier: { limit: '20000.00', availableBefore: '20000.00', availableAfter: '7514.50' },
  sufficient: true,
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

  it('insuficiente_AvisaEnRegionViva_YMuestraElNegativoDeLaProyeccion', () => {
    render({ ...impact, sufficient: false, payer: { availableBefore: '5000.00', availableAfter: '-7485.50' } });
    expect(el().querySelector('[aria-live="polite"] .notice')!.textContent).toContain('no alcanza');
    expect(el().textContent).toContain('-$7,485.50');
  });
});
