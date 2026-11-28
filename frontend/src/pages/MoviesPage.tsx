import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { listMovies, type Movie } from '../api/movies';

function todayStr() {
  const d = new Date();
  return d.toISOString().slice(0, 10);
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
      <h1>Movies</h1>
      <div className="date-row">
        <label htmlFor="date">Date</label>
        <input id="date" type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </div>

      {loading && <div className="loading">Loading…</div>}
      {error && <p className="error-text">{error}</p>}

      {!loading && !error && movies.length === 0 && (
        <div className="empty">
          <h2>No movies with showtimes on this date</h2>
          <p>Try another date.</p>
        </div>
      )}

      <div className="movie-grid">
        {movies.map((m) => (
          <article key={m.id} className="movie-card">
            {m.posterUrl ? (
              <img className="poster" src={m.posterUrl} alt={m.title} />
            ) : (
              <div className="poster-placeholder">No poster</div>
            )}
            <div className="body">
              <h3 className="title">{m.title}</h3>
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
                      <span className="muted" style={{ marginLeft: 6, fontSize: 11 }}>
                        {s.hallName} · {s.price} {s.currency}
                      </span>
                    </button>
                  ))}
                </div>
              )}
            </div>
          </article>
        ))}
      </div>
    </div>
  );
}