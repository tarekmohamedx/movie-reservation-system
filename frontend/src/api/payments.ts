import api from './client';

export interface Payment {
  id: string;
  reservationId: string;
  amount: number;
  currency: string;
  status: string;
  receiptNumber: string | null;
  failureReason: string | null;
  receivedAt: string;
  isRefunded: boolean;
  refundedAmount: number | null;
  refundedAt: string | null;
  refundReason: string | null;
  gatewayPaymentId: string | null;
  disputeStatus: string | null;
  disputeReason: string | null;
  disputedAt: string | null;
  resolvedAt: string | null;
}

export interface PaymentChargeResponse {
  reservationId: string;
  status: string; // e.g. "Confirmed" | "Expired"
  isConfirmed: boolean;
  failureReason: string | null;
  payment: Payment | null;
}

/** Pay a Pending reservation through the configured gateway adapter (U10/D22). */
export async function chargeReservation(
  reservationId: string,
  idempotencyKey?: string,
  currency?: string,
): Promise<PaymentChargeResponse> {
  const { data } = await api.post<PaymentChargeResponse>(`/payments/${reservationId}/charge`, {
    idempotencyKey: idempotencyKey ?? null,
    currency: currency ?? null,
  });
  return data;
}

export async function listPayments(reservationId: string): Promise<Payment[]> {
  const { data } = await api.get<Payment[]>(`/payments/${reservationId}`);
  return data;
}

export interface PaymentDisputeItem {
  paymentId: string;
  reservationId: string;
  username: string;
  movieTitle: string;
  amount: number;
  currency: string;
  status: string;
  disputeStatus: string | null;
  disputeReason: string | null;
  disputedAt: string | null;
  resolvedAt: string | null;
  isRefunded: boolean;
  gatewayPaymentId: string | null;
}

/** Admin: list payments with an opened or resolved dispute (D23). */
export async function listDisputes(): Promise<PaymentDisputeItem[]> {
  const { data } = await api.get<PaymentDisputeItem[]>('/payments/disputes');
  return data;
}

export async function openDispute(paymentId: string, reason: string): Promise<Payment> {
  const { data } = await api.post<Payment>(`/payments/${paymentId}/dispute`, { reason });
  return data;
}

export async function resolveDispute(paymentId: string, refund: boolean, note?: string): Promise<Payment> {
  const { data } = await api.post<Payment>(`/payments/${paymentId}/resolve-dispute`, {
    refund,
    note: note ?? null,
  });
  return data;
}
