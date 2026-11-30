import { useEffect, useState } from 'react';
import { listReservations, cancelReservation, STATUS_LABELS, type Reservation } from '../api/reservations';
import { chargeReservation } from '../api/payments';
import { PageHeader, StatusBadge, EmptyState, HoldCountdown, reservationTone } from '../components/ui';

export function MyReservationsPage() {
  const [reservations, setReservations] = useState<Reservation[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const load = () => {
    setLoading(true);
    setError(null);
    listReservations()
      .then(setReservations)
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed to load reservations.'))
      .finally(() => setLoading(false));
  };

  useEffect(load, []);

  const handleCancel = async (id: string) => {
    if (!confirm('Cancel this reservation?')) return;
    setBusy(id);
    try {
      await cancelReservation(id);
      load();
    } catch (e: unknown) {
      const err = e as { response?: { data?: { error?: string } } };
      alert(err?.response?.data?.error ?? 'Cancellation failed.');
    } finally {
      setBusy(null);
    }
  };

  const handlePay = async (r: Reservation) => {
    setBusy(r.id);
    setError(null);
    try {
      const result = await chargeReservation(r.id, undefined, r.currency);
      if (result.isConfirmed) {
        load();
      } else {
        setError(result.failureReason ?? 'Payment was not confirmed. The reservation has expired.');
        load();
      }
    } catch (e: unknown) {
      const err = e as { response?: { data?: { error?: string } } };
      setError(err?.response?.data?.error ?? 'Payment failed.');
    } finally {
      setBusy(null);
    }
  };

  return (
    <div className="page">
      <PageHeader
        eyebrow="Your tickets"
        title="My reservations"
        subtitle="Pending holds can be paid at any time before they expire."
      />

      {loading && <div className="loading">Loading…</div>}
      {error && <p className="error-text">{error}</p>}

      {!loading && !error && reservations.length === 0 && (
        <EmptyState title="No reservations yet" description="Browse movies to book your first ticket." />
      )}

      <div className="reservation-list">
        {reservations.map((r) => {
          const canCancel = r.status === 0 || r.status === 1;
          return (
            <article key={r.id} className="reservation-card">
              <div className="row">
                <div>
                  <h2 className="title">{r.movieTitle}</h2>
                  <div className="meta">{r.cinemaName} · {r.hallName}</div>
                  <div className="meta">{new Date(r.startTime).toLocaleString()}</div>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <StatusBadge label={STATUS_LABELS[r.status]} tone={reservationTone(r.status)} />
                  <div className="total">{r.totalPrice} {r.currency}</div>
                </div>
              </div>
              <div className="seats">
                Seats: {r.seats.map((s) => s.seatLabel).join(', ')}
                {r.status === 0 && r.expiresAt && (
                  <span className="muted"> · expires {new Date(r.expiresAt).toLocaleTimeString()}</span>
                )}
              </div>
              {r.status === 0 && r.expiresAt && <HoldCountdown expiresAt={r.expiresAt} onExpire={load} />}
              {(canCancel || r.status === 0) && (
                <div className="card-actions">
                  {r.status === 0 && (
                    <button className="btn btn-primary btn-sm" disabled={busy === r.id} onClick={() => handlePay(r)}>
                      {busy === r.id ? 'Processing…' : `Pay ${r.totalPrice} ${r.currency}`}
                    </button>
                  )}
                  {canCancel && (
                    <button className="btn btn-tertiary btn-sm" disabled={busy === r.id} onClick={() => handleCancel(r.id)}>
                      {busy === r.id ? 'Working…' : 'Cancel'}
                    </button>
                  )}
                </div>
              )}
            </article>
          );
        })}
      </div>
    </div>
  );
}
