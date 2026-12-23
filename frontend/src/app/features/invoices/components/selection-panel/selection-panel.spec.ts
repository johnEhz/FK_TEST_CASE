import { TestBed } from '@angular/core/testing';

import { Invoice } from '../../../../core/api/models';
import { SelectionPanel } from './selection-panel';

const inv = (id: string, amount: string): Invoice => ({
  id, amount, dueDate: '2026-04-16', status: 'AVAILABLE', displayStatus: 'ELIGIBLE', termDays: 45, eligible: true, ineligibleReasons: [],
});

describe('SelectionPanel', () => {
  async function create(list: Invoice[], summary: unknown = null, busy = false) {
    await TestBed.configureTestingModule({ imports: [SelectionPanel] }).compileComponents();
    const fixture = TestBed.createComponent(SelectionPanel);
    fixture.componentRef.setInput('invoices', list);
    fixture.componentRef.setInput('summary', summary);
    fixture.componentRef.setInput('busy', busy);
    await fixture.whenStable();
    return fixture;
  }
  const root = (f: { nativeElement: unknown }) => f.nativeElement as HTMLElement;

  it('SinElegidas_NoSeDibuja', async () => {
    expect(root(await create([])).querySelector('aside')).toBeNull();
  });

  it('FilaConInsigniaIdVencimientoPlazoYValorDeLaApi_SinTotalSinResumen', async () => {
    const el = root(await create([inv('INV-012', '10000.00'), inv('INV-009', '2500.50')]));
    expect(el.querySelectorAll('.row').length).toBe(2);
    expect(el.querySelector('.code')!.textContent).toBe('012');
    expect(el.textContent).toContain('INV-012');
    expect(el.textContent).toContain('vence 2026-04-16 · 45 d');
    expect(el.textContent).toContain('$10,000.00');
    expect(el.textContent).not.toContain('Valor total');
    expect(el.querySelector('h2')!.textContent).toContain('(2)');
  });

  it('ConResumenDelBackend_MuestraValorTotalTalCual', async () => {
    const el = root(await create([inv('INV-001', '10.00')], { count: 1, totalAmount: '12500.50', minTermDays: 10, maxTermDays: 45, items: [], creditImpact: null }));
    expect(el.querySelector('.total')!.textContent).toContain('$12,500.50');
    expect(el.querySelector('.term')!.textContent).toContain('10–45 d');
  });

  it('ConFaltante_MuestraAvisoCompactoConElShortfallDeLaApi', async () => {
    const ci = { toReserve: '55000.00', sufficient: false, shortfall: '15000.00' };
    const el = root(await create([inv('INV-001', '10.00')], { count: 1, totalAmount: '55000.00', minTermDays: 10, maxTermDays: 45, items: [], creditImpact: ci }));
    expect(el.querySelector('.short')!.textContent).toContain('Faltan $15,000.00 de cupo');
  });

  it('MientrasLlegaElResumen_SimularQuedaDeshabilitado', async () => {
    const f = await create([inv('INV-001', '10.00')]);
    f.componentRef.setInput('summaryLoading', true);
    await f.whenStable();
    expect(root(f).querySelector<HTMLButtonElement>('.go')!.disabled).toBe(true);
  });

  it('Quitar_QuitarTodas_YSimular_EmitenSusEventos', async () => {
    const f = await create([inv('INV-001', '10.00'), inv('INV-002', '20.00')]);
    const ids: string[] = [];
    let cleared = 0;
    let simulated = 0;
    f.componentInstance.remove.subscribe((id) => ids.push(id));
    f.componentInstance.clear.subscribe(() => cleared++);
    f.componentInstance.simulate.subscribe(() => simulated++);
    const el = root(f);
    const x = el.querySelectorAll<HTMLButtonElement>('.x')[1];
    expect(x.getAttribute('aria-label')).toBe('Quitar INV-002 de la selección');
    x.click();
    el.querySelector<HTMLButtonElement>('.head button')!.click();
    const go = el.querySelector<HTMLButtonElement>('.go')!;
    expect(go.textContent).toContain('Simular (2)');
    go.click();
    expect([ids, cleared, simulated]).toEqual([['INV-002'], 1, 1]);
  });

  it('Ocupado_DeshabilitaSimular', async () => {
    const f = await create([inv('INV-001', '10.00')], null, true);
    const go = root(f).querySelector<HTMLButtonElement>('.go')!;
    expect(go.disabled).toBe(true);
    expect(go.textContent).toContain('Simulando');
  });

  it('BotonMovil_AbreYCierraLaHoja', async () => {
    const f = await create([inv('INV-001', '10.00')]);
    const toggle = root(f).querySelector<HTMLButtonElement>('.toggle')!;
    expect(toggle.textContent).toContain('Elegidas (1)');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    toggle.click();
    await f.whenStable();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(root(f).querySelector('.panel')!.classList).toContain('open');
  });

  it('ListaEsRegionViva', async () => {
    expect(root(await create([inv('INV-001', '10.00')])).querySelector('ul')!.getAttribute('aria-live')).toBe('polite');
  });
});
