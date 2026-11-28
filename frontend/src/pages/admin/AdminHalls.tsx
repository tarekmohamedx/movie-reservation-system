import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { listCinemas, listHalls, createHall, deleteHall } from '../../api/admin';

export function AdminHalls() {
  const [params] = useSearchParams();
  const cinemaId = params.get('cinema') ?? '';
  const [cinemas, setCinemas] = useState<{ id: string; name: string }[]>([]);
  const [halls, setHalls] = useState<{ id: string; name: string; rowSizes: string; seatCount: number }[]>([]);
  const [selectedCinema, setSelectedCinema] = useState(cinemaId);
  const [name, setName] = useState('');
  const [rowSizes, setRowSizes] = useState('8,10,8');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    listCinemas().then((cs) => setCinemas(cs.map((c) => ({ id: c.id, name: c.name })))).catch(() => {});
  }, []);

  const loadHalls = () => {
    if (!selectedCinema) { setHalls([]); setLoading(false); return; }
    setLoading(true);
    listHalls(selectedCinema).then(setHalls).catch((e) => setError(e?.response?.data?.error ?? 'Failed')).finally(() => setLoading(false));
  };
  useEffect(loadHalls, [selectedCinema]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedCinema) return;
    setError(null);
    const sizes = rowSizes.split(',').map((s) => parseInt(s.trim(), 10)).filter((n) => !isNaN(n));
    try { await createHall(selectedCinema, name, sizes); setName(''); loadHalls(); }
    catch (err: unknown) { setError((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Create failed.'); }
  };

  const handleDelete = async (id: string) => {
    if (!confirm('Delete this hall?')) return;
    try { await deleteHall(id); loadHalls(); }
    catch (err: unknown) { alert((err as { response?: { data?: { error?: string } } })?.response?.data?.error ?? 'Delete failed.'); }
  };

  return (
    <div className="page">
      <h1>Halls</h1>
      <div className="field" style={{ maxWidth: 320, marginBottom: 'var(--space-lg)' }}>
        <label>Cinema</label>
        <select className="input" value={selectedCinema} onChange={(e) => setSelectedCinema(e.target.value)}>
          <option value="">Select a cinema…</option>
          {cinemas.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </select>
      </div>
      {selectedCinema && (
        <>
          <form className="admin-form" onSubmit={handleCreate}>
            <div className="field"><label>Name</label><input className="input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
            <div className="field"><label>Row sizes (comma)</label><input className="input" value={rowSizes} onChange={(e) => setRowSizes(e.target.value)} placeholder="8,10,8" /></div>
            <button className="btn btn-primary" type="submit">Add hall</button>
          </form>
          {error && <p className="error-text">{error}</p>}
        </>
      )}
      {loading ? <div className="loading">Loading…</div> : selectedCinema && (
        <table className="admin-table">
          <thead><tr><th>Name</th><th>Row sizes</th><th>Seats</th><th></th></tr></thead>
          <tbody>
            {halls.map((h) => (
              <tr key={h.id}>
                <td>{h.name}</td>
                <td>{h.rowSizes}</td>
                <td>{h.seatCount}</td>
                <td><button className="btn btn-secondary btn-sm" onClick={() => handleDelete(h.id)}>Delete</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}