import { ResponseMeta } from './response-meta';

/** Sobre de éxito con cuerpo (ADR-020). Los errores no se envuelven (ApiErrorBody). */
export interface ApiResponse<T, M extends ResponseMeta = ResponseMeta> {
  data: T;
  meta: M;
}
