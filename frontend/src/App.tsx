import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { Layout } from './components/Layout';
import { ProtectedRoute } from './auth/ProtectedRoute';
// HomePage replaced by MoviesPage as the landing route.
import { LoginPage } from './pages/LoginPage';
import { SignupPage } from './pages/SignupPage';
import { MoviesPage } from './pages/MoviesPage';
import { SeatSelectionPage } from './pages/SeatSelectionPage';
import { MyReservationsPage } from './pages/MyReservationsPage';

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<Layout />}>
          <Route path="/" element={<MoviesPage />} />
          <Route path="/movies" element={<MoviesPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/signup" element={<SignupPage />} />
          <Route path="/seats/:showtimeId" element={<SeatSelectionPage />} />
          <Route
            path="/reservations"
            element={
              <ProtectedRoute>
                <MyReservationsPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/admin/*"
            element={
              <ProtectedRoute adminOnly>
                <div className="page"><h1>Admin</h1><p>Coming in Sprint 11.</p></div>
              </ProtectedRoute>
            }
          />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}