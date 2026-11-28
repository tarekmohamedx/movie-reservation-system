import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { listCinemas, listHalls, createHall, deleteHall } from '../../api/admin';
import { PageHeader, FormCard, EmptyState } from '../../components/ui';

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
      <PageHeader eyebrow="Locations" title="Halls" subtitle="Seats are generated from the row sizes you provide." />

      <div className="toolbar">
        <div className="field">
          <label htmlFor="hall-cinema">Cinema</label>
          <select id="hall-cinema" className="input" style={{ minWidth: 260 }} value={selectedCinema} onChange={(e) => setSelectedCinema(e.target.value)}>
            <option value="">Select a cinema…</option>
            {cinemas.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>
      </div>

      {selectedCinema && (
        <FormCard title="Add a hall">
          <form className="form-grid" onSubmit={handleCreate}>
            <div className="field"><label htmlFor="hall-name">Name</label><input id="hall-name" className="input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
            <div className="field"><label htmlFor="hall-rows">Row sizes (comma separated)</label><input id="hall-rows" className="input" value={rowSizes} onChange={(e) => setRowSizes(e.target.value)} placeholder="8,10,8" /></div>
            <div style={{ alignSelf: 'end' }}><button className="btn btn-primary" type="submit">Add hall</button></div>
          </form>
        </FormCard>
      )}

      {error && <p className="error-text">{error}</p>}
      {loading ? <div className="loading">Loading…</div> : !selectedCinema ? (
        <EmptyState title="Select a cinema" description="Choose a cinema above to see its halls." />
      ) : halls.length === 0 ? (
        <EmptyState title="No halls yet" description="Add a hall for this cinema." />
      ) : (
        <div className="table-scroll">
          <table className="data-table">
            <thead><tr><th>Name</th><th>Row sizes</th><th>Seats</th><th></th></tr></thead>
            <tbody>
              {halls.map((h) => (
                <tr key={h.id}>
                  <td>{h.name}</td>
                  <td>{h.rowSizes}</td>
                  <td>{h.seatCount}</td>
                  <td><button className="btn btn-tertiary btn-sm" onClick={() => handleDelete(h.id)}>Delete</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
