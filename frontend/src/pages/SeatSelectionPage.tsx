import { useEffect, useState } from 'react';
import { useNavigate, useParams, useLocation } from 'react-router-dom';
import { getSeats, type SeatInfo } from '../api/showtimes';
import { createReservation } from '../api/reservations';
import { PageHeader, StatCard } from '../components/ui';

export function SeatSelectionPage() {
  const { showtimeId } = useParams<{ showtimeId: string }>();
  const navigate = useNavigate();
  const [seats, setSeats] = useState<SeatInfo[]>([]);
  const [capacity, setCapacity] = useState(0);
  const [available, setAvailable] = useState(0);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const location = useLocation() as { state?: { price?: number; currency?: string } };
  const [price] = useState<number | null>(location.state?.price ?? null);
  const [currency] = useState(location.state?.currency ?? 'EGP');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    if (!showtimeId) return;
    setLoading(true);
    getSeats(showtimeId)
      .then((d) => {
        setSeats(d.seats);
        setCapacity(d.capacity);
        setAvailable(d.available);
      })
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed to load seats.'))
      .finally(() => setLoading(false));
  }, [showtimeId]);

  const toggle = (seat: SeatInfo) => {
    if (!seat.isAvailable) return;
    setSelected((prev) => {
      const next = new Set(prev);
      if (next.has(seat.seatId)) next.delete(seat.seatId);
      else next.add(seat.seatId);
      return next;
    });
  };

  const handleBook = async () => {
    if (!showtimeId || selected.size === 0) return;
    setSubmitting(true);
    setError(null);
    try {
      await createReservation(showtimeId, Array.from(selected));
      navigate('/reservations');
    } catch (e: unknown) {
      const err = e as { response?: { status?: number; data?: { error?: string; takenSeats?: string[] } } };
      if (err?.response?.status === 409) {
        const taken = err.response?.data?.takenSeats?.join(', ');
        setError(`Some seats were taken: ${taken ?? 'unknown'}. Please reselect.`);
        const d = await getSeats(showtimeId);
        setSeats(d.seats);
        setAvailable(d.available);
        setSelected(new Set());
      } else {
        setError(err?.response?.data?.error ?? 'Booking failed.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) return <div className="loading">Loading seats…</div>;
  if (error && seats.length === 0) return <div className="page"><p className="error-text">{error}</p></div>;

  const selectedPrice = price !== null ? price * selected.size : null;
  const taken = capacity - available;

  return (
    <div className="page">
      <PageHeader
        eyebrow="Checkout"
        title="Select seats"
        subtitle="Choose the seats you want, then confirm your hold. Payment comes next."
      />

      <div className="stat-row">
        <StatCard label="Capacity" value={capacity} />
        <StatCard label="Available" value={available} />
        <StatCard label="Selected" value={selected.size} />
        <StatCard
          label="Total"
          value={selectedPrice !== null ? `${selectedPrice} ${currency}` : '—'}
          hint={selectedPrice === null ? 'Price shown on the movie page' : undefined}
        />
      </div>

      <div className="card">
        <div className="seat-grid" style={{ gridTemplateColumns: `repeat(8, 36px)` }}>
          {seats.map((s) => (
            <button
              key={s.seatId}
              className={`seat${selected.has(s.seatId) ? ' selected' : ''}${!s.isAvailable ? ' taken' : ''}`}
              disabled={!s.isAvailable}
              onClick={() => toggle(s)}
              title={s.label}
              aria-label={`Seat ${s.label}`}
            >
              {s.label}
            </button>
          ))}
        </div>
        <div className="seat-legend">
          <span><i className="legend-swatch" /> Available</span>
          <span><i className="legend-swatch selected" /> Selected</span>
          <span><i className="legend-swatch taken" /> Taken ({taken})</span>
        </div>
      </div>

      {error && <p className="error-text" style={{ marginTop: 'var(--space-lg)' }}>{error}</p>}

      <div className="form-actions" style={{ marginTop: 'var(--space-xl)' }}>
        <button className="btn btn-primary" onClick={handleBook} disabled={selected.size === 0 || submitting}>
          {submitting ? 'Booking…' : `Book ${selected.size} seat${selected.size === 1 ? '' : 's'}`}
        </button>
        <button className="btn btn-secondary" onClick={() => navigate(-1)}>Back</button>
      </div>
    </div>
  );
}
