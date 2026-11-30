import { Link, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

export function Layout() {
  const { user, isAuthenticated, isAdmin, logout } = useAuth();

  return (
    <div className="app">
      {import.meta.env.VITE_DEMO_MODE === 'true' && (
        <div className="demo-banner" role="note">
          {import.meta.env.VITE_PAYMENT_PROVIDER === 'stripe'
            ? 'Demo site: payments run in Stripe test mode (no real money; use test card 4242 4242 4242 4242). Data may be reset at any time.'
            : 'Demo site: payments are simulated (no real money). Data may be reset at any time.'}
        </div>
      )}
      <header className="app-header">
        <Link to="/" className="brand"><span className="brand-mark">▶</span> Movie Reservation<span className="brand-dot">.</span></Link>
        <nav>
          <Link to="/">Movies</Link>
          {isAuthenticated && <Link to="/reservations">My Reservations</Link>}
          {isAdmin && <Link to="/admin">Admin</Link>}
          {!isAuthenticated && <Link to="/login">Login</Link>}
          {!isAuthenticated && <Link to="/signup">Sign up</Link>}
          {isAuthenticated && (
            <button type="button" onClick={logout} className="link-button">
              Logout ({user?.username})
            </button>
          )}
        </nav>
      </header>
      <main className="app-main">
        <Outlet />
      </main>
      <footer className="app-footer">
        <div className="footer-inner">
          <span className="footer-brand">Movie Reservation<span className="brand-dot">.</span></span>
          <span className="footer-note">Browse · Reserve · Enjoy</span>
        </div>
      </footer>
    </div>
  );
}
