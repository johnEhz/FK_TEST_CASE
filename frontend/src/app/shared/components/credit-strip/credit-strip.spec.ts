import { TestBed } from '@angular/core/testing';

import { CreditView } from '../../../core/api/models';
import { CreditStrip } from './credit-strip';

const operator: CreditView = {
  view: 'OPERATOR',
  payer: { id: 'P-001', name: 'Pagador', limit: '50000.00', reserved: '10000.00', used: '5000.00', available: '35000.00' },
  suppliers: [],
};

describe('CreditStrip', () => {
  async function create(count: number) {
    await TestBed.configureTestingModule({ imports: [CreditStrip] }).compileComponents();
    const fixture = TestBed.createComponent(CreditStrip);
    fixture.componentRef.setInput('credit', operator);
    fixture.componentRef.setInput('count', count);
    await fixture.whenStable();
    return fixture;
  }

  it('ConElegidas_MuestraDisponibleDelBackendYEtiquetaConConteo', async () => {
    const f = await create(2);
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelector('.strip-amount')?.textContent).toContain('$35,000.00');
    expect(el.querySelector('.strip-action button')?.textContent).toContain('Simular 2 facturas');
    expect(el.querySelector('.mobile-count')?.textContent).toContain('2 elegidas');
    expect(el.querySelector<HTMLElement>('.seg.free')?.style.flexGrow).toBe('35000');
  });

  it('SinElegidas_DeshabilitaSimularYEmiteAlHacerClicConElegidas', async () => {
    const f = await create(0);
    const btn = (f.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.strip-action button')!;
    expect(btn.disabled).toBe(true);
    f.componentRef.setInput('count', 1);
    await f.whenStable();
    let emitted = 0;
    f.componentInstance.simulate.subscribe(() => emitted++);
    btn.click();
    expect(emitted).toBe(1);
  });
});
