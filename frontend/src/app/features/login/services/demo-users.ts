import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of } from 'rxjs';

import { API_BASE_URL, DEMO_USERS_PATH } from '../../../core/api/api-config';
import { unwrap } from '../../../core/api/api-envelope';
import { ApiResponse } from '../../../core/api/api-response';
import { DemoUser } from '../../../core/api/models';
import { AccountOption } from '../../../shared/components/account-picker/account-picker';

/** Cuentas ficticias del Anexo A mas la mixta (ADR-021). Se usan si la API no entrega la lista (404 fuera de Development). */
export const FALLBACK_ACCOUNTS: AccountOption[] = [
  { email: 'proveedor1@demo.test', roles: ['SUPPLIER'] },
  { email: 'proveedor2@demo.test', roles: ['SUPPLIER'] },
  { email: 'operador@demo.test', roles: ['OPERATOR'] },
  { email: 'mixto@demo.test', roles: ['SUPPLIER', 'OPERATOR'] },
];

/** Cuentas de demostracion para la pantalla de ingreso. Nunca falla: ante cualquier error usa la lista fija. */
@Injectable({ providedIn: 'root' })
export class DemoUsersService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  list(): Observable<AccountOption[]> {
    return this.http.get<ApiResponse<DemoUser[]>>(`${this.base}${DEMO_USERS_PATH}`).pipe(
      unwrap(),
      map((users) => (users.length ? users.map(({ email, roles }) => ({ email, roles })) : FALLBACK_ACCOUNTS)),
      catchError(() => of(FALLBACK_ACCOUNTS)),
    );
  }
}
