import { TestBed } from '@angular/core/testing';

import { Invoice } from '../../../../core/api/models';
import { SelectionTray } from './selection-tray';

const inv = (id: string, amount: string): Invoice => ({
  id, amount, dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [],
});

describe('SelectionTray', () => {
  async function create(list: Invoice[]) {
    await TestBed.configureTestingModule({ imports: [SelectionTray] }).compileComponents();
    const fixture = TestBed.createComponent(SelectionTray);
    fixture.componentRef.setInput('invoices', list);
    await fixture.whenStable();
    return fixture;
  }

  it('ListaIdVencimientoYValorTalComoLoDaLaApi_SinTotal', async () => {
    const f = await create([inv('INV-001', '10000.00'), inv('INV-002', '2500.50')]);
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelectorAll('.chip').length).toBe(2);
    expect(el.textContent).toContain('INV-001');
    expect(el.textContent).toContain('Vence 2026-04-16');
    expect(el.textContent).toContain('$10,000.00');
    expect(el.textContent).toContain('$2,500.50');
    expect(el.textContent).not.toContain('$12,500.50');
    expect(el.querySelector('h2')!.textContent).toContain('(2)');
  });

  it('Quitar_EmiteElIdDeEsaFactura_ConEtiquetaAccesible', async () => {
    const f = await create([inv('INV-001', '10.00'), inv('INV-002', '20.00')]);
    const ids: string[] = [];
    f.componentInstance.remove.subscribe((id) => ids.push(id));
    const btn = (f.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.chip-x')[1];
    expect(btn.getAttribute('aria-label')).toBe('Quitar INV-002 de la selección');
    btn.click();
    expect(ids).toEqual(['INV-002']);
  });

  it('QuitarTodas_Emite_YListaVacia_OcultaLaBandeja', async () => {
    const f = await create([inv('INV-001', '10.00')]);
    let n = 0;
    f.componentInstance.clear.subscribe(() => n++);
    (f.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.tray-head button')!.click();
    expect(n).toBe(1);
    f.componentRef.setInput('invoices', []);
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).querySelector<HTMLElement>('.tray')!.hidden).toBe(true);
  });

  it('LaListaEsUnaRegionViva', async () => {
    const f = await create([inv('INV-001', '10.00')]);
    expect((f.nativeElement as HTMLElement).querySelector('ul')!.getAttribute('aria-live')).toBe('polite');
  });
});