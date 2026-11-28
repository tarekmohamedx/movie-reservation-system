import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { getSeatMap, type SeatMapResponse } from '../../api/admin';
import { PageHeader, StatCard, EmptyState } from '../../components/ui';

export function AdminSeatMap() {
  const { showtimeId } = useParams<{ showtimeId: string }>();
  const [map, setMap] = useState<SeatMapResponse | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    if (!showtimeId) return;
    setLoading(true);
    getSeatMap(showtimeId)
      .then(setMap)
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed to load seat map.'))
      .finally(() => setLoading(false));
  }, [showtimeId]);

  const seats = map?.rows.flatMap((r) => r.seats) ?? [];
  const booked = seats.filter((s) => s.status === 'Booked').length;
  const held = seats.filter((s) => s.status === 'Held').length;
  const available = seats.filter((s) => s.status === 'Available').length;

  return (
    <div className="page">
      <PageHeader
        eyebrow="Schedule"
        title="Seat map"
        subtitle="Live occupancy derived from reservations for this showtime."
        actions={<Link to="/admin/showtimes" className="btn btn-tertiary btn-sm">Back to showtimes</Link>}
      />

      {loading && <div className="loading">Loading seat map…</div>}
      {error && <p className="error-text">{error}</p>}

      {!loading && !error && !map && <EmptyState title="Seat map unavailable" description="This showtime may not exist." />}

      {map && (
        <>
          <div className="stat-row">
            <StatCard label="Capacity" value={map.capacity} />
            <StatCard label="Available" value={available} />
            <StatCard label="Held" value={held} hint="Pending holds" />
            <StatCard label="Booked" value={booked} hint="Confirmed" />
          </div>

          <div className="card">
            {map.rows.map((row) => (
              <div key={row.rowLabel} className="date-row" style={{ marginBottom: 8 }}>
                <span className="badge badge-neutral" style={{ minWidth: 28, textAlign: 'center' }}>{row.rowLabel}</span>
                <div className="seat-grid" style={{ display: 'inline-grid', gridTemplateColumns: `repeat(${row.seats.length}, 36px)`, margin: 0 }}>
                  {row.seats.map((s) => (
                    <span
                      key={s.id}
                      className={`seat ${s.status === 'Available' ? '' : s.status.toLowerCase()}`}
                      title={`${s.label} · ${s.status}${s.username ? ` · ${s.username}` : ''}`}
                    >
                      {s.label}
                    </span>
                  ))}
                </div>
              </div>
            ))}
            <div className="seat-legend">
              <span><i className="legend-swatch" /> Available</span>
              <span><i className="legend-swatch held" /> Held (pending)</span>
              <span><i className="legend-swatch taken" /> Booked</span>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
