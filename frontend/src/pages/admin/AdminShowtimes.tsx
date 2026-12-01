import { cinemaDateTime } from '../../time';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { listMovies } from '../../api/movies';
import { listCinemas, listHalls, createShowtime, cancelShowtime, deleteShowtime, listShowtimes, type Showtime } from '../../api/admin';
import { PageHeader, FormCard, EmptyState, StatusBadge } from '../../components/ui';

export function AdminShowtimes() {
  const [movies, setMovies] = useState<{ id: string; title: string }[]>([]);
  const [cinemas, setCinemas] = useState<{ id: string; name: string }[]>([]);
  const [halls, setHalls] = useState<{ id: string; name: string }[]>([]);
  const [selectedCinema, setSelectedCinema] = useState('');
  const [movieId, setMovieId] = useState('');
  const [hallId, setHallId] = useState('');
  const [startTime, setStartTime] = useState('');
  const [price, setPrice] = useState('100');
  const [currency, setCurrency] = useState('EGP');
  const [dateFilter, setDateFilter] = useState('');
  const [showtimes, setShowtimes] = useState<Showtime[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    Promise.all([listMovies(), listCinemas()]).then(([m, c]) => {
      setMovies(m.map((x) => ({ id: x.id, title: x.title })));
      setCinemas(c.map((x) => ({ id: x.id, name: x.name })));
      if (c.length) setSelectedCinema(c[0].id);
    }).catch(() => {});
  }, []);

  useEffect(() => {
    if (!selectedCinema) { setHalls([]); return; }
    listHalls(selectedCinema).then((h) => { setHalls(h.map((x) => ({ id: x.id, name: x.name }))); if (h.length) setHallId(h[0].id); }).catch(() => {});
  }, [selectedCinema]);

  const loadShowtimes = () => {
    setLoading(true);
    listShowtimes(undefined, undefined, dateFilter || undefined)
      .then(setShowtimes)
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed'))
      .finally(() => setLoading(false));
  };
  useEffect(loadShowtimes, [dateFilter]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await createShowtime({ movieId, hallId, startTime: new Date(startTime).toISOString(), price: parseFloat(price), currency });
      setStartTime('');
      loadShowtimes();
    } catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Create failed.'); }
  };

  const handleCancel = async (id: string) => {
    if (!confirm('Cancel this showtime?')) return;
    try { await cancelShowtime(id); loadShowtimes(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Cancel failed.'); }
  };

  const handleDelete = async (id: string) => {
    if (!confirm('Delete this showtime?')) return;
    try { await deleteShowtime(id); loadShowtimes(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Delete failed.'); }
  };

  return (
    <div className="page">
      <PageHeader eyebrow="Schedule" title="Showtimes" subtitle="Schedule screenings, cancel them, or inspect the seat map." />

      <FormCard title="Add a showtime">
        <form className="form-grid" onSubmit={handleCreate}>
          <div className="field"><label htmlFor="st-movie">Movie</label>
            <select id="st-movie" className="input" value={movieId} onChange={(e) => setMovieId(e.target.value)} required>
              <option value="">Select…</option>
              {movies.map((m) => <option key={m.id} value={m.id}>{m.title}</option>)}
            </select>
          </div>
          <div className="field"><label htmlFor="st-cinema">Cinema</label>
            <select id="st-cinema" className="input" value={selectedCinema} onChange={(e) => setSelectedCinema(e.target.value)}>
              {cinemas.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </div>
          <div className="field"><label htmlFor="st-hall">Hall</label>
            <select id="st-hall" className="input" value={hallId} onChange={(e) => setHallId(e.target.value)} required>
              <option value="">Select…</option>
              {halls.map((h) => <option key={h.id} value={h.id}>{h.name}</option>)}
            </select>
          </div>
          <div className="field"><label htmlFor="st-start">Start time</label><input id="st-start" className="input" type="datetime-local" value={startTime} onChange={(e) => setStartTime(e.target.value)} required /></div>
          <div className="field"><label htmlFor="st-price">Price</label><input id="st-price" className="input" type="number" step="0.01" value={price} onChange={(e) => setPrice(e.target.value)} required /></div>
          <div className="field"><label htmlFor="st-currency">Currency</label><input id="st-currency" className="input" value={currency} onChange={(e) => setCurrency(e.target.value)} required /></div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-primary" type="submit">Create showtime</button></div>
        </form>
      </FormCard>

      {error && <p className="error-text">{error}</p>}

      <div className="toolbar">
        <div className="field">
          <label htmlFor="st-date">Filter by date</label>
          <input id="st-date" type="date" value={dateFilter} onChange={(e) => setDateFilter(e.target.value)} />
        </div>
        {dateFilter && <button className="btn btn-tertiary btn-sm" onClick={() => setDateFilter('')}>Clear</button>}
      </div>

      {loading ? <div className="loading">Loading…</div> : showtimes.length === 0 ? (
        <EmptyState title="No showtimes" description="Create a showtime or clear the date filter." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Price</th><th>Status</th><th></th></tr></thead>
            <tbody>
              {showtimes.map((s) => (
                <tr key={s.id}>
                  <td>{s.movieTitle}</td>
                  <td>{s.cinemaName} · {s.hallName}</td>
                  <td>{cinemaDateTime(s.startTime)}</td>
                  <td>{s.price} {s.currency}</td>
                  <td>{s.isCancelled ? <StatusBadge label="Cancelled" tone="neutral" /> : <StatusBadge label="Active" tone="success" />}</td>
                  <td className="admin-actions">
                    <Link to={`/admin/showtimes/${s.id}/seat-map`} className="btn btn-tertiary btn-sm">Seat map</Link>
                    {!s.isCancelled && <button className="btn btn-tertiary btn-sm" onClick={() => handleCancel(s.id)}>Cancel</button>}
                    <button className="btn btn-tertiary btn-sm" onClick={() => handleDelete(s.id)}>Delete</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
