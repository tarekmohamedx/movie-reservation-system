import { useEffect, useState } from 'react';
import { listGenres, createGenre, deleteGenre, type Genre } from '../../api/admin';

export function AdminGenres() {
  const [genres, setGenres] = useState<Genre[]>([]);
  const [name, setName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const load = () => {
    setLoading(true);
    listGenres().then(setGenres).catch((e) => setError(e?.response?.data?.error ?? 'Failed')).finally(() => setLoading(false));
  };
  useEffect(load, []);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await createGenre(name);
      setName('');
      load();
    } catch (err: unknown) {
      setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Create failed.');
    }
  };

  const handleDelete = async (id: string) => {
    if (!confirm('Delete this genre?')) return;
    try { await deleteGenre(id); load(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Delete failed.'); }
  };

  return (
    <div className="page">
      <h1>Genres</h1>
      <form className="admin-form" onSubmit={handleCreate}>
        <div className="field">
          <label>Name</label>
          <input className="input" value={name} onChange={(e) => setName(e.target.value)} required />
        </div>
        <button className="btn btn-primary" type="submit">Add genre</button>
      </form>
      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : (
        <table className="admin-table">
          <thead><tr><th>Name</th><th>Movies</th><th></th></tr></thead>
          <tbody>
            {genres.map((g) => (
              <tr key={g.id}>
                <td>{g.name}</td>
                <td>{g.movieCount}</td>
                <td><button className="btn btn-secondary btn-sm" onClick={() => handleDelete(g.id)}>Delete</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}