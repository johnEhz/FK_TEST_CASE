/** Error de programación: una escritura de negocio sin intento lógico (RN-18, RF-F4). */
export class MissingIdempotencyIntentError extends Error {
  constructor(method: string, url: string) {
    super(`La escritura ${method} ${url} no declara IDEMPOTENCY_INTENT.`);
    this.name = 'MissingIdempotencyIntentError';
  }
}
