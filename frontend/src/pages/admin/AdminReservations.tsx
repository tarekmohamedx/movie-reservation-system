import { useEffect, useState } from 'react';
import { listAdminReservations, type AdminReservation } from '../../api/admin';
import { STATUS_LABELS } from '../../api/reservations';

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
      <h1>Reservations (all users)</h1>
      <div className="date-row">
        <label>Status</label>
        <select className="input" style={{ width: 200 }} value={status} onChange={(e) => setStatus(e.target.value)}>
          <option value="">All</option>
          {Object.keys(STATUS_LABELS).map((k) => <option key={k} value={k}>{STATUS_LABELS[Number(k)]}</option>)}
        </select>
      </div>
      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : (
        <table className="admin-table">
          <thead><tr><th>User</th><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Status</th><th>Total</th><th>Seats</th></tr></thead>
          <tbody>
            {reservations.map((r) => (
              <tr key={r.id}>
                <td>{r.username}</td>
                <td>{r.movieTitle}</td>
                <td>{r.cinemaName} · {r.hallName}</td>
                <td>{new Date(r.startTime).toLocaleString()}</td>
                <td>{STATUS_LABELS[r.status]}</td>
                <td>{r.totalPrice} {r.currency}</td>
                <td>{r.seats.map((s) => s.seatLabel).join(', ')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {!loading && reservations.length === 0 && <div className="empty"><h2>No reservations</h2></div>}
    </div>
  );
}