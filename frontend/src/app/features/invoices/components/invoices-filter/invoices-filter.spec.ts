import { ComponentFixture, TestBed } from '@angular/core/testing';

import { InvoicesFilter } from './invoices-filter';

describe('InvoicesFilter', () => {
  let fixture: ComponentFixture<InvoicesFilter>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [InvoicesFilter] }).compileComponents();
    fixture = TestBed.createComponent(InvoicesFilter);
    fixture.detectChanges();
  });

  it('render_Inicial_MuestraUnSoloSelectorSinCasillaSoloElegibles', () => {
    expect(el().querySelector('app-select-field [role="combobox"]')).not.toBeNull();
    expect(el().querySelector('select')).toBeNull();
    expect(el().querySelector('input[type=checkbox]')).toBeNull();
  });

  it('render_Opciones_SonTodasMasLosSeisDisplayStatus', () => {
    el().querySelector<HTMLButtonElement>('.trigger')!.click();
    fixture.detectChanges();
    const labels = Array.from(el().querySelectorAll('[role=option]')).map((o) => o.textContent?.trim());
    expect(labels).toEqual(['Todas', 'Elegible', 'No elegible', 'Vencida', 'Reservada', 'Negociada', 'Bloqueada']);
  });

  it('opcion_Estado_EmiteElValor', () => {
    const sent: string[] = [];
    fixture.componentInstance.statusChange.subscribe((v) => sent.push(v));
    el().querySelector<HTMLButtonElement>('.trigger')!.click();
    fixture.detectChanges();
    el().querySelectorAll<HTMLElement>('[role="option"]')[1].click();
    expect(sent).toEqual(['ELIGIBLE']);
  });
});
