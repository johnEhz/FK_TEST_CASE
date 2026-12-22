import { CountdownPipe } from './countdown-pipe';

describe('CountdownPipe', () => {
  const pipe = new CountdownPipe();

  it('transform_Milisegundos_DevuelveMinutosYSegundos', () => {
    expect(pipe.transform(15 * 60_000)).toBe('15:00');
    expect(pipe.transform(61_000)).toBe('1:01');
    expect(pipe.transform(59_001)).toBe('1:00');
  });

  it('transform_NegativoONulo_DevuelveCero', () => {
    expect(pipe.transform(-5)).toBe('0:00');
    expect(pipe.transform(null)).toBe('0:00');
  });
});
