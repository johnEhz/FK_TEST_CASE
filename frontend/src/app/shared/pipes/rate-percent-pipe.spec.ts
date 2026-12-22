import { TestBed } from '@angular/core/testing';

import { RatePercentPipe } from './rate-percent-pipe';

describe('RatePercentPipe', () => {
  const pipe = TestBed.runInInjectionContext(() => new RatePercentPipe());

  it('transform_FraccionDecimal_DevuelvePorcentajeConDosDecimales', () => {
    expect(pipe.transform('0.1050')).toBe('10.50%');
    expect(pipe.transform('0.0900')).toBe('9.00%');
  });

  it('transform_ValorVacioOInvalido_NoFalla', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform('abc')).toBe('abc');
  });
});
