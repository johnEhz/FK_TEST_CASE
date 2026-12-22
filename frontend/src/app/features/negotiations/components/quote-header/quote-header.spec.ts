import { ComponentFixture, TestBed } from '@angular/core/testing';

import { QuoteHeader } from './quote-header';

describe('QuoteHeader', () => {
  let fixture: ComponentFixture<QuoteHeader>;
  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [QuoteHeader] }).compileComponents();
    fixture = TestBed.createComponent(QuoteHeader);
  });

  it('title_Cotizando_MuestraCotizacionYCuentaRegresiva', () => {
    fixture.componentRef.setInput('remainingMs', 65000);
    fixture.detectChanges();
    expect(text()).toContain('Cotización');
    expect(text()).toContain('vence en');
  });

  it('title_Vencida_MuestraAvisoVencida', () => {
    fixture.componentRef.setInput('expired', true);
    fixture.detectChanges();
    expect(text()).toContain('Cotización vencida');
    expect((fixture.nativeElement as HTMLElement).querySelector('.countdown')!.getAttribute('aria-hidden')).toBe('true');
  });

  it('title_Confirmada_CambiaTituloYOcultaCuenta', () => {
    fixture.componentRef.setInput('confirmed', true);
    fixture.detectChanges();
    expect(text()).toContain('Negociación confirmada');
    expect((fixture.nativeElement as HTMLElement).querySelector('.countdown')).toBeNull();
  });
});