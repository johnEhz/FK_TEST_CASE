import { ComponentFixture, TestBed } from '@angular/core/testing';

import { NegotiationsFilter } from './negotiations-filter';

describe('NegotiationsFilter', () => {
  let fixture: ComponentFixture<NegotiationsFilter>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [NegotiationsFilter] }).compileComponents();
    fixture = TestBed.createComponent(NegotiationsFilter);
    fixture.componentRef.setInput('statuses', ['QUOTED', 'CONFIRMED']);
    fixture.detectChanges();
  });

  it('change_EstadoElegido_EmiteElValor', () => {
    const values: string[] = [];
    fixture.componentInstance.changed.subscribe((v) => values.push(v));
    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('#status-filter')!;
    select.value = 'CONFIRMED';
    select.dispatchEvent(new Event('change'));
    expect(values).toEqual(['CONFIRMED']);
  });

  it('render_Opciones_TraduceEstadosYTieneEtiqueta', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('label[for="status-filter"]')).not.toBeNull();
    expect(el.textContent).toContain('Cotizada');
    expect(el.textContent).toContain('Confirmada');
  });
});