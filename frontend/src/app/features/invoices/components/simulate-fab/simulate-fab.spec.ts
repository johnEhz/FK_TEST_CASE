import { TestBed } from '@angular/core/testing';

import { SimulateFab } from './simulate-fab';

describe('SimulateFab', () => {
  async function create(count: number, busy = false) {
    await TestBed.configureTestingModule({ imports: [SimulateFab] }).compileComponents();
    const fixture = TestBed.createComponent(SimulateFab);
    fixture.componentRef.setInput('count', count);
    fixture.componentRef.setInput('busy', busy);
    await fixture.whenStable();
    return fixture;
  }
  const btn = (f: { nativeElement: unknown }) => (f.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button');

  it('SinElegidas_NoAparece', async () => {
    expect(btn(await create(0))).toBeNull();
  });

  it('ConElegidas_MuestraTextoConNumeroIconoYAriaLabel', async () => {
    const f = await create(3);
    const b = btn(f)!;
    expect(b.textContent).toContain('Simular (3)');
    expect(b.getAttribute('aria-label')).toBe('Simular 3 facturas elegidas');
    expect(b.querySelector('app-icon')!.querySelector('svg')!.getAttribute('aria-hidden')).toBe('true');
  });

  it('UnaElegida_AriaLabelEnSingular_YDesapareceAlQuedarEnCero', async () => {
    const f = await create(1);
    expect(btn(f)!.getAttribute('aria-label')).toBe('Simular 1 factura elegida');
    f.componentRef.setInput('count', 0);
    await f.whenStable();
    expect(btn(f)).toBeNull();
  });

  it('Clic_EmiteSimular_YOcupadoLoDeshabilita', async () => {
    const f = await create(2);
    let n = 0;
    f.componentInstance.simulate.subscribe(() => n++);
    btn(f)!.click();
    expect(n).toBe(1);
    f.componentRef.setInput('busy', true);
    await f.whenStable();
    expect(btn(f)!.disabled).toBe(true);
    expect(btn(f)!.textContent).toContain('Simulando');
  });
});