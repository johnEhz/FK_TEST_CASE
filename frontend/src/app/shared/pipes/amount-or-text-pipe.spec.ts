import { TestBed } from '@angular/core/testing';

import { AmountOrTextPipe } from './amount-or-text-pipe';

describe('AmountOrTextPipe', () => {
  const pipe = TestBed.runInInjectionContext(() => new AmountOrTextPipe());

  it('transform_ConMonto_DevuelveUsd', () => {
    expect(pipe.transform('50000.00', 'Sin límite')).toBe('$50,000.00');
  });

  it('transform_SinMonto_DevuelveTextoPorDefecto', () => {
    expect(pipe.transform(null, 'Sin límite')).toBe('Sin límite');
    expect(pipe.transform(undefined)).toBe('-');
  });
});
