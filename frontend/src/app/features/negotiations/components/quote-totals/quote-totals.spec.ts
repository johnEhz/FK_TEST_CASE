import { TestBed } from '@angular/core/testing';

import { QuoteTotals } from './quote-totals';

describe('QuoteTotals', () => {
  it('Totales_MuestraLosValoresDelBackendYRecibesComoNeto', async () => {
    await TestBed.configureTestingModule({ imports: [QuoteTotals] }).compileComponents();
    const fixture = TestBed.createComponent(QuoteTotals);
    fixture.componentRef.setInput('totals', { amount: '10000.00', discount: '131.25', commission: '50.00', net: '9818.75' });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.receive dd')?.textContent).toContain('$9,818.75');
    expect(el.textContent).toContain('$10,000.00');
    expect(el.textContent).not.toContain('$131.25');
  });
});
