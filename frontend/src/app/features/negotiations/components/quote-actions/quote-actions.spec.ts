import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { QuoteActions } from './quote-actions';

describe('QuoteActions', () => {
  let fixture: ComponentFixture<QuoteActions>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [QuoteActions], providers: [provideRouter([])] }).compileComponents();
    fixture = TestBed.createComponent(QuoteActions);
    fixture.componentRef.setInput('quoteId', 'q-1');
  });

  it('click_Confirmar_EmiteConfirmYDeshabilitaMientrasConfirma', () => {
    fixture.detectChanges();
    let n = 0;
    fixture.componentInstance.confirm.subscribe(() => n++);
    el().querySelector<HTMLButtonElement>('button')!.click();
    expect(n).toBe(1);
    fixture.componentRef.setInput('confirming', true);
    fixture.detectChanges();
    const b = el().querySelector<HTMLButtonElement>('button')!;
    expect(b.disabled).toBe(true);
    expect(b.textContent).toContain('Confirmando…');
  });

  it('Blocked_DeshabilitaConfirmar', () => {
    fixture.componentRef.setInput('blocked', true);
    fixture.detectChanges();
    expect(el().querySelector<HTMLButtonElement>('button')!.disabled).toBe(true);
  });

  it('click_Invalida_OfreceSimularDeNuevo', () => {
    fixture.componentRef.setInput('invalid', true);
    fixture.detectChanges();
    let n = 0;
    fixture.componentInstance.resimulate.subscribe(() => n++);
    expect(el().querySelector('.notice')).not.toBeNull();
    el().querySelector<HTMLButtonElement>('button')!.click();
    expect(n).toBe(1);
  });

  it('render_Confirmada_EnlazaAlDetalleYEmiteFinish', () => {
    fixture.componentRef.setInput('confirmed', true);
    fixture.detectChanges();
    expect(el().querySelector('a')!.getAttribute('href')).toBe('/provider/negotiations/q-1');
    let n = 0;
    fixture.componentInstance.finish.subscribe(() => n++);
    el().querySelectorAll('a')[1].dispatchEvent(new Event('click'));
    expect(n).toBe(1);
  });

  it('render_SinConfirmar_NoDejaUnEnlaceSueltoDeVolver_YElBotonLlevaIcono', () => {
    fixture.detectChanges();
    expect(el().querySelector('a')).toBeNull();
    expect(el().querySelector('button app-icon svg')).not.toBeNull();
  });
});