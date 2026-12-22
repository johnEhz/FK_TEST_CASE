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

  it('render_Inicial_MuestraSelectorPropioYCasillaConEtiqueta', () => {
    expect(el().querySelector('app-select-field [role="combobox"]')).not.toBeNull();
    expect(el().querySelector('select')).toBeNull();
    expect(el().querySelector('label[for="eligible-only"]')!.textContent).toContain('Solo elegibles');
  });

  it('change_Casilla_EmiteSoloElegibles', () => {
    const sent: boolean[] = [];
    fixture.componentInstance.eligibleChange.subscribe((v) => sent.push(v));
    const box = el().querySelector<HTMLInputElement>('#eligible-only')!;
    box.click();
    expect(sent).toEqual([true]);
  });

  it('opcion_Estado_EmiteElValor', () => {
    const sent: string[] = [];
    fixture.componentInstance.statusChange.subscribe((v) => sent.push(v));
    el().querySelector<HTMLButtonElement>('.trigger')!.click();
    fixture.detectChanges();
    el().querySelectorAll<HTMLElement>('[role="option"]')[1].click();
    expect(sent).toEqual(['AVAILABLE']);
  });
});
