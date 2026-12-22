import { ComponentFixture, TestBed } from '@angular/core/testing';

import { NegotiationsFilter } from './negotiations-filter';

describe('NegotiationsFilter', () => {
  let fixture: ComponentFixture<NegotiationsFilter>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [NegotiationsFilter] }).compileComponents();
    fixture = TestBed.createComponent(NegotiationsFilter);
    fixture.componentRef.setInput('statuses', ['QUOTED', 'CONFIRMED']);
    fixture.detectChanges();
  });

  it('click_EstadoElegido_EmiteElValor', () => {
    const values: string[] = [];
    fixture.componentInstance.changed.subscribe((v) => values.push(v));
    el().querySelector<HTMLButtonElement>('.trigger')!.click();
    fixture.detectChanges();
    const options = Array.from(el().querySelectorAll<HTMLElement>('[role="option"]'));
    options.find((o) => o.textContent?.includes('Confirmada'))!.click();
    expect(values).toEqual(['CONFIRMED']);
  });

  it('render_Opciones_TraduceEstadosYTieneEtiqueta', () => {
    el().querySelector<HTMLButtonElement>('.trigger')!.click();
    fixture.detectChanges();
    expect(el().querySelector('.lbl')!.textContent).toContain('Filtrar por estado');
    expect(el().querySelector('select')).toBeNull();
    expect(el().textContent).toContain('Cotizada');
    expect(el().textContent).toContain('Confirmada');
  });
});
