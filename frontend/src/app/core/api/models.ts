// Tipos del contrato aprobado en G2 (docs/api/openapi.yaml). Único lugar de tipos de la API.
// Montos y tasas llegan como texto decimal ("2500.50", "0.1050"): el frontend no los convierte ni calcula.

export type Money = string;
export type Rate = string;
export type Role = 'SUPPLIER' | 'OPERATOR';

export type ErrorCode =
  | 'VALIDATION_ERROR'
  | 'UNAUTHENTICATED'
  | 'FORBIDDEN'
  | 'ROLE_NOT_ASSIGNED'
  | 'TOO_MANY_ATTEMPTS'
  | 'NOT_FOUND'
  | 'INVOICES_NOT_ELIGIBLE'
  | 'INSUFFICIENT_CREDIT'
  | 'QUOTE_EXPIRED'
  | 'TRANSITION_NOT_ALLOWED'
  | 'IDEMPOTENCY_KEY_REQUIRED'
  | 'IDEMPOTENCY_KEY_REUSED'
  | 'REQUEST_IN_PROGRESS'
  | 'INTERNAL_ERROR';

export type InvoiceReasonCode =
  | 'NOT_FOUND'
  | 'INVOICE_NOT_AVAILABLE'
  | 'IN_ACTIVE_NEGOTIATION'
  | 'TERM_TOO_SHORT'
  | 'TERM_TOO_LONG'
  | 'AMOUNT_BELOW_MINIMUM'
  | 'DUPLICATE_IN_BATCH'
  | 'INVOICE_PAST_DUE';

export interface FieldError {
  field: string;
  code: string;
  message: string;
}

export interface InvoiceError {
  invoiceId: string;
  code: InvoiceReasonCode;
  message: string;
}

export interface ApiErrorBody {
  code: ErrorCode;
  message: string;
  correlationId: string;
  fields?: FieldError[];
  invoices?: InvoiceError[];
  context?: Record<string, string>;
}

export interface LoginRequest {
  email: string;
  password: string;
  /** Opcional (ADR-021): rol con el que entrar. Solo se envia si la cuenta tiene varios. */
  role?: Role;
}

/** POST /auth/switch-role (ADR-021). */
export interface SwitchRoleRequest {
  role: Role;
}

export interface LoginResponse {
  accessToken: string;
  tokenType: 'Bearer';
  expiresAt: string;
  /** Rol del token (ADR-021). */
  activeRole: Role;
  /** Todos los roles del usuario, en el orden SUPPLIER, OPERATOR. */
  roles: Role[];
  userId: string;
  supplierId?: string | null;
}

/** GET /auth/demo-users (solo Development). */
export interface DemoUser {
  email: string;
  displayName: string;
  roles: Role[];
  supplierId: string | null;
}

export type InvoiceStatus = 'AVAILABLE' | 'RESERVED' | 'NEGOTIATED' | 'BLOCKED';

/** Estado visible que calcula el backend (ADR-024). El cliente no lo recalcula. */
export type InvoiceDisplayStatus = 'NEGOTIATED' | 'RESERVED' | 'BLOCKED' | 'PAST_DUE' | 'ELIGIBLE' | 'NOT_ELIGIBLE';

export interface InvoiceReason {
  code: InvoiceReasonCode;
  message: string;
}

export interface Invoice {
  id: string;
  amount: Money;
  dueDate: string;
  status: InvoiceStatus;
  displayStatus: InvoiceDisplayStatus;
  termDays?: number;
  eligible: boolean;
  ineligibleReasons: InvoiceReason[];
}

