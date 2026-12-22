import { Negotiation } from '../api/models';

/** Cotización vigente del flujo, guardada en sessionStorage para sobrevivir a una recarga (RF-F4). */
export interface StoredQuote {
  quote: Negotiation;
  /**
   * Instante local (ms) en que vence la cotización. Se toma la vigencia que fija el backend
   * (`expiresAt - createdAt`, ambos del reloj de negocio) y se cuenta desde que llegó la respuesta.
   * Así la cuenta regresiva no depende de que el reloj del navegador coincida con el reloj de
   * negocio, que es fijable por configuración. El backend sigue siendo quien decide el vencimiento.
   */
  deadlineMs: number;
}
