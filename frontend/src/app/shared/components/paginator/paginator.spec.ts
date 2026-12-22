import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Paginator } from './paginator';

describe('Paginator', () => {
  let fixture: ComponentFixture<Paginator>;
  const el = () => fixture.nativeElement as HTMLElement;
  const btns = () => Array.from(el().querySelectorAll<HTMLButtonElement>('.btns .btn'));

  async function setup(page: number, totalPages: number) {
    await TestBed.configureTestingModule({ imports: [Paginator] }).compileComponents();
    fixture = TestBed.createComponent(Paginator);
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('pageSize', 20);
    fixture.componentRef.setInput('totalItems', 45);
    fixture.componentRef.setInput('totalPages', totalPages);
    fixture.componentRef.setInput('noun', 'facturas');
    fixture.detectChanges();
  }

  it('render_PaginaIntermedia_MuestraResumenYAmbosBotonesActivos', async () => {
    await setup(2, 3);
    expect(el().querySelector('.summary')!.textContent).toContain('Página 2 de 3 · 45 facturas');
    expect(btns().map((b) => b.disabled)).toEqual([false, false]);
  });

  it('click_SiguienteYAnterior_EmitenLaPaginaPedida', async () => {
    await setup(2, 3);
    const sent: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => sent.push(p));
    btns()[1].click();
    btns()[0].click();
    expect(sent).toEqual([3, 1]);
  });

  it('render_PrimeraYUltima_DeshabilitaLosExtremos', async () => {
    await setup(1, 1);
    expect(btns().map((b) => b.disabled)).toEqual([true, true]);
  });

  it('onSize_OtroTamano_EmiteNumero', async () => {
    await setup(1, 3);
    const sent: number[] = [];
    fixture.componentInstance.pageSizeChange.subscribe((n) => sent.push(n));
    fixture.componentInstance.onSize('50');
    fixture.componentInstance.onSize('20');
    expect(sent).toEqual([50]);
  });
});
