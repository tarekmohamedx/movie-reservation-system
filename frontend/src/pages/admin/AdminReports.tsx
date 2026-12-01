import { cinemaDateTime } from '../../time';
import { useEffect, useState } from 'react';
import { reportCapacity, reportRevenue, reportFailedAttempts, downloadReportCsv, type CapacityItem, type RevenueReport, type FailedAttempt } from '../../api/admin';
import { PageHeader, FormCard, SectionHeader, EmptyState } from '../../components/ui';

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
      <PageHeader eyebrow="Insights" title="Reports" subtitle="Capacity, confirmed revenue and failed booking attempts." />

      <FormCard title="Date range">
        <form className="form-grid" onSubmit={(e) => { e.preventDefault(); load(); }}>
          <div className="field"><label htmlFor="rep-from">From</label><input id="rep-from" type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></div>
          <div className="field"><label htmlFor="rep-to">To</label><input id="rep-to" type="date" value={to} onChange={(e) => setTo(e.target.value)} /></div>
          <div className="form-actions" style={{ margin: 0 }}>
            <button className="btn btn-primary" type="submit">Apply</button>
            <button className="btn btn-tertiary" type="button" onClick={() => { setFrom(''); setTo(''); }}>Clear</button>
          </div>
        </form>
      </FormCard>

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : (
        <>
          <SectionHeader
            title="Capacity (per showtime)"
            action={<button className="btn btn-secondary btn-sm" onClick={() => download('/reports/capacity', 'capacity.csv')}>Download CSV</button>}
          />
          {cap.length === 0 ? <EmptyState title="No showtimes" /> : (
            <div className="table-scroll">
              <table className="data-table">
                <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Capacity</th><th>Reserved</th><th>Available</th></tr></thead>
                <tbody>
                  {cap.map((c) => (
                    <tr key={c.showtimeId}>
                      <td>{c.movieTitle}</td>
                      <td>{c.cinemaName} · {c.hallName}</td>
                      <td>{cinemaDateTime(c.startTime)}</td>
                      <td>{c.capacity}</td><td>{c.reserved}</td><td>{c.available}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          <SectionHeader
            title="Revenue"
            hint="Confirmed tickets only (D11)"
            action={<button className="btn btn-secondary btn-sm" onClick={() => download('/reports/revenue', 'revenue.csv')}>Download CSV</button>}
          />
          {rev && (
            <>
              <p className="muted" style={{ marginTop: 0 }}>Totals: {rev.totals.map((t) => `${t.amount} ${t.currency}`).join(', ') || '0'}</p>
              {rev.items.length === 0 ? <EmptyState title="No confirmed revenue" /> : (
                <div className="table-scroll">
                  <table className="data-table">
                    <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Seats</th><th>Revenue</th></tr></thead>
                    <tbody>
                      {rev.items.map((r) => (
                        <tr key={r.showtimeId}>
                          <td>{r.movieTitle}</td>
                          <td>{r.cinemaName} · {r.hallName}</td>
                          <td>{cinemaDateTime(r.startTime)}</td>
                          <td>{r.confirmedSeats}</td><td>{r.revenue} {r.currency}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}

          <SectionHeader
            title="Failed booking attempts"
            hint="Including already-taken seats (U13)"
            action={<button className="btn btn-secondary btn-sm" onClick={() => download('/reports/failed-booking-attempts', 'failed-attempts.csv')}>Download CSV</button>}
          />
          {attempts.length === 0 ? <EmptyState title="No failed attempts" /> : (
            <div className="table-scroll">
              <table className="data-table">
                <thead><tr><th>User</th><th>Movie</th><th>Reason</th><th>Seats</th><th>When</th></tr></thead>
                <tbody>
                  {attempts.map((a) => (
                    <tr key={a.id}>
                      <td>{a.username}</td><td>{a.movieTitle}</td><td>{a.reason}</td>
                      <td>{a.seatLabels}</td><td>{cinemaDateTime(a.attemptedAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </div>
  );
}
