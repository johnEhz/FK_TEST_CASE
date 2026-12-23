import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { of } from 'rxjs';

import { Negotiation } from '../api/models';

const fire = vi.hoisted(() => vi.fn());
const showValidationMessage = vi.hoisted(() => vi.fn());
vi.mock('sweetalert2/dist/sweetalert2.esm.all.js', () => ({
  default: { fire, stopTimer: vi.fn(), resumeTimer: vi.fn(), getHtmlContainer: () => document.body, showValidationMessage, isLoading: () => false, getConfirmButton: () => null },
}));

import { DialogService } from './dialog.service';

const quote = {
  id: 'n-1',
  status: 'QUOTED',
  items: [{ invoiceId: 'INV-001', annualRate: '0.1050', termDays: 45 }],
  totals: { amount: '10000.00', discount: '131.25', commission: '50.00', net: '9818.75' },
  creditImpact: null,
} as unknown as Negotiation;

describe('DialogService', () => {
  let service: DialogService;

  beforeEach(() => {
    fire.mockReset();
    TestBed.configureTestingModule({});
    service = TestBed.inject(DialogService);
  });

  it('confirmSimulation_Acepta_DevuelveTrue_TituloConCantidadSinTabla', async () => {
    fire.mockResolvedValue({ isConfirmed: true });
    expect(await service.confirmSimulation(2, of({ status: 'loading' as const }), () => undefined, () => Promise.resolve())).toBe(true);
    const opts = fire.mock.calls[0][0];
    expect(opts.showCancelButton).toBe(true);
    expect(opts.title).toBe('¿Simular 2 facturas?');
    const html = opts.html as HTMLElement;
    expect(html.querySelector('table')).toBeNull();
    expect(html.textContent).toContain('Simular no reserva nada.');
    expect(opts.customClass.container).toBe('pp-swal');
  });

  it('confirmSimulation_Cancela_DevuelveFalse', async () => {
    fire.mockResolvedValue({ isConfirmed: false, isDismissed: true });
    expect(await service.confirmSimulation(1, of({ status: 'loading' as const }), () => undefined, () => Promise.resolve())).toBe(false);
  });

  it('confirmSimulation_PreConfirm_EsperaLaCotizacion_YSiFallaMuestraElErrorSinCerrar', async () => {
    fire.mockResolvedValue({ isConfirmed: false });
    await service.confirmSimulation(1, of({ status: 'loading' as const }), () => undefined, () => Promise.reject({ message: 'Fallo', correlationId: 'c-1' }));
    const opts = fire.mock.calls[0][0];
    expect(await opts.preConfirm()).toBe(false);
    expect(showValidationMessage).toHaveBeenCalledWith('Fallo (Referencia: c-1)');
    expect(opts.allowOutsideClick()).toBe(true);
  });

  it('confirmNegotiation_MuestraTasaDelBackendConFormato', async () => {
    fire.mockResolvedValue({ isConfirmed: true });
    expect(await service.confirmNegotiation(quote)).toBe(true);
    const html = (fire.mock.calls[0][0].html as HTMLElement).textContent;
    expect(html).toContain('10.50%');
    expect(html).toContain('Recibes');
    expect(html).toContain('$9,818.75');
  });

  it('chooseRole_ElegirUnRol_DevuelveElRolElegido', async () => {
    fire.mockResolvedValue({ isConfirmed: true, value: 'OPERATOR' });
    expect(await service.chooseRole(['SUPPLIER', 'OPERATOR'], 'SUPPLIER')).toBe('OPERATOR');
    const opts = fire.mock.calls[0][0];
    expect(opts.allowOutsideClick).toBe(false);
    expect(opts.showCancelButton).toBe(true);
  });

  it('chooseRole_CancelarCerrarOEscape_DevuelveNull', async () => {
    for (const reason of ['cancel', 'close', 'esc']) {
      fire.mockResolvedValue({ isConfirmed: false, isDismissed: true, dismiss: reason });
      expect(await service.chooseRole(['SUPPLIER', 'OPERATOR'], 'SUPPLIER')).toBeNull();
    }
  });

  it('error_MuestraMensajeYCorrelationId', () => {
    fire.mockResolvedValue({});
    service.error({ message: 'Cupo insuficiente.', correlationId: 'c-123' });
    const opts = fire.mock.calls[0][0];
    expect(opts.toast).toBe(true);
    expect(opts.icon).toBe('error');
    expect((opts.html as HTMLElement).textContent).toContain('Cupo insuficiente.');
    expect((opts.html as HTMLElement).textContent).toContain('c-123');
  });

  it('success_MuestraElMensaje', () => {
    fire.mockResolvedValue({});
    service.success('Negociación confirmada.');
    expect(fire.mock.calls[0][0].icon).toBe('success');
  });
});
