import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { API_BASE_URL } from '../../../core/api/api-config';
import { AccountOption } from '../../../shared/components/account-picker/account-picker';
import { DemoUsersService, FALLBACK_ACCOUNTS } from './demo-users';

describe('DemoUsersService', () => {
  const URL = 'http://api.test/api/v1/auth/demo-users';
  let svc: DemoUsersService;
  let ctrl: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: 'http://api.test' }],
    });
    svc = TestBed.inject(DemoUsersService);
    ctrl = TestBed.inject(HttpTestingController);
  });
  afterEach(() => ctrl.verify());

  it('list_ApiResponde_UsaLasCuentasDelServidor', () => {
    let got: AccountOption[] = [];
    svc.list().subscribe((l) => (got = l));
    ctrl.expectOne(URL).flush({
      data: [{ email: 'mixto@demo.test', displayName: 'Mixto', roles: ['SUPPLIER', 'OPERATOR'], supplierId: 'S-001' }],
      meta: { correlationId: 'c' },
    });
    expect(got).toEqual([{ email: 'mixto@demo.test', roles: ['SUPPLIER', 'OPERATOR'] }]);
  });

  it('list_Responde404_UsaListaFijaConCuentaMixta', () => {
    let got: AccountOption[] = [];
    svc.list().subscribe((l) => (got = l));
    ctrl.expectOne(URL).flush({ code: 'NOT_FOUND', message: 'x' }, { status: 404, statusText: 'Not Found' });
    expect(got).toBe(FALLBACK_ACCOUNTS);
    expect(got.find((a) => a.email === 'mixto@demo.test')?.roles).toEqual(['SUPPLIER', 'OPERATOR']);
  });
});
