import { useEffect, useState } from 'react';
import { listReservations, cancelReservation, STATUS_LABELS, type Reservation } from '../api/reservations';

export function MyReservationsPage() {
  const [reservations, setReservations] = useState<Reservation[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [cancelling, setCancelling] = useState<string | null>(null);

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
    setCancelling(id);
    try {
      await cancelReservation(id);
      load();
    } catch (e: unknown) {
      const err = e as { response?: { data?: { error?: string } } };
      alert(err?.response?.data?.error ?? 'Cancellation failed.');
    } finally {
      setCancelling(null);
    }
  };

  return (
    <div className="page">
      <h1>My reservations</h1>
      {loading && <div className="loading">Loading…</div>}
      {error && <p className="error-text">{error}</p>}

      {!loading && !error && reservations.length === 0 && (
        <div className="empty">
          <h2>No reservations yet</h2>
          <p>Browse movies to book your first ticket.</p>
        </div>
      )}

      <div className="reservation-list">
        {reservations.map((r) => {
          const canCancel = r.status === 0 || r.status === 1; // Pending or Confirmed
          return (
            <div key={r.id} className="reservation-card">
              <div className="row">
                <div>
                  <h3 className="title">{r.movieTitle}</h3>
                  <div className="meta">{r.cinemaName} · {r.hallName}</div>
                  <div className="meta">{new Date(r.startTime).toLocaleString()}</div>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <span className={`badge ${r.status === 1 ? 'badge-success' : ''}`}>{STATUS_LABELS[r.status]}</span>
                  <div className="total" style={{ marginTop: 4 }}>{r.totalPrice} {r.currency}</div>
                </div>
              </div>
              <div className="seats">
                Seats: {r.seats.map((s) => s.seatLabel).join(', ')}
                {r.status === 0 && r.expiresAt && (
                  <span className="muted"> · expires {new Date(r.expiresAt).toLocaleTimeString()}</span>
                )}
              </div>
              {canCancel && (
                <div style={{ marginTop: 'var(--space-md)' }}>
                  <button
                    className="btn btn-secondary btn-sm"
                    disabled={cancelling === r.id}
                    onClick={() => handleCancel(r.id)}
                  >
                    {cancelling === r.id ? 'Cancelling…' : 'Cancel'}
                  </button>
                </div>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}