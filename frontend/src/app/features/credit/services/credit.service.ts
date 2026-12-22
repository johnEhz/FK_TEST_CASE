import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../../../core/api/api-config';
import { CreditView } from '../../../core/api/models';

/** Cupo según el rol (GET /api/v1/credit). */
@Injectable({ providedIn: 'root' })
export class CreditService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  get(): Observable<CreditView> {
    return this.http.get<CreditView>(`${this.base}/api/v1/credit`);
  }
}
