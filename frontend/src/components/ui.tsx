import { useEffect, useState, type ReactNode } from 'react';

/** Consistent page intro: eyebrow + 40px heading + 18px subtitle + optional actions. */
export function PageHeader({ eyebrow, title, subtitle, actions }: {
  eyebrow?: string;
  title: string;
  subtitle?: string;
  actions?: ReactNode;
}) {
  return (
    <header className="page-header">
      <div>
        {eyebrow && <p className="eyebrow">{eyebrow}</p>}
        <h1 className="page-title">{title}</h1>
        {subtitle && <p className="page-subtitle">{subtitle}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </header>
  );
}

/** Section divider with a 24px heading and an optional right-side action. */
export function SectionHeader({ title, hint, action }: {
  title: string;
  hint?: string;
  action?: ReactNode;
}) {
  return (
    <div className="section-header">
      <h2>{title}</h2>
      {hint && <span className="section-hint">{hint}</span>}
      {action}
    </div>
  );
}

/** A labelled metric tile used on dashboards and selection pages. */
export function StatCard({ label, value, hint }: {
  label: string;
  value: ReactNode;
  hint?: string;
}) {
  return (
    <div className="stat-card">
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {hint && <div className="stat-hint">{hint}</div>}
    </div>
  );
}

/** Card wrapper for create/edit forms, keeping the 16px white-card chrome. */
export function FormCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="card-panel">
      <h2>{title}</h2>
      {children}
    </section>
  );
}

/** Consistent empty state with optional call to action. */
export function EmptyState({ title, description, action }: {
  title: string;
  description?: string;
  action?: ReactNode;
}) {
  return (
    <div className="empty">
      <h2>{title}</h2>
      {description && <p>{description}</p>}
      {action}
    </div>
  );
}

/** Reservation / payment status → documented badge tokens only. */
export function StatusBadge({ label, tone }: { label: string; tone: 'success' | 'info' | 'neutral' | 'identity' }) {
  const cls = tone === 'success' ? 'badge-success'
    : tone === 'info' ? 'badge-beta'
    : tone === 'identity' ? 'badge-new'
    : 'badge-neutral';
  return <span className={`badge ${cls}`}>{label}</span>;
}

/** Maps the C30 reservation status integers to label + badge tone. */
export function reservationTone(status: number): 'success' | 'info' | 'neutral' {
  if (status === 1) return 'success';
  if (status === 0) return 'info';
  return 'neutral';
}


/** Live mm:ss countdown to an ISO expiry time (used for the 10-minute seat hold). */
export function HoldCountdown({ expiresAt, onExpire }: { expiresAt: string; onExpire?: () => void }) {
  const target = new Date(/(?:Z|[+-]\d{2}:\d{2})$/.test(expiresAt) ? expiresAt : expiresAt + 'Z').getTime();
  const [left, setLeft] = useState(() => Math.max(0, target - Date.now()));
  useEffect(() => {
    const t = setInterval(() => {
      const l = Math.max(0, target - Date.now());
      setLeft(l);
      if (l === 0) { clearInterval(t); onExpire?.(); }
    }, 1000);
    return () => clearInterval(t);
  }, [target, onExpire]);
  const total = Math.ceil(left / 1000);
  const mm = String(Math.floor(total / 60)).padStart(2, '0');
  const ss = String(total % 60).padStart(2, '0');
  const pct = Math.min(100, (left / (10 * 60 * 1000)) * 100);
  return (
    <div className={`hold-countdown${total <= 120 ? ' urgent' : ''}`} role="timer" aria-label="Time left to pay">
      <div className="hold-time"><span className="hold-label">Seats held for</span><strong>{mm}:{ss}</strong></div>
      <div className="hold-bar"><div className="hold-bar-fill" style={{ width: `${pct}%` }} /></div>
    </div>
  );
}
