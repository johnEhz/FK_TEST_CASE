import { InvoiceCodePipe } from './invoice-code-pipe';

describe('InvoiceCodePipe', () => {
  const pipe = new InvoiceCodePipe();

  it('UsaLosUltimosTresDigitos', () => {
    expect(pipe.transform('INV-012')).toBe('012');
    expect(pipe.transform('INV-2026-009')).toBe('009');
  });

  it('RellenaConCerosYToleraNulos', () => {
    expect(pipe.transform('INV-7')).toBe('007');
    expect(pipe.transform(null)).toBe('');
  });

  it('SinDigitos_UsaLosUltimosTresCaracteres', () => {
    expect(pipe.transform('ABCDE')).toBe('CDE');
  });
});
