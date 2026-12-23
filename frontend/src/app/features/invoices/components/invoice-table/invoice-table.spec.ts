import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Invoice } from '../../../../core/api/models';
import { InvoiceTable } from './invoice-table';

const invoices: Invoice[] = [
  { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [] },
  {
    id: 'INV-005', amount: '500.00', dueDate: '2026-03-07', status: 'AVAILABLE', displayStatus: 'NOT_ELIGIBLE', termDays: 5, eligible: false,
    ineligibleReasons: [{ code: 'TERM_TOO_SHORT', message: 'El plazo es menor a 10 días.' }],
  },
];

describe('InvoiceTable', () => {
  let fixture: ComponentFixture<InvoiceTable>;
  const el = () => fixture.nativeElement as HTMLElement;
  const box = (id: string) => el().querySelector<HTMLInputElement>('#sel-' + id)!;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [InvoiceTable] }).compileComponents();
    fixture = TestBed.createComponent(InvoiceTable);
    fixture.componentRef.setInput('invoices', invoices);
    fixture.componentRef.setInput('selected', new Set(['INV-001']));
    fixture.detectChanges();
  });

  it('render_FacturaNoElegible_DeshabilitaCasillaYMuestraMotivo', () => {
    expect(box('INV-005').disabled).toBe(true);
    expect(box('INV-005').getAttribute('aria-describedby')).toBe('why-INV-005');
    expect(el().querySelector('#why-INV-005')).not.toBeNull();
    expect(box('INV-001').checked).toBe(true);
  });

  it('change_CasillaElegible_EmiteElId', () => {
    const ids: string[] = [];
    fixture.componentInstance.toggled.subscribe((id) => ids.push(id));
    box('INV-001').dispatchEvent(new Event('change'));
    expect(ids).toEqual(['INV-001']);
  });

  it('render_LimiteAlcanzado_DeshabilitaLasNoSeleccionadas', () => {
    fixture.componentRef.setInput('invoices', [{ ...invoices[0], id: 'INV-002' }, invoices[0]]);
    fixture.componentRef.setInput('limitReached', true);
    fixture.detectChanges();
    expect(box('INV-002').disabled).toBe(true);
    expect(box('INV-001').disabled).toBe(false);
  });

  it('render_Negociada_NoSeVeVencidaNiOfreceMotivoNiRepiteElEstado', () => {
    fixture.componentRef.setInput('invoices', [
      { id: 'INV-007', amount: '900.00', dueDate: '2026-02-01', status: 'NEGOTIATED', displayStatus: 'NEGOTIATED', termDays: -29, eligible: false,
        ineligibleReasons: [{ code: 'INVOICE_PAST_DUE', message: 'La factura ya venció.' }] },
    ]);
    fixture.detectChanges();
    expect(el().querySelector('.pill')!.textContent?.trim()).toBe('Negociada');
    expect(el().textContent).not.toContain('Vencida');
    expect(el().querySelector('[role="tooltip"]')).toBeNull();
    expect(el().querySelector('.inv-id .small')).toBeNull();
    expect(box('INV-007').disabled).toBe(true);
  });

  it('label_Casilla_TieneEtiquetaAsociada', () => {
    expect(el().querySelector('label[for="sel-INV-001"]')?.textContent).toContain('Seleccionar INV-001');
  });

  it('render_Insignia_ElegibleVerdeYNoElegibleAmbar', () => {
    const pills = Array.from(el().querySelectorAll<HTMLElement>('.pill'));
    expect(pills.map((p) => p.textContent?.trim())).toEqual(['Elegible', 'No elegible']);
    expect(pills[0].dataset['tone']).toBe('ok');
    expect(pills[1].dataset['tone']).toBe('warn');
  });

  it('render_Vencida_MuestraInsigniaVencidaYPlazoSinSignoMenos', () => {
    fixture.componentRef.setInput('invoices', [
      { id: 'INV-001', amount: '10000.00', dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'PAST_DUE', termDays: -250, eligible: false,
        ineligibleReasons: [{ code: 'INVOICE_PAST_DUE', message: 'La factura ya venció.' }] },
    ]);
    fixture.detectChanges();
    expect(el().querySelector('.pill')!.textContent).toContain('Vencida');
    expect(el().textContent).toContain('Venció hace 250 días');
    expect(el().textContent).not.toContain('-250');
    expect(el().querySelector('[role="tooltip"]')!.textContent).toContain('La factura ya venció.');
  });

  it('render_Motivos_VanEnTooltipNoDebajoDeLaFila', () => {
    expect(el().querySelectorAll('app-tooltip').length).toBe(1);
    expect(el().querySelector('app-tooltip [role="tooltip"]')!.textContent).toContain('El plazo es menor a 10 días.');
    expect(el().querySelector('.inv-why')).toBeNull();
  });

  describe('seleccion desde la fila', () => {
    const two: Invoice[] = [invoices[0], { ...invoices[0], id: 'INV-002' }, invoices[1]];
    const row = (id: string) => el().querySelector<HTMLElement>('#sel-' + id)!.closest<HTMLElement>('.inv-row')!;
    let ids: string[];
    let all: boolean[];

    beforeEach(() => {
      ids = [];
      all = [];
      fixture.componentRef.setInput('invoices', two);
      fixture.componentRef.setInput('selected', new Set<string>());
      fixture.detectChanges();
      fixture.componentInstance.toggled.subscribe((id) => ids.push(id));
      fixture.componentInstance.selectAll.subscribe((v) => all.push(v));
    });

    it('clic_EnLaFilaElegible_EmiteElId', () => {
      row('INV-001').querySelector<HTMLElement>('.inv-amount')!.click();
      row('INV-002').click();
      expect(ids).toEqual(['INV-001', 'INV-002']);
      expect(row('INV-001').classList).toContain('row-pick');
    });

    it('clic_EnLaFilaNoElegible_NoEmiteNiTieneCursorInteractivo', () => {
      row('INV-005').click();
      row('INV-005').querySelector<HTMLElement>('.inv-amount')!.click();
      expect(ids).toEqual([]);
      expect(row('INV-005').classList).not.toContain('row-pick');
      expect(row('INV-005').hasAttribute('tabindex')).toBe(false);
    });

    it('clic_EnTooltipOEnlace_NoCambiaLaSeleccion', () => {
      row('INV-005').querySelector<HTMLElement>('app-tooltip button')!.click();
      const link = document.createElement('a');
      row('INV-001').appendChild(link);
      link.click();
      expect(ids).toEqual([]);
    });

    it('teclado_EnterYEspacio_MarcanLaFilaEnfocada', () => {
      const r = row('INV-001');
      expect(r.getAttribute('tabindex')).toBe('0');
      const enter = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true });
      const space = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });
      const tab = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
      r.dispatchEvent(enter);
      r.dispatchEvent(space);
      r.dispatchEvent(tab);
      expect(ids).toEqual(['INV-001', 'INV-001']);
      expect(space.defaultPrevented).toBe(true);
      row('INV-005').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(ids.length).toBe(2);
    });

    it('teclado_EnLaCasillaInterna_NoDuplicaElEvento', () => {
      box('INV-001').dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
      expect(ids).toEqual([]);
      expect(box('INV-001').tabIndex).toBe(-1);
    });

    it('limiteAlcanzado_FilaNoMarcada_NoEmite', () => {
      fixture.componentRef.setInput('limitReached', true);
      fixture.detectChanges();
      row('INV-002').click();
      expect(ids).toEqual([]);
      expect(row('INV-002').classList).not.toContain('row-pick');
    });

    it('seleccionarTodas_EstadosYEventos', () => {
      const head = el().querySelector<HTMLInputElement>('#sel-all')!;
      expect(head.checked).toBe(false);
      expect(head.indeterminate).toBe(false);
      expect(head.disabled).toBe(false);

      fixture.componentRef.setInput('selected', new Set(['INV-001']));
      fixture.detectChanges();
      expect(head.indeterminate).toBe(true);
      expect(head.checked).toBe(false);

      fixture.componentRef.setInput('selected', new Set(['INV-001', 'INV-002']));
      fixture.detectChanges();
      expect(head.indeterminate).toBe(false);
      expect(head.checked).toBe(true);

      head.checked = false;
      head.dispatchEvent(new Event('change'));
      head.checked = true;
      head.dispatchEvent(new Event('change'));
      expect(all).toEqual([false, true]);
    });

    it('seleccionarTodas_SinElegibles_QuedaDesactivada', () => {
      fixture.componentRef.setInput('invoices', [invoices[1]]);
      fixture.detectChanges();
      expect(el().querySelector<HTMLInputElement>('#sel-all')!.disabled).toBe(true);
    });
  });

  it('render_Elegible_NoTieneTooltipNiMotivos', () => {
    const first = el().querySelector('.inv-row')!;
    expect(first.querySelector('app-tooltip')).toBeNull();
  });
});