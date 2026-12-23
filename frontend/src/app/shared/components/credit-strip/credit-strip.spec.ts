import { TestBed } from '@angular/core/testing';

import { CreditView } from '../../../core/api/models';
import { CreditStrip } from './credit-strip';

const operator: CreditView = {
  view: 'OPERATOR',
  payer: { id: 'P-001', name: 'Pagador', limit: '50000.00', reserved: '10000.00', used: '5000.00', available: '35000.00' },
  suppliers: [],
};

describe('CreditStrip', () => {
  async function create() {
    await TestBed.configureTestingModule({ imports: [CreditStrip] }).compileComponents();
    const fixture = TestBed.createComponent(CreditStrip);
    fixture.componentRef.setInput('credit', operator);
    await fixture.whenStable();
    return fixture;
  }

  it('MuestraDisponibleDelBackendYLaBarra', async () => {
    const el = (await create()).nativeElement as HTMLElement;
    expect(el.querySelector('.strip-amount')?.textContent).toContain('$35,000.00');
    expect(el.querySelector<HTMLElement>('.seg.free')?.style.flexGrow).toBe('35000');
  });

  it('NoTieneBotonDeSimular_ElBotonFlotanteVivEnLaPagina', async () => {
    const el = (await create()).nativeElement as HTMLElement;
    expect(el.querySelector('button')).toBeNull();
    expect(el.querySelector('.mobile-bar')).toBeNull();
  });
});