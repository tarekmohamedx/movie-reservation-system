import { useEffect, useState } from 'react';
import { listDisputes, listPayments, openDispute, resolveDispute, type Payment, type PaymentDisputeItem } from '../../api/payments';
import { PageHeader, FormCard, SectionHeader, EmptyState, StatusBadge } from '../../components/ui';

function paymentTone(p: Payment): 'success' | 'info' | 'neutral' {
  if (p.isRefunded) return 'neutral';
  if (p.status === 'Received') return 'success';
  return 'info';
}

export function AdminPayments() {
  const [reservationId, setReservationId] = useState('');
  const [payments, setPayments] = useState<Payment[]>([]);
  const [disputes, setDisputes] = useState<PaymentDisputeItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const loadDisputes = () => {
    setLoading(true);
    listDisputes().then(setDisputes).catch((e) => setError(e?.response?.data?.error ?? 'Failed')).finally(() => setLoading(false));
  };
  useEffect(loadDisputes, []);

  const loadPayments = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try { setPayments(await listPayments(reservationId.trim())); }
    catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'No payments found.'); }
  };

  const handleOpen = async (payment: Payment) => {
    const reason = prompt('Reason for opening this dispute?');
    if (!reason) return;
    setError(null);
    try { await openDispute(payment.id, reason); loadDisputes(); if (reservationId) setPayments(await listPayments(reservationId)); }
    catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Could not open dispute.'); }
  };

  const handleResolve = async (payment: { id: string }) => {
    const refund = confirm('Issue a full refund on this payment?\n\nOK = refund, Cancel = resolve without refund.');
    const note = prompt('Resolution note (optional)') ?? '';
    setError(null);
    try {
      await resolveDispute(payment.id, refund, note || undefined);
      loadDisputes();
      if (reservationId) setPayments(await listPayments(reservationId));
    } catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Could not resolve dispute.'); }
  };

  return (
    <div className="page">
      <PageHeader
        eyebrow="Payments"
        title="Payments & disputes"
        subtitle="Refunds are queued, then confirmed by the provider. Pending or failed refunds are not completed."
      />

      {error && <p className="error-text">{error}</p>}

      <FormCard title="Look up payments for a reservation">
        <form className="form-grid" onSubmit={loadPayments}>
          <div className="field"><label htmlFor="pay-res">Reservation ID</label><input id="pay-res" className="input" value={reservationId} onChange={(e) => setReservationId(e.target.value)} placeholder="GUID from a reservation" required /></div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-secondary" type="submit">Load payments</button></div>
        </form>
        {payments.length > 0 && (
          <div className="table-scroll" style={{ marginTop: 'var(--space-lg)' }}>
            <table className="data-table">
              <thead><tr><th>Receipt</th><th>Amount</th><th>Status</th><th>Refund</th><th>Dispute</th><th></th></tr></thead>
              <tbody>
                {payments.map((p) => (
                  <tr key={p.id}>
                    <td>{p.receiptNumber || p.gatewayPaymentId || p.id}</td>
                    <td>{p.amount} {p.currency}</td>
                    <td><StatusBadge label={p.status} tone={paymentTone(p)} /></td>
                    <td>{p.isRefunded ? `${p.refundedAmount} ${p.currency}` : (p.refundStatus ?? '—')}</td>
                    <td>{p.disputeStatus ? <StatusBadge label={p.disputeStatus} tone={p.disputeStatus === 'Opened' ? 'info' : 'success'} /> : '—'}</td>
                    <td className="admin-actions">
                      {!p.disputeStatus && p.status === 'Received' && <button className="btn btn-tertiary btn-sm" onClick={() => handleOpen(p)}>Open dispute</button>}
                      {p.disputeStatus === 'Opened' && <button className="btn btn-tertiary btn-sm" onClick={() => handleResolve(p)}>Resolve</button>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </FormCard>

      <SectionHeader title="All disputes" hint="Opened and resolved" />
      {loading ? <div className="loading">Loading…</div> : disputes.length === 0 ? (
        <EmptyState title="No disputes" description="Opened or resolved disputes will appear here." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>User</th><th>Movie</th><th>Receipt</th><th>Amount</th><th>Dispute</th><th>Reason</th><th>Refund</th><th></th></tr></thead>
            <tbody>
              {disputes.map((p) => (
                <tr key={p.paymentId}>
                  <td>{p.username}</td><td>{p.movieTitle}</td>
                  <td>{p.gatewayPaymentId || p.paymentId}</td>
                  <td>{p.amount} {p.currency}</td>
                  <td><StatusBadge label={p.disputeStatus ?? '—'} tone={p.disputeStatus === 'Resolved' ? 'success' : 'info'} /></td>
                  <td>{p.disputeReason}</td>
                  <td>{p.isRefunded ? 'Yes' : '—'}</td>
                  <td>{p.disputeStatus === 'Opened' && <button className="btn btn-tertiary btn-sm" onClick={() => handleResolve({ id: p.paymentId })}>Resolve</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
