import { ApiResponse } from './api-response';
import { PageMeta } from './page-meta';

/** Lista paginada: GET /negotiations (ADR-020). */
export type PagedResponse<T> = ApiResponse<T[], PageMeta>;