export interface InvoiceList {
  valueDate: string;
  items: Invoice[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface PayerCredit {
  limit: Money;
  reserved: Money;
  used: Money;
  available: Money;
}

export interface SupplierCredit {
  supplierId: string;
  name?: string;
  limit?: Money | null;
  reserved: Money;
  used: Money;
  available?: Money | null;
}

export interface SupplierCreditView {
  view: 'SUPPLIER';
  payerLimit: Money;
  payerAvailable: Money;
  supplier: SupplierCredit;
}

export interface OperatorCreditView {
  view: 'OPERATOR';
  payer: PayerCredit & { id: string; name: string };
  suppliers: SupplierCredit[];
}

export type CreditView = SupplierCreditView | OperatorCreditView;

export interface SimulateRequest {
  invoiceIds: string[];
}

export type NegotiationStatus =
  | 'QUOTED'
  | 'CONFIRMED'
  | 'CANCELLED'
  | 'EXPIRED'
  | 'DISBURSING'
  | 'DISBURSED'
  | 'DISBURSEMENT_FAILED'
  | 'CLOSED';

export interface NegotiationItem {
  invoiceId: string;
  amount: Money;
  termDays: number;
  annualRate: Rate;
  discount: Money;
  commission: Money;
  net: Money;
}

export interface Totals {
  amount: Money;
  discount: Money;
  commission: Money;
  net: Money;
}

/** Saldos proyectados de un cupo (ADR-024). limit solo viene en el del proveedor. */
export interface CreditProjection {
  limit?: Money;
  availableBefore: Money;
  /** Nunca es negativo (ADR-028): si no alcanza vale 0.00 y shortfall dice cuanto falta. */
  availableAfter: Money;
  /** Cuanto falta para que alcance, 0.00 si alcanza. Lo calcula el backend. */
  shortfall: Money;
}

/** Impacto informativo en el cupo de una cotizacion (QUOTED). Lo calcula el backend; no reserva nada (RN-10). */
export interface CreditImpact {
  asOf: string;
  toReserve: Money;
  payer: CreditProjection;
  supplier: CreditProjection | null;
  sufficient: boolean;
  /** Mayor faltante entre pagador y proveedor, 0.00 si alcanza (ADR-028). */
  shortfall: Money;
}

/** Cuerpo de POST /invoices/selection-summary (ADR-028): solo ids. */
export interface InvoiceSelectionRequest {
  invoiceIds: string[];
}

export interface Negotiation {
  id: string;
  status: NegotiationStatus;
  supplierId: string;
  valueDate: string;
  createdAt: string;
  expiresAt: string;
  confirmedAt?: string | null;
  items: NegotiationItem[];
  totals: Totals;
  paymentReference?: string | null;
  disbursementCycle: number;
  paymentUnconfirmed: boolean;
  /** Solo con status QUOTED; nulo en cualquier otro estado (ADR-024). */
  creditImpact: CreditImpact | null;
}

export type TimelineEventType =
  | 'STATE_CHANGE'
  | 'CREDIT_MOVEMENT'
  | 'PAYMENT_ATTEMPT'
  | 'TREASURY_QUERY'
  | 'AMBIGUITY_DETECTED'
  | 'AMBIGUITY_RESOLVED'
  | 'RESUMED_AFTER_RESTART';

export interface TimelineEvent {
  sequence: number;
  occurredAt: string;
  type: TimelineEventType;
  fromStatus?: NegotiationStatus | null;
  toStatus?: NegotiationStatus | null;
  actor: string;
  correlationId: string;
  note: string;
  creditScope?: 'PAYER' | 'SUPPLIER' | null;
  creditMovement?: 'RESERVE' | 'RELEASE' | 'USE' | null;
  amount?: Money | null;
  attempt?: number | null;
  outcome?: 'OK' | 'TRANSIENT_ERROR' | 'TIMEOUT' | 'REJECTED' | 'PAID' | 'NOT_FOUND' | null;
}

export interface NegotiationDetail extends Negotiation {
  timeline: TimelineEvent[];
}

export interface NegotiationSummary {
  id: string;
  status: NegotiationStatus;
  supplierId: string;
  valueDate: string;
  createdAt: string;
  expiresAt: string;
  invoiceCount: number;
  totals: Totals;
  paymentUnconfirmed?: boolean;
}

export interface NegotiationPage {
  items: NegotiationSummary[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

/** Una factura del resumen de la selección (GET /invoices/selection-summary, ADR-027). */
export interface InvoiceSelectionItem {
  invoiceId: string;
  dueDate: string;
  /** Puede ser negativo o cero. */
  termDays: number;
  amount: Money;
  eligible: boolean;
  reasons: InvoiceReason[];
}

/** Resumen de la selección que calcula el backend (ADR-027). El cliente solo lo muestra; no suma. */
export interface InvoiceSelectionSummary {
  count: number;
  /** Igual a creditImpact.toReserve. */
  totalAmount: Money;
  minTermDays: number;
  maxTermDays: number;
  items: InvoiceSelectionItem[];
  creditImpact: CreditImpact;
}
