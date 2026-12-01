import { cinemaTime, cinemaDateTime } from '../time';
import { useCallback, useEffect, useState } from 'react';
import { listReservations, cancelReservation, STATUS_LABELS, type Reservation } from '../api/reservations';
import { chargeReservation, startCheckout, USE_STRIPE } from '../api/payments';
import { PageHeader, StatusBadge, EmptyState, HoldCountdown, reservationTone } from '../components/ui';

export function MyReservationsPage() {
  const [reservations, setReservations] = useState<Reservation[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const [notice, setNotice] = useState<string | null>(null);

  const load = useCallback(() => {
    setLoading(true);
    setError(null);
    listReservations()
      .then(setReservations)
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed to load reservations.'))
      .finally(() => setLoading(false));
  }, []);

  useEffect(load, [load]);

  // Back from Stripe Checkout: the webhook confirms the reservation, so poll briefly.
  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const outcome = params.get('payment');
    if (!outcome) return;
    window.history.replaceState({}, '', window.location.pathname);
    if (outcome === 'cancelled') {
      setNotice('Payment cancelled. Your seats stay held until the hold expires.');
      return;
    }
    setNotice('Returned from checkout. Checking payment confirmation…');
    let tries = 0;
    const timer = window.setInterval(() => {
      tries += 1;
      listReservations()
        .then((list) => {
          setReservations(list);
          const id = params.get('reservation');
          if (list.some((x) => x.id === id && x.status === 1)) {
            setNotice('Payment confirmed. Your tickets are booked.');
            window.clearInterval(timer);
          } else if (tries >= 10) {
            setNotice('Payment is not confirmed yet. Refresh to check the reservation status.');
            window.clearInterval(timer);
          }
        })
        .catch(() => undefined);
    }, 2000);
    return () => window.clearInterval(timer);
  }, []);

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
      if (USE_STRIPE) {
        const session = await startCheckout(r.id);
        window.location.assign(session.url);
        return;
      }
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
      {notice && <p className="muted-text">{notice}</p>}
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
                  <div className="meta">{cinemaDateTime(r.startTime)}</div>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <StatusBadge label={STATUS_LABELS[r.status]} tone={reservationTone(r.status)} />
                  <div className="total">{r.totalPrice} {r.currency}</div>
                </div>
              </div>
              <div className="seats">
                Seats: {r.seats.map((s) => s.seatLabel).join(', ')}
                {r.status === 0 && r.expiresAt && (
                  <span className="muted"> · expires {cinemaTime(r.expiresAt)}</span>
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
