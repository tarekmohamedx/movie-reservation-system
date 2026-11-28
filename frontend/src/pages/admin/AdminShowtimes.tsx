import { useEffect, useState } from 'react';
import { listMovies } from '../../api/movies';
import { listCinemas, listHalls, createShowtime, cancelShowtime, deleteShowtime, listShowtimes, type Showtime } from '../../api/admin';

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
      <h1>Showtimes</h1>
      <form className="admin-form" onSubmit={handleCreate}>
        <div className="field"><label>Movie</label>
          <select className="input" value={movieId} onChange={(e) => setMovieId(e.target.value)} required>
            <option value="">Select…</option>
            {movies.map((m) => <option key={m.id} value={m.id}>{m.title}</option>)}
          </select>
        </div>
        <div className="field"><label>Cinema</label>
          <select className="input" value={selectedCinema} onChange={(e) => setSelectedCinema(e.target.value)}>
            {cinemas.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>
        <div className="field"><label>Hall</label>
          <select className="input" value={hallId} onChange={(e) => setHallId(e.target.value)} required>
            <option value="">Select…</option>
            {halls.map((h) => <option key={h.id} value={h.id}>{h.name}</option>)}
          </select>
        </div>
        <div className="field"><label>Start time</label><input className="input" type="datetime-local" value={startTime} onChange={(e) => setStartTime(e.target.value)} required /></div>
        <div className="field"><label>Price</label><input className="input" type="number" value={price} onChange={(e) => setPrice(e.target.value)} required /></div>
        <div className="field"><label>Currency</label><input className="input" value={currency} onChange={(e) => setCurrency(e.target.value)} /></div>
        <button className="btn btn-primary" type="submit">Create showtime</button>
      </form>
      {error && <p className="error-text">{error}</p>}

      <div className="date-row">
        <label>Filter by date</label>
        <input type="date" value={dateFilter} onChange={(e) => setDateFilter(e.target.value)} />
        {dateFilter && <button className="btn btn-tertiary btn-sm" onClick={() => setDateFilter('')}>Clear</button>}
      </div>

      {loading ? <div className="loading">Loading…</div> : (
        <table className="admin-table">
          <thead><tr><th>Movie</th><th>Cinema / Hall</th><th>Start</th><th>Price</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {showtimes.map((s) => (
              <tr key={s.id}>
                <td>{s.movieTitle}</td>
                <td>{s.cinemaName} · {s.hallName}</td>
                <td>{new Date(s.startTime).toLocaleString()}</td>
                <td>{s.price} {s.currency}</td>
                <td>{s.isCancelled ? <span className="badge" style={{ background: 'var(--color-error)', color: '#fff' }}>Cancelled</span> : 'Active'}</td>
                <td className="admin-actions">
                  {!s.isCancelled && <button className="btn btn-secondary btn-sm" onClick={() => handleCancel(s.id)}>Cancel</button>}
                  <button className="btn btn-secondary btn-sm" onClick={() => handleDelete(s.id)}>Delete</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}