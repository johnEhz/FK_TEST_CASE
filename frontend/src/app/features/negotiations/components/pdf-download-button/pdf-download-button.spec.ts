import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { API_BASE_URL } from '../../../../core/api/api-config';
import { AuthService } from '../../../../core/auth/auth.service';
import { FileSaver } from '../../../../core/files/file-saver';
import { apiInterceptor } from '../../../../core/interceptors/api-interceptor';
import { DialogService } from '../../../../core/ui/dialog.service';
import { PdfDownloadButton } from './pdf-download-button';

const BASE = 'http://api.test';
const ID = '3f2b8c1e-6a4d-4c8e-9b1a-0d5e7f9a1b2c';

describe('PdfDownloadButton', () => {
  const save = vi.fn();
  const error = vi.fn();
  let ctrl: HttpTestingController;

  beforeEach(() => {
    save.mockReset();
    error.mockReset();
    TestBed.configureTestingModule({
      imports: [PdfDownloadButton],
      providers: [
        provideHttpClient(withInterceptors([apiInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: BASE },
        { provide: AuthService, useValue: { token: () => 'jwt-abc', logout: vi.fn() } },
        { provide: FileSaver, useValue: { save } },
        { provide: DialogService, useValue: { error } },
      ],
    });
    ctrl = TestBed.inject(HttpTestingController);
  });

  afterEach(() => ctrl.verify());

  function create(inputs: Record<string, unknown>) {
    const fixture = TestBed.createComponent(PdfDownloadButton);
    for (const [k, v] of Object.entries(inputs)) fixture.componentRef.setInput(k, v);
    fixture.detectChanges();
    const button = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button')!;
    return { fixture, button };
  }

  const flush = () => new Promise((r) => setTimeout(r));

  it('Individual_PideElPdfDeEsaNegociacion_ConCabecerasYGuardaConElNombreDelBackend', () => {
    const { fixture, button } = create({ negotiationId: ID });
    expect(button().textContent).toContain('Descargar PDF');
    expect(button().querySelector('svg')!.getAttribute('aria-hidden')).toBe('true');
    button().click();
    const req = ctrl.expectOne(`${BASE}/api/v1/negotiations/${ID}/pdf`);
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-abc');
    expect(req.request.headers.get('X-Correlation-Id')).toBeTruthy();
    expect(req.request.headers.has('Idempotency-Key')).toBe(false);
    const blob = new Blob(['%PDF'], { type: 'application/pdf' });
    req.flush(blob, { headers: { 'Content-Disposition': `attachment; filename="negociacion-${ID}.pdf"` } });
    expect(save).toHaveBeenCalledWith(blob, `negociacion-${ID}.pdf`);
    fixture.detectChanges();
    expect(button().disabled).toBe(false);
  });

  it('Individual_SinContentDisposition_UsaElNombreDelContrato', () => {
    const { button } = create({ negotiationId: ID });
    button().click();
    ctrl.expectOne(`${BASE}/api/v1/negotiations/${ID}/pdf`).flush(new Blob(['%PDF']));
    expect(save.mock.calls[0][1]).toBe(`negociacion-${ID}.pdf`);
  });

  it('Global_ConFiltro_EnviaSoloStatus_SinPageNiPageSize', () => {
    const { button } = create({ status: 'DISBURSED' });
    button().click();
    const req = ctrl.expectOne((r) => r.url === `${BASE}/api/v1/negotiations/pdf`);
    expect(req.request.params.keys()).toEqual(['status']);
    expect(req.request.params.get('status')).toBe('DISBURSED');
    expect(req.request.params.has('page')).toBe(false);
    expect(req.request.params.has('pageSize')).toBe(false);
    req.flush(new Blob(['%PDF']), { headers: { 'Content-Disposition': 'attachment; filename="negociaciones-disbursed-2026-12-22.pdf"' } });
    expect(save.mock.calls[0][1]).toBe('negociaciones-disbursed-2026-12-22.pdf');
  });

  it('Global_SinFiltro_NoEnviaParametros_YElRespaldoDelNombreEsTodas', () => {
    const { button } = create({});
    button().click();
    const req = ctrl.expectOne((r) => r.url === `${BASE}/api/v1/negotiations/pdf`);
    expect(req.request.params.keys()).toEqual([]);
    req.flush(new Blob(['%PDF']));
    expect(save.mock.calls[0][1]).toMatch(/^negociaciones-todas-\d{4}-\d{2}-\d{2}\.pdf$/);
  });

  it('MientrasDescarga_QuedaDeshabilitadoConSpinner_YUnSegundoClicNoEnviaOtraSolicitud', () => {
    const { fixture, button } = create({ negotiationId: ID });
    button().click();
    fixture.detectChanges();
    expect(button().disabled).toBe(true);
    expect(button().querySelector('app-spinner')).not.toBeNull();
    expect(button().getAttribute('aria-busy')).toBe('true');
    fixture.componentInstance.download();
    const req = ctrl.expectOne(`${BASE}/api/v1/negotiations/${ID}/pdf`);
    req.flush(new Blob(['%PDF']));
    fixture.detectChanges();
    expect(button().disabled).toBe(false);
  });

  it('Error422ExportTooLarge_LeeElJsonDelBlobYMuestraMensajeConteoYTope', async () => {
    const { fixture, button } = create({});
    button().click();
    const body = { code: 'EXPORT_TOO_LARGE', message: 'El listado tiene más negociaciones que el máximo permitido para un PDF.', correlationId: 'c-422', context: { limit: '100', count: '240' } };
    ctrl.expectOne((r) => r.url === `${BASE}/api/v1/negotiations/pdf`).flush(new Blob([JSON.stringify(body)], { type: 'application/json' }), { status: 422, statusText: 'Unprocessable Entity' });
    await flush();
    expect(save).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalledTimes(1);
    const shown = error.mock.calls[0][0] as { message: string; correlationId: string };
    expect(shown.message).toContain('máximo permitido para un PDF');
    expect(shown.message).toContain('240');
    expect(shown.message).toContain('100');
    expect(shown.correlationId).toBe('c-422');
    fixture.detectChanges();
    expect(button().disabled).toBe(false);
  });

  it('OtroError_LeeElBlobYMuestraMensajeYCorrelationId', async () => {
    const { button } = create({ negotiationId: ID });
    button().click();
    const body = { code: 'NOT_FOUND', message: 'No existe.', correlationId: 'c-404' };
    ctrl.expectOne(`${BASE}/api/v1/negotiations/${ID}/pdf`).flush(new Blob([JSON.stringify(body)], { type: 'application/json' }), { status: 404, statusText: 'Not Found' });
    await flush();
    expect(error).toHaveBeenCalledWith({ message: 'No existe.', correlationId: 'c-404' });
  });

  it('ErrorSinJson_MuestraMensajeGenerico', async () => {
    const { button } = create({ negotiationId: ID });
    button().click();
    ctrl.expectOne(`${BASE}/api/v1/negotiations/${ID}/pdf`).flush(new Blob(['no es json']), { status: 500, statusText: 'Server Error' });
    await flush();
    expect(error.mock.calls[0][0].message).toBe('Ocurrió un error inesperado.');
  });
});
