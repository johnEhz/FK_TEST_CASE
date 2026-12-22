import { PageMeta } from './page-meta';

/** Metadatos de GET /invoices (paginada, ADR-022): agrega la fecha valor. */
export interface InvoiceListMeta extends PageMeta {
  valueDate: string;
}
