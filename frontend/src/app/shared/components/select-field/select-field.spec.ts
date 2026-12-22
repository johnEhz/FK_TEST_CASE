import { ComponentFixture, TestBed } from '@angular/core/testing';

import { SelectField, SelectOption } from './select-field';

const OPTIONS: SelectOption[] = [
  { value: '', label: 'Todos' },
  { value: 'QUOTED', label: 'Cotizada', tone: 'warn' },
  { value: 'CONFIRMED', label: 'Confirmada', tone: 'info' },
  { value: 'CANCELLED', label: 'Cancelada' },
];

describe('SelectField', () => {
  let fixture: ComponentFixture<SelectField>;
  const el = () => fixture.nativeElement as HTMLElement;
  const trigger = () => el().querySelector<HTMLButtonElement>('.trigger')!;
  const key = (k: string) => {
    trigger().dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true, cancelable: true }));
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [SelectField] }).compileComponents();
    fixture = TestBed.createComponent(SelectField);
    fixture.componentRef.setInput('label', 'Filtrar por estado');
    fixture.componentRef.setInput('options', OPTIONS);
    fixture.detectChanges();
  });

  it('render_Inicial_MuestraEtiquetaYValorConRolesAria', () => {
    expect(el().querySelector('.lbl')!.textContent).toContain('Filtrar por estado');
    expect(trigger().textContent).toContain('Todos');
    expect(trigger().getAttribute('role')).toBe('combobox');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
    expect(el().querySelector('[role="listbox"]')).toBeNull();
  });

  it('teclado_FlechaAbajoYEnter_AbreMueveYElige', () => {
    key('ArrowDown');
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
    expect(el().querySelectorAll('[role="option"]').length).toBe(4);
    key('ArrowDown');
    expect(trigger().getAttribute('aria-activedescendant')).toBe(el().querySelectorAll('[role="option"]')[1].id);
    key('Enter');
    expect(fixture.componentInstance.value()).toBe('QUOTED');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
  });

  it('teclado_EndYEscape_VaAlFinalYCierraSinCambiar', () => {
    key('End');
    expect(fixture.componentInstance.activeIndex()).toBe(3);
    key('Escape');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
    expect(fixture.componentInstance.value()).toBe('');
  });

  it('teclado_EscribirLetra_BuscaPorTexto', () => {
    key('ArrowDown');
    key('c');
    key('o');
    key('n');
    expect(fixture.componentInstance.activeIndex()).toBe(2);
  });

  it('click_Opcion_ElijeYCierra', () => {
    trigger().click();
    fixture.detectChanges();
    el().querySelectorAll<HTMLElement>('[role="option"]')[3].click();
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe('CANCELLED');
    expect(trigger().textContent).toContain('Cancelada');
  });

  it('clicFuera_CierraElMenu', () => {
    trigger().click();
    fixture.detectChanges();
    document.body.click();
    fixture.detectChanges();
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
  });

  it('ariaControls_SoloExisteConLaListaAbierta', () => {
    expect(trigger().hasAttribute('aria-controls')).toBe(false);
    trigger().click();
    fixture.detectChanges();
    const list = el().querySelector('[role="listbox"]')!;
    expect(trigger().getAttribute('aria-controls')).toBe(list.id);
    key('Escape');
    expect(trigger().hasAttribute('aria-controls')).toBe(false);
  });
});
