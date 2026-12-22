import { ResponseMeta } from './response-meta';

/** Metadatos de una lista paginada (ADR-020). */
export interface PageMeta extends ResponseMeta {
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}
