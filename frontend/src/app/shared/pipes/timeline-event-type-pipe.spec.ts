import { TimelineEventTypePipe } from './timeline-event-type-pipe';

describe('TimelineEventTypePipe', () => {
  const pipe = new TimelineEventTypePipe();

  it('transform_TipoConocido_DevuelveTextoEnEspanol', () => {
    expect(pipe.transform('AMBIGUITY_DETECTED')).toBe('Resultado de pago desconocido');
    expect(pipe.transform('STATE_CHANGE')).toBe('Cambio de estado');
  });

  it('transform_TipoDesconocidoOVacio_NoFalla', () => {
    expect(pipe.transform('NUEVO')).toBe('NUEVO');
    expect(pipe.transform(null)).toBe('');
  });
});
