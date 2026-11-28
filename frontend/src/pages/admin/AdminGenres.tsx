import { useEffect, useState } from 'react';
import { listGenres, createGenre, deleteGenre, type Genre } from '../../api/admin';
import { PageHeader, FormCard, EmptyState } from '../../components/ui';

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
      <PageHeader eyebrow="Catalogue" title="Genres" subtitle="Add or remove genres used to categorize movies." />

      <FormCard title="Add a genre">
        <form className="form-grid" onSubmit={handleCreate}>
          <div className="field">
            <label htmlFor="genre-name">Name</label>
            <input id="genre-name" className="input" value={name} onChange={(e) => setName(e.target.value)} required />
          </div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-primary" type="submit">Add genre</button></div>
        </form>
      </FormCard>

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : genres.length === 0 ? (
        <EmptyState title="No genres yet" description="Add your first genre above." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>Name</th><th>Movies</th><th></th></tr></thead>
            <tbody>
              {genres.map((g) => (
                <tr key={g.id}>
                  <td>{g.name}</td>
                  <td>{g.movieCount}</td>
                  <td className="admin-actions"><button className="btn btn-tertiary btn-sm" onClick={() => handleDelete(g.id)}>Delete</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
