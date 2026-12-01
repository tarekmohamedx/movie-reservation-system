import { cinemaDateTime } from '../../time';
import { useEffect, useState } from 'react';
import { listAdminReservations, type AdminReservation } from '../../api/admin';
import { STATUS_LABELS } from '../../api/reservations';
import { PageHeader, EmptyState, StatusBadge, reservationTone } from '../../components/ui';

export function AdminReservations() {
  const [reservations, setReservations] = useState<AdminReservation[]>([]);
  const [status, setStatus] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const load = () => {
    setLoading(true);
    const filters: { status?: number } = {};
    if (status !== '') filters.status = parseInt(status, 10);
    listAdminReservations(filters).then(setReservations).catch((e) => setError(e?.response?.data?.error ?? 'Failed')).finally(() => setLoading(false));
  };
  useEffect(load, [status]);

  return (
    <div className="page">
      <PageHeader eyebrow="Bookings" title="Reservations" subtitle="All reservations across every user." />

      <div className="toolbar">
        <div className="field">
          <label htmlFor="res-status">Status</label>
          <select id="res-status" className="input" style={{ minWidth: 200 }} value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">All</option>
            {Object.keys(STATUS_LABELS).map((k) => <option key={k} value={k}>{STATUS_LABELS[Number(k)]}</option>)}
          </select>
        </div>
      </div>

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : reservations.length === 0 ? (
        <EmptyState title="No reservations" description="No bookings match this filter." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>User</th><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Status</th><th>Total</th><th>Seats</th></tr></thead>
            <tbody>
              {reservations.map((r) => (
                <tr key={r.id}>
                  <td>{r.username}</td>
                  <td>{r.movieTitle}</td>
                  <td>{r.cinemaName} · {r.hallName}</td>
                  <td>{cinemaDateTime(r.startTime)}</td>
                  <td><StatusBadge label={STATUS_LABELS[r.status]} tone={reservationTone(r.status)} /></td>
                  <td>{r.totalPrice} {r.currency}</td>
                  <td>{r.seats.map((s) => s.seatLabel).join(', ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
