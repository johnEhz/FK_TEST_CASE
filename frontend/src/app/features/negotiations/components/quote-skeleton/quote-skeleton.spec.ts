import { TestBed } from '@angular/core/testing';

import { QuoteSkeleton } from './quote-skeleton';

describe('QuoteSkeleton', () => {
  it('DibujaTituloFilasYTotales_OcultoALasAyudasTecnicas', async () => {
    await TestBed.configureTestingModule({ imports: [QuoteSkeleton] }).compileComponents();
    const fixture = TestBed.createComponent(QuoteSkeleton);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.sk')!.getAttribute('aria-hidden')).toBe('true');
    expect(el.querySelector('.title')).not.toBeNull();
    expect(el.querySelector('.subtitle')).not.toBeNull();
    expect(el.querySelectorAll('.row').length).toBe(3);
    expect(el.querySelector('.totals')).not.toBeNull();
  });
});
