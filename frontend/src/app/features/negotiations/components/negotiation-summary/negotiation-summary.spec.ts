import { ComponentFixture, TestBed } from '@angular/core/testing';

import { NegotiationDetail } from '../../../../core/api/models';
import { NegotiationSummary } from './negotiation-summary';

const detail = {
  id: 'n-1', status: 'DISBURSING', supplierId: 'S-001', valueDate: '2026-03-02',
  paymentReference: 'PAY-n-1', paymentUnconfirmed: true, creditImpact: null,
} as NegotiationDetail;

describe('NegotiationSummary', () => {
  let fixture: ComponentFixture<NegotiationSummary>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [NegotiationSummary] }).compileComponents();
    fixture = TestBed.createComponent(NegotiationSummary);
    fixture.componentRef.setInput('detail', detail);
  });

  it('render_PagoSinConfirmar_MuestraReferenciaYAviso', () => {
    fixture.detectChanges();
    expect(el().textContent).toContain('PAY-n-1');
    expect(el().querySelector('[role="note"]')).not.toBeNull();
    expect(el().textContent).not.toContain('se actualiza sola');
    expect(el().textContent).not.toContain('actualiza sola');
  });

  it('click_SondeoDetenidoNoFinal_EmiteReload', () => {
    fixture.componentRef.setInput('pollingStopped', true);
    fixture.detectChanges();
    let reloads = 0;
    fixture.componentInstance.reload.subscribe(() => reloads++);
    el().querySelector<HTMLButtonElement>('button')!.click();
    expect(reloads).toBe(1);
  });

  it('render_Final_NoOfreceActualizar', () => {
    fixture.componentRef.setInput('pollingStopped', true);
    fixture.componentRef.setInput('isFinal', true);
    fixture.detectChanges();
    expect(el().querySelector('button')).toBeNull();
    expect(el().textContent).not.toContain('actualiza sola');
  });

  it('render_SondeoActivo_NoMuestraTextosDeRefresco', () => {
    fixture.detectChanges();
    expect(el().textContent).not.toContain('actualiza');
    expect(el().querySelector('button')).toBeNull();
  });
});