import { useAuth } from '../auth/AuthContext';

export function HomePage() {
  const { user, isAuthenticated } = useAuth();

  return (
    <div className="page">
      <h1>Welcome to Movie Reservation</h1>
      {isAuthenticated ? (
        <p>Signed in as <strong>{user?.username}</strong> ({user?.role}).</p>
      ) : (
        <p>Browse movies and book seats. <a href="/login">Log in</a> or <a href="/signup">sign up</a> to get started.</p>
      )}
      <p className="muted">Sprint 9 shell — movie browsing and booking arrive in Sprint 10.</p>
    </div>
  );
}