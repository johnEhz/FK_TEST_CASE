import { TestBed } from '@angular/core/testing';

import { BusinessDatePipe } from './business-date-pipe';

describe('BusinessDatePipe', () => {
  const pipe = TestBed.runInInjectionContext(() => new BusinessDatePipe());

  it('transform_InstanteEnOtraZona_LoMuestraEnHoraDeNegocio', () => {
    expect(pipe.transform('2026-03-02T15:00:00Z')).toBe('2026-03-02 10:00:00');
    expect(pipe.transform('2026-03-02T10:00:00-05:00', 'HH:mm')).toBe('10:00');
  });

  it('transform_FechaSinHoraOVacio_NoCambia', () => {
    expect(pipe.transform('2026-03-02')).toBe('2026-03-02');
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform('no es fecha')).toBe('no es fecha');
  });
});
