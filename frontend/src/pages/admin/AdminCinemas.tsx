import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { listCinemas, createCinema, deleteCinema, type Cinema } from '../../api/admin';
import { PageHeader, FormCard, EmptyState } from '../../components/ui';

export function AdminCinemas() {
  const [cinemas, setCinemas] = useState<Cinema[]>([]);
  const [name, setName] = useState('');
  const [address, setAddress] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const load = () => {
    setLoading(true);
    listCinemas().then(setCinemas).catch((e) => setError(e?.response?.data?.error ?? 'Failed')).finally(() => setLoading(false));
  };
  useEffect(load, []);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try { await createCinema(name, address); setName(''); setAddress(''); load(); }
    catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Create failed.'); }
  };

  const handleDelete = async (id: string) => {
    if (!confirm('Delete this cinema?')) return;
    try { await deleteCinema(id); load(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Delete failed.'); }
  };

  return (
    <div className="page">
      <PageHeader eyebrow="Locations" title="Cinemas" subtitle="Each cinema has its own halls and showtimes." />

      <FormCard title="Add a cinema">
        <form className="form-grid" onSubmit={handleCreate}>
          <div className="field"><label htmlFor="cinema-name">Name</label><input id="cinema-name" className="input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
          <div className="field"><label htmlFor="cinema-address">Address</label><input id="cinema-address" className="input" value={address} onChange={(e) => setAddress(e.target.value)} /></div>
          <div style={{ alignSelf: 'end' }}><button className="btn btn-primary" type="submit">Add cinema</button></div>
        </form>
      </FormCard>

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : cinemas.length === 0 ? (
        <EmptyState title="No cinemas yet" description="Add a location to begin." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>Name</th><th>Address</th><th>Halls</th><th></th></tr></thead>
            <tbody>
              {cinemas.map((c) => (
                <tr key={c.id}>
                  <td>{c.name}</td>
                  <td>{c.address}</td>
                  <td>{c.hallCount}</td>
                  <td className="admin-actions">
                    <Link to={`/admin/halls?cinema=${c.id}`} className="btn btn-tertiary btn-sm">Halls</Link>
                    <button className="btn btn-tertiary btn-sm" onClick={() => handleDelete(c.id)}>Delete</button>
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
