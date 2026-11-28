import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

const nav = [
  { to: '/admin', label: 'Dashboard', end: true },
  { to: '/admin/genres', label: 'Genres' },
  { to: '/admin/cinemas', label: 'Cinemas' },
  { to: '/admin/halls', label: 'Halls' },
  { to: '/admin/movies', label: 'Movies' },
  { to: '/admin/showtimes', label: 'Showtimes' },
  { to: '/admin/reservations', label: 'Reservations' },
  { to: '/admin/payments', label: 'Payments' },
  { to: '/admin/reports', label: 'Reports' },
];

export function AdminLayout() {
  const { user, logout } = useAuth();
  return (
    <div className="admin-shell">
      <aside className="admin-sidebar">
        <div className="admin-brand">Admin<span className="brand-dot">.</span></div>
        <nav className="admin-nav" aria-label="Admin navigation">
          {nav.map((n) => (
            <NavLink
              key={n.to}
              to={n.to}
              end={n.end}
              className={({ isActive }) => `admin-nav-item${isActive ? ' active' : ''}`}
            >
              {n.label}
            </NavLink>
          ))}
        </nav>
        <div className="admin-sidebar-footer">
          <span className="muted">{user?.username}</span>
          <button className="btn btn-tertiary btn-sm" type="button" onClick={logout}>Logout</button>
        </div>
      </aside>
      <main className="admin-main">
        <Outlet />
      </main>
    </div>
  );
}
