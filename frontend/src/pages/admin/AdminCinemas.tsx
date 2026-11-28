import { useEffect, useState } from 'react';
import { listCinemas, createCinema, deleteCinema, type Cinema } from '../../api/admin';
import { Link } from 'react-router-dom';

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
      <h1>Cinemas</h1>
      <form className="admin-form" onSubmit={handleCreate}>
        <div className="field"><label>Name</label><input className="input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
        <div className="field"><label>Address</label><input className="input" value={address} onChange={(e) => setAddress(e.target.value)} /></div>
        <button className="btn btn-primary" type="submit">Add cinema</button>
      </form>
      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : (
        <table className="admin-table">
          <thead><tr><th>Name</th><th>Address</th><th>Halls</th><th></th></tr></thead>
          <tbody>
            {cinemas.map((c) => (
              <tr key={c.id}>
                <td>{c.name}</td>
                <td>{c.address}</td>
                <td>{c.hallCount}</td>
                <td className="admin-actions">
                  <Link to={`/admin/halls?cinema=${c.id}`} className="btn btn-tertiary btn-sm">Halls</Link>
                  <button className="btn btn-secondary btn-sm" onClick={() => handleDelete(c.id)}>Delete</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}