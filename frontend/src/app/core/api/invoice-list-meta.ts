import { ResponseMeta } from './response-meta';

/** Metadatos de GET /invoices (sin paginar): agrega la fecha valor. */
export interface InvoiceListMeta extends ResponseMeta {
  valueDate: string;
}
