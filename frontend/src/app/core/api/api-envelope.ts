import { map, OperatorFunction } from 'rxjs';

import { ApiResponse } from './api-response';
import { InvoiceListMeta } from './invoice-list-meta';
import { InvoiceList, Invoice, NegotiationPage, NegotiationSummary } from './models';
import { PagedResponse } from './paged-response';

/** Extrae data del sobre de un recurso (ADR-020). */
export const unwrap = <T>(): OperatorFunction<ApiResponse<T>, T> => map((r) => r.data);

/** GET /invoices: meta.valueDate + lista en data. */
export const toInvoiceList = (): OperatorFunction<ApiResponse<Invoice[], InvoiceListMeta>, InvoiceList> =>
  map((r) => ({ valueDate: r.meta.valueDate, items: r.data }));

/** GET /negotiations: lista en data, paginación en meta. */
export const toNegotiationPage = (): OperatorFunction<PagedResponse<NegotiationSummary>, NegotiationPage> =>
  map(({ data, meta }) => ({
    items: data,
    page: meta.page,
    pageSize: meta.pageSize,
    totalItems: meta.totalItems,
    totalPages: meta.totalPages,
  }));