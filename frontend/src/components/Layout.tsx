import { Link, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

export function Layout() {
  const { user, isAuthenticated, isAdmin, logout } = useAuth();

  return (
    <div className="app">
      <header className="app-header">
        <Link to="/" className="brand">Movie Reservation</Link>
        <nav>
          <Link to="/">Home</Link>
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
    </div>
  );
}