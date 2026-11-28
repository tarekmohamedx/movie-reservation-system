import { useEffect, useState } from 'react';
import { listMovies, type Movie } from '../../api/movies';
import { listCinemas, createMovie, deleteMovie, searchTmdb } from '../../api/admin';
import { PageHeader, FormCard, EmptyState } from '../../components/ui';

export function AdminMovies() {
  const [movies, setMovies] = useState<Movie[]>([]);
  const [cinemas, setCinemas] = useState<{ id: string; name: string }[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [title, setTitle] = useState('');
  const [duration, setDuration] = useState('');
  const [description, setDescription] = useState('');
  const [posterUrl, setPosterUrl] = useState('');
  const [cinemaId, setCinemaId] = useState('');
  const [availFrom, setAvailFrom] = useState('');
  const [availUntil, setAvailUntil] = useState('');
  const [tmdbQuery, setTmdbQuery] = useState('');
  const [tmdbResults, setTmdbResults] = useState<{ tmdbId: number; title: string; runtimeMinutes: number | null; posterUrl: string }[]>([]);

  const load = () => {
    setLoading(true);
    Promise.all([listMovies(), listCinemas()])
      .then(([m, c]) => { setMovies(m); setCinemas(c.map((x) => ({ id: x.id, name: x.name }))); if (!cinemaId && c.length) setCinemaId(c[0].id); })
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed'))
      .finally(() => setLoading(false));
  };
  useEffect(load, []);

  const handleTmdbSearch = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!tmdbQuery.trim()) return;
    try {
      const r = await searchTmdb(tmdbQuery.trim());
      setTmdbResults(r.map((x) => ({ tmdbId: x.tmdbId, title: x.title, runtimeMinutes: x.runtimeMinutes, posterUrl: x.posterUrl })));
    } catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Search failed.'); }
  };

  const applyTmdb = (r: { tmdbId: number; title: string; runtimeMinutes: number | null; posterUrl: string }) => {
    setTitle(r.title);
    if (r.runtimeMinutes) setDuration(String(r.runtimeMinutes));
    setPosterUrl(r.posterUrl);
    setTmdbResults([]);
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await createMovie({
        title, description, posterUrl, durationMinutes: parseInt(duration, 10),
        availability: [{ cinemaId, availableFrom: new Date(availFrom).toISOString(), availableUntil: new Date(availUntil).toISOString() }],
      });
      setTitle(''); setDescription(''); setPosterUrl(''); setDuration(''); setAvailFrom(''); setAvailUntil('');
      load();
    } catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Create failed.'); }
  };

  const handleDelete = async (id: string) => {
    if (!confirm('Delete this movie?')) return;
    try { await deleteMovie(id); load(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Delete failed.'); }
  };

  return (
    <div className="page">
      <PageHeader eyebrow="Catalogue" title="Movies" subtitle="Add movies manually or pull details from TMDB." />

      <FormCard title="Find via TMDB">
        <form className="form-grid" onSubmit={handleTmdbSearch}>
          <div className="field"><label htmlFor="tmdb-q">Search</label><input id="tmdb-q" className="input" value={tmdbQuery} onChange={(e) => setTmdbQuery(e.target.value)} placeholder="e.g. Fight Club" /></div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-secondary" type="submit">Search TMDB</button></div>
        </form>
        {tmdbResults.length > 0 && (
          <div className="admin-actions" style={{ marginTop: 'var(--space-md)' }}>
            {tmdbResults.map((r) => (
              <button key={r.tmdbId} className="btn btn-tertiary btn-sm" onClick={() => applyTmdb(r)}>{r.title}</button>
            ))}
          </div>
        )}
      </FormCard>

      <FormCard title="Add a movie">
        <form className="form-grid" onSubmit={handleCreate}>
          <div className="field"><label htmlFor="movie-title">Title</label><input id="movie-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)} required /></div>
          <div className="field"><label htmlFor="movie-duration">Duration (min)</label><input id="movie-duration" className="input" type="number" value={duration} onChange={(e) => setDuration(e.target.value)} required /></div>
          <div className="field"><label htmlFor="movie-poster">Poster URL</label><input id="movie-poster" className="input" value={posterUrl} onChange={(e) => setPosterUrl(e.target.value)} /></div>
          <div className="field"><label htmlFor="movie-cinema">Cinema</label>
            <select id="movie-cinema" className="input" value={cinemaId} onChange={(e) => setCinemaId(e.target.value)} required>
              {cinemas.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </div>
          <div className="field"><label htmlFor="movie-from">Available from</label><input id="movie-from" className="input" type="datetime-local" value={availFrom} onChange={(e) => setAvailFrom(e.target.value)} required /></div>
          <div className="field"><label htmlFor="movie-until">Available until</label><input id="movie-until" className="input" type="datetime-local" value={availUntil} onChange={(e) => setAvailUntil(e.target.value)} required /></div>
          <div className="field" style={{ gridColumn: '1 / -1' }}><label htmlFor="movie-desc">Description</label><textarea id="movie-desc" className="input" value={description} onChange={(e) => setDescription(e.target.value)} /></div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-primary" type="submit">Create movie</button></div>
        </form>
      </FormCard>

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : movies.length === 0 ? (
        <EmptyState title="No movies yet" description="Add a movie above." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>Title</th><th>Duration</th><th>Genres</th><th></th></tr></thead>
            <tbody>
              {movies.map((m) => (
                <tr key={m.id}>
                  <td>{m.title}</td>
                  <td>{m.durationMinutes} min</td>
                  <td>{m.genres.join(', ') || '—'}</td>
                  <td><button className="btn btn-tertiary btn-sm" onClick={() => handleDelete(m.id)}>Delete</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
