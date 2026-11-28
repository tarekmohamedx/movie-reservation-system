import { useEffect, useState } from 'react';
import { reportCapacity, reportRevenue, reportFailedAttempts, downloadReportCsv, type CapacityItem, type RevenueReport, type FailedAttempt } from '../../api/admin';

export function AdminReports() {
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [cap, setCap] = useState<CapacityItem[]>([]);
  const [rev, setRev] = useState<RevenueReport | null>(null);
  const [attempts, setAttempts] = useState<FailedAttempt[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = () => {
    setLoading(true);
    setError(null);
    const f = from || undefined;
    const t = to || undefined;
    Promise.all([
      reportCapacity({ from: f, to: t }),
      reportRevenue(f, t),
      reportFailedAttempts({ from: f, to: t }),
    ])
      .then(([c, r, a]) => { setCap(c); setRev(r); setAttempts(a); })
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed'))
      .finally(() => setLoading(false));
  };
  useEffect(load, []);

  const download = async (path: string, filename: string) => {
    const csv = await downloadReportCsv(path, { from: from || undefined, to: to || undefined });
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div className="page">
      <h1>Reports</h1>
      <div className="date-row">
        <label>From</label>
        <input type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
        <label>To</label>
        <input type="date" value={to} onChange={(e) => setTo(e.target.value)} />
        <button className="btn btn-primary btn-sm" onClick={load}>Apply</button>
        <button className="btn btn-tertiary btn-sm" onClick={() => { setFrom(''); setTo(''); }}>Clear</button>
      </div>
      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : (
        <>
          <div className="admin-section">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h2>Capacity (per showtime)</h2>
              <button className="btn btn-secondary btn-sm" onClick={() => download('/reports/capacity', 'capacity.csv')}>Download CSV</button>
            </div>
            <table className="admin-table">
              <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Capacity</th><th>Reserved</th><th>Available</th></tr></thead>
              <tbody>
                {cap.map((c) => (
                  <tr key={c.showtimeId}>
                    <td>{c.movieTitle}</td>
                    <td>{c.cinemaName} · {c.hallName}</td>
                    <td>{new Date(c.startTime).toLocaleString()}</td>
                    <td>{c.capacity}</td>
                    <td>{c.reserved}</td>
                    <td>{c.available}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {cap.length === 0 && <div className="empty"><h2>No showtimes</h2></div>}
          </div>

          <div className="admin-section">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h2>Revenue (D11)</h2>
              <button className="btn btn-secondary btn-sm" onClick={() => download('/reports/revenue', 'revenue.csv')}>Download CSV</button>
            </div>
            {rev && (
              <>
                <p className="muted">Totals: {rev.totals.map((t) => `${t.amount} ${t.currency}`).join(', ') || '0'}</p>
                <table className="admin-table">
                  <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Seats</th><th>Revenue</th></tr></thead>
                  <tbody>
                    {rev.items.map((r) => (
                      <tr key={r.showtimeId}>
                        <td>{r.movieTitle}</td>
                        <td>{r.cinemaName} · {r.hallName}</td>
                        <td>{new Date(r.startTime).toLocaleString()}</td>
                        <td>{r.confirmedSeats}</td>
                        <td>{r.revenue} {r.currency}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {rev.items.length === 0 && <div className="empty"><h2>No confirmed revenue</h2></div>}
              </>
            )}
          </div>

          <div className="admin-section">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h2>Failed booking attempts (U13)</h2>
              <button className="btn btn-secondary btn-sm" onClick={() => download('/reports/failed-booking-attempts', 'failed-attempts.csv')}>Download CSV</button>
            </div>
            <table className="admin-table">
              <thead><tr><th>User</th><th>Movie</th><th>Reason</th><th>Seats</th><th>When</th></tr></thead>
              <tbody>
                {attempts.map((a) => (
                  <tr key={a.id}>
                    <td>{a.username}</td>
                    <td>{a.movieTitle}</td>
                    <td>{a.reason}</td>
                    <td>{a.seatLabels}</td>
                    <td>{new Date(a.attemptedAt).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            {attempts.length === 0 && <div className="empty"><h2>No failed attempts</h2></div>}
          </div>
        </>
      )}
    </div>
  );
}