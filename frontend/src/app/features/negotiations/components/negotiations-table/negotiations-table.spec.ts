import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { NegotiationPage } from '../../../../core/api/models';
import { NegotiationsTable } from './negotiations-table';

const data: NegotiationPage = {
  items: [
    { id: 'n-1', status: 'DISBURSEMENT_FAILED', supplierId: 'S-002', valueDate: '2026-03-02', createdAt: '2026-03-02T10:00:00-05:00', expiresAt: '2026-03-02T10:15:00-05:00', invoiceCount: 2, totals: { amount: '2700.50', discount: '19.25', commission: '14.50', net: '2666.75' }, paymentUnconfirmed: true },
  ],
  page: 2, pageSize: 20, totalItems: 21, totalPages: 3,
};

describe('NegotiationsTable', () => {
  let fixture: ComponentFixture<NegotiationsTable>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [NegotiationsTable], providers: [provideRouter([])] }).compileComponents();
    fixture = TestBed.createComponent(NegotiationsTable);
    fixture.componentRef.setInput('data', data);
  });

  it('render_Operador_MuestraProveedorYAvisoDeAtencion', () => {
    fixture.componentRef.setInput('isOperator', true);
    fixture.detectChanges();
    expect(el().textContent).toContain('S-002');
    expect(el().textContent).toContain('Requiere atención');
    expect(el().textContent).toContain('Pago sin confirmar');
  });

  it('render_Proveedor_OcultaColumnaProveedor', () => {
    fixture.detectChanges();
    expect(el().textContent).not.toContain('S-002');
    expect(el().textContent).not.toContain('Requiere atención');
  });

  it('click_Paginacion_EmitePaginaAnteriorYSiguiente', () => {
    fixture.detectChanges();
    const pages: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => pages.push(p));
    const [prev, next] = Array.from(el().querySelectorAll<HTMLButtonElement>('.actions button'));
    prev.click();
    next.click();
    expect(pages).toEqual([1, 3]);
  });
});