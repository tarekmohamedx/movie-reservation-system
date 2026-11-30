import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { listMovies, type Movie } from '../api/movies';
import { EmptyState } from '../components/ui';

function todayStr() {
  // Demo cinemas are in Egypt. Match their calendar day, not the UTC day.
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit', day: '2-digit',
  }).formatToParts(new Date());
  const part = (type: string) => parts.find((p) => p.type === type)!.value;
  return `${part('year')}-${part('month')}-${part('day')}`;
}

export function MoviesPage() {
  const navigate = useNavigate();
  const [date, setDate] = useState(todayStr());
  const [movies, setMovies] = useState<Movie[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    setLoading(true);
    setError(null);
    listMovies(date)
      .then(setMovies)
      .catch((e) => setError(e?.response?.data?.error ?? 'Failed to load movies.'))
      .finally(() => setLoading(false));
  }, [date]);

  return (
    <div className="page">
      <section className="hero-band">
        <p className="eyebrow">Now showing</p>
        <h1 className="display">Find your next film.</h1>
        <p className="subtitle">Browse showtimes, pick your seats, and book in a few clicks.</p>
      </section>

      <div className="toolbar">
        <div className="field">
          <label htmlFor="date">Showtime date (Cairo)</label>
          <input id="date" type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </div>
        <button className="btn btn-tertiary btn-sm" type="button" onClick={() => setDate(todayStr())}>Today</button>
      </div>

      {loading && <div className="loading">Loading movies…</div>}
      {error && <p className="error-text">{error}</p>}

      {!loading && !error && movies.length > 0 && (
        <div className="movie-grid">
          {movies.map((m) => (
            <article key={m.id} className="movie-card">
              {m.posterUrl ? (
                <img className="poster" src={m.posterUrl} alt={m.title} loading="lazy" />
              ) : (
                <div className="poster-placeholder">No poster</div>
              )}
              <div className="body">
                <h2 className="title">{m.title}</h2>
                <div className="meta">{m.durationMinutes} min{m.genres.length ? ` · ${m.genres.join(', ')}` : ''}</div>
                <div className="genres">
                  {m.genres.map((g) => (
                    <span key={g} className="genre-chip">{g}</span>
                  ))}
                </div>
                {m.showtimes && m.showtimes.length > 0 && (
                  <div className="showtime-list">
                    {m.showtimes.map((s) => (
                      <button
                        key={s.id}
                        className={`showtime-chip${s.isCancelled ? ' cancelled' : ''}`}
                        disabled={s.isCancelled}
                        onClick={() => navigate(`/seats/${s.id}`, { state: { price: s.price, currency: s.currency } })}
                        title={`${s.cinemaName} · ${s.hallName}`}
                      >
                        {new Date(s.startTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                        <span className="chip-meta">{s.hallName} · {s.price} {s.currency}</span>
                      </button>
                    ))}
                  </div>
                )}
              </div>
            </article>
          ))}
        </div>
      )}

      {!loading && !error && movies.length === 0 && (
        <EmptyState title="No movies with showtimes on this date" description="Try another date above." />
      )}
    </div>
  );
}
