import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { Layout } from './components/Layout';
import { AdminLayout } from './components/AdminLayout';
import { ProtectedRoute } from './auth/ProtectedRoute';
import { LoginPage } from './pages/LoginPage';
import { SignupPage } from './pages/SignupPage';
import { MoviesPage } from './pages/MoviesPage';
import { SeatSelectionPage } from './pages/SeatSelectionPage';
import { MyReservationsPage } from './pages/MyReservationsPage';
import { AdminDashboard } from './pages/admin/AdminDashboard';
import { AdminGenres } from './pages/admin/AdminGenres';
import { AdminCinemas } from './pages/admin/AdminCinemas';
import { AdminHalls } from './pages/admin/AdminHalls';
import { AdminMovies } from './pages/admin/AdminMovies';
import { AdminShowtimes } from './pages/admin/AdminShowtimes';
import { AdminReservations } from './pages/admin/AdminReservations';
import { AdminPayments } from './pages/admin/AdminPayments';
import { AdminSeatMap } from './pages/admin/AdminSeatMap';
import { AdminReports } from './pages/admin/AdminReports';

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
                <AdminLayout />
              </ProtectedRoute>
            }
          >
            <Route index element={<AdminDashboard />} />
            <Route path="genres" element={<AdminGenres />} />
            <Route path="cinemas" element={<AdminCinemas />} />
            <Route path="halls" element={<AdminHalls />} />
            <Route path="movies" element={<AdminMovies />} />
            <Route path="showtimes" element={<AdminShowtimes />} />
            <Route path="reservations" element={<AdminReservations />} />
            <Route path="payments" element={<AdminPayments />} />
            <Route path="showtimes/:showtimeId/seat-map" element={<AdminSeatMap />} />
            <Route path="reports" element={<AdminReports />} />
          </Route>
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}