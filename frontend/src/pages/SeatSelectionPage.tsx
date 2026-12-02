import { useEffect, useState } from 'react';
import { useNavigate, useParams, useLocation } from 'react-router-dom';
import { getSeats, type SeatInfo } from '../api/showtimes';
import { createReservation } from '../api/reservations';
import { PageHeader } from '../components/ui';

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

  // Group seats into rows by the letter prefix of the label (A1 -> row A).
  const rows = new Map<string, SeatInfo[]>();
  for (const s of seats) {
    const m = /^([A-Za-z]+)(\d+)$/.exec(s.label);
    const row = m ? m[1].toUpperCase() : '?';
    if (!rows.has(row)) rows.set(row, []);
    rows.get(row)!.push(s);
  }
  const num = (l: string) => parseInt(l.replace(/\D/g, ''), 10) || 0;
  const rowList = Array.from(rows.entries())
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([row, list]) => [row, [...list].sort((a, b) => a.label.localeCompare(b.label))] as const);
  const selectedLabels = seats.filter((s) => selected.has(s.seatId)).map((s) => s.label);

  return (
    <div className="page">
      <PageHeader
        eyebrow="Checkout"
        title="Select your seats"
        subtitle="Tap the seats you want. Your seats are held for 10 minutes once you confirm."
      />

      <div className="seat-layout">
        <div className="card seat-stage">
          <div className="screen" aria-hidden="true"><span>SCREEN</span></div>
          <div className="seat-map">
            {rowList.map(([row, list]) => {
              const mid = Math.ceil(list.length / 2);
              return (
                <div className="seat-row" key={row}>
                  <span className="row-label">{row}</span>
                  <div className="row-seats">
                    {list.map((s, idx) => (
                      <button
                        key={s.seatId}
                        className={`seat${selected.has(s.seatId) ? ' selected' : ''}${!s.isAvailable ? ' taken' : ''}${idx === mid ? ' aisle' : ''}`}
                        disabled={!s.isAvailable}
                        onClick={() => toggle(s)}
                        title={s.label}
                        aria-label={`Seat ${s.label}${!s.isAvailable ? ' (taken)' : ''}`}
                        aria-pressed={selected.has(s.seatId)}
                      >
                        {num(s.label)}
                      </button>
                    ))}
                  </div>
                  <span className="row-label">{row}</span>
                </div>
              );
            })}
          </div>
          <div className="seat-legend">
            <span><i className="legend-swatch" /> Available</span>
            <span><i className="legend-swatch selected" /> Selected</span>
            <span><i className="legend-swatch taken" /> Taken ({taken})</span>
          </div>
        </div>

        <aside className="card booking-summary">
          <p className="eyebrow">Your booking</p>
          <div className="summary-seats">
            {selectedLabels.length === 0
              ? <span className="muted">No seats selected yet</span>
              : selectedLabels.map((l) => <span key={l} className="seat-chip">{l}</span>)}
          </div>
          <dl className="summary-lines">
            <div><dt>Seats</dt><dd>{selected.size}</dd></div>
            <div><dt>Available</dt><dd>{available} / {capacity}</dd></div>
            {price !== null && <div><dt>Price per seat</dt><dd>{price} {currency}</dd></div>}
            <div className="total-line">
              <dt>Total</dt>
              <dd>{selectedPrice !== null ? `${selectedPrice} ${currency}` : '\u2014'}</dd>
            </div>
          </dl>
          <p className="hold-note">
            <span className="hold-dot" /> Seats are held for 10 minutes after you confirm. Pay before the timer runs out.
          </p>
          {error && <p className="error-text">{error}</p>}
          <button className="btn btn-primary btn-block" onClick={handleBook} disabled={selected.size === 0 || submitting}>
            {submitting ? 'Booking\u2026' : selected.size ? `Hold ${selected.size} seat${selected.size === 1 ? '' : 's'}` : 'Select seats'}
          </button>
          <button className="btn btn-tertiary btn-block" onClick={() => navigate(-1)}>Back</button>
        </aside>
      </div>
    </div>
  );
}
