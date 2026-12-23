import { HttpErrorResponse } from '@angular/common/http';

/**
 * Con `responseType: 'blob'`, el cuerpo de un error también llega como Blob. Lo lee como JSON y devuelve un
 * `HttpErrorResponse` con el cuerpo ya interpretado, para que `toDisplayError` muestre el mensaje y el correlationId del
 * backend. Si el cuerpo no es JSON, devuelve el error tal cual.
 */
export async function readBlobError(err: unknown): Promise<unknown> {
  if (!(err instanceof HttpErrorResponse) || !(err.error instanceof Blob)) return err;
  try {
    const parsed: unknown = JSON.parse(await err.error.text());
    return new HttpErrorResponse({
      error: parsed,
      headers: err.headers,
      status: err.status,
      statusText: err.statusText,
      url: err.url ?? undefined,
    });
  } catch {
    return new HttpErrorResponse({
      error: null,
      headers: err.headers,
      status: err.status,
      statusText: err.statusText,
      url: err.url ?? undefined,
    });
  }
}
