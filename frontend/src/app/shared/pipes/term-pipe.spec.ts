import { TermPipe } from './term-pipe';

describe('TermPipe', () => {
  const pipe = new TermPipe();

  it('transform_Positivo_DiceVenceEn', () => {
    expect(pipe.transform(45)).toBe('Vence en 45 días');
    expect(pipe.transform(1)).toBe('Vence en 1 día');
  });

  it('transform_Cero_DiceVenceHoy', () => {
    expect(pipe.transform(0)).toBe('Vence hoy');
  });

  it('transform_Negativo_DiceVencioHaceSinSignoMenos', () => {
    expect(pipe.transform(-250)).toBe('Venció hace 250 días');
    expect(pipe.transform(-1)).toBe('Venció hace 1 día');
  });

  it('transform_SinPlazo_DevuelveVacio', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined)).toBe('');
  });
});
