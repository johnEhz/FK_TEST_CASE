// Tipos del contrato aprobado en G2 (docs/api/openapi.yaml). Único lugar de tipos de la API.
// Montos y tasas llegan como texto decimal ("2500.50", "0.1050"): el frontend no los convierte ni calcula.

export type Money = string;
export type Rate = string;
export type Role = 'SUPPLIER' | 'OPERATOR';

export type ErrorCode =
  | 'VALIDATION_ERROR'
  | 'UNAUTHENTICATED'
  | 'FORBIDDEN'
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
  | 'DUPLICATE_IN_BATCH';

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
}

export interface LoginResponse {
  accessToken: string;
  tokenType: 'Bearer';
  expiresAt: string;
  role: Role;
  userId: string;
  supplierId?: string | null;
}

export type InvoiceStatus = 'AVAILABLE' | 'RESERVED' | 'NEGOTIATED' | 'BLOCKED';

export interface InvoiceReason {
  code: InvoiceReasonCode;
  message: string;
}

export interface Invoice {
  id: string;
  amount: Money;
  dueDate: string;
  status: InvoiceStatus;
  termDays?: number;
  eligible: boolean;
  ineligibleReasons: InvoiceReason[];
}

export interface InvoiceList {
  valueDate: string;
  items: Invoice[];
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
}
