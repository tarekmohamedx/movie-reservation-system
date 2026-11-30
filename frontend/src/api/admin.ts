import api from './client';

// ---------- Cinemas ----------
export interface Cinema { id: string; name: string; address: string; hallCount: number; }
export async function listCinemas(): Promise<Cinema[]> {
  const { data } = await api.get<Cinema[]>('/cinemas');
  return data;
}
export async function getCinema(id: string): Promise<{ id: string; name: string; address: string; halls: { id: string; name: string; rowSizes: string; seatCount: number }[] }> {
  const { data } = await api.get(`/cinemas/${id}`);
  return data;
}
export async function createCinema(name: string, address: string): Promise<Cinema> {
  const { data } = await api.post<Cinema>('/cinemas', { name, address });
  return data;
}
export async function deleteCinema(id: string): Promise<void> {
  await api.delete(`/cinemas/${id}`);
}

// ---------- Halls ----------
export async function listHalls(cinemaId: string): Promise<{ id: string; cinemaId: string; name: string; rowSizes: string; seatCount: number }[]> {
  const { data } = await api.get(`/cinemas/${cinemaId}/halls`);
  return data;
}
export async function createHall(cinemaId: string, name: string, rowSizes: number[]): Promise<{ id: string; name: string; seatCount: number }> {
  const { data } = await api.post(`/cinemas/${cinemaId}/halls`, { name, rowSizes });
  return data;
}
export async function deleteHall(id: string): Promise<void> {
  await api.delete(`/halls/${id}`);
}

// ---------- Genres ----------
export interface Genre { id: string; name: string; movieCount: number; }
export async function listGenres(): Promise<Genre[]> {
  const { data } = await api.get<Genre[]>('/genres');
  return data;
}
export async function createGenre(name: string): Promise<{ id: string; name: string }> {
  const { data } = await api.post('/genres', { name });
  return data;
}
export async function deleteGenre(id: string): Promise<void> {
  await api.delete(`/genres/${id}`);
}

// ---------- Movies (admin) ----------
export interface AdminMovie {
  id: string; title: string; description: string; posterUrl: string;
  durationMinutes: number; releaseDate: string | null; genres: string[];
}
export async function createMovie(payload: {
  title?: string; description?: string; posterUrl?: string; durationMinutes?: number;
  releaseDate?: string | null; genres?: string[]; tmdbId?: number;
  availability: { cinemaId: string; availableFrom: string; availableUntil: string }[];
}): Promise<AdminMovie> {
  const { data } = await api.post<AdminMovie>('/movies', payload);
  return data;
}
export async function updateMovie(id: string, payload: Record<string, unknown>): Promise<AdminMovie> {
  const { data } = await api.put<AdminMovie>(`/movies/${id}`, payload);
  return data;
}
export async function deleteMovie(id: string): Promise<void> {
  await api.delete(`/movies/${id}`);
}
export async function searchTmdb(query: string): Promise<{ tmdbId: number; title: string; releaseDate: string | null; runtimeMinutes: number | null; posterUrl: string; genreIds: number[]; overview?: string | null }[]> {
  const { data } = await api.get('/movies/tmdb/search', { params: { query } });
  return data;
}

// ---------- Showtimes (admin) ----------
export interface Showtime {
  id: string; movieId: string; movieTitle: string; hallId: string; hallName: string;
  cinemaId: string; cinemaName: string; startTime: string; price: number; currency: string;
  isCancelled: boolean; cancelledAt: string | null;
}
export async function listShowtimes(movieId?: string, hallId?: string, date?: string): Promise<Showtime[]> {
  const { data } = await api.get<Showtime[]>('/showtimes', { params: { movieId, hallId, date } });
  return data;
}
export async function createShowtime(payload: { movieId: string; hallId: string; startTime: string; price: number; currency: string }): Promise<Showtime> {
  const { data } = await api.post<Showtime>('/showtimes', payload);
  return data;
}
export async function cancelShowtime(id: string): Promise<{ cancelledReservations: number; refundedPayments: number; notificationsQueued: number }> {
  const { data } = await api.post(`/showtimes/${id}/cancel`);
  return data;
}
export async function deleteShowtime(id: string): Promise<void> {
  await api.delete(`/showtimes/${id}`);
}

// ---------- Admin reservations ----------
export interface AdminReservation {
  id: string; userId: string; username: string; email: string;
  showtimeId: string; startTime: string; movieTitle: string;
  cinemaId: string; cinemaName: string; hallId: string; hallName: string;
  status: number; createdAt: string; expiresAt: string | null;
  totalPrice: number; currency: string;
  seats: { seatId: string; seatLabel: string; priceLocked: number; released: boolean }[];
}
export async function listAdminReservations(filters: { status?: number; userId?: string; showtimeId?: string; movieId?: string; date?: string } = {}): Promise<AdminReservation[]> {
  const { data } = await api.get<AdminReservation[]>('/admin/reservations', { params: filters });
  return data;
}

// ---------- Reports ----------
export interface CapacityItem {
  showtimeId: string; movieId: string; movieTitle: string;
  cinemaId: string; cinemaName: string; hallId: string; hallName: string;
  startTime: string; price: number; currency: string; isCancelled: boolean;
  capacity: number; reserved: number; available: number;
}
export async function reportCapacity(filters: { movieId?: string; hallId?: string; date?: string; from?: string; to?: string } = {}): Promise<CapacityItem[]> {
  const { data } = await api.get<CapacityItem[]>('/reports/capacity', { params: filters });
  return data;
}

export interface RevenueTotals { amount: number; currency: string; }
export interface RevenueItem { showtimeId: string; movieTitle: string; cinemaName: string; hallName: string; startTime: string; currency: string; confirmedSeats: number; revenue: number; }
export interface RevenueReport { totals: RevenueTotals[]; items: RevenueItem[]; }
export async function reportRevenue(from?: string, to?: string): Promise<RevenueReport> {
  const { data } = await api.get<RevenueReport>('/reports/revenue', { params: { from, to } });
  return data;
}

export interface FailedAttempt {
  id: string; userId: string; username: string; showtimeId: string; movieTitle: string;
  cinemaName: string; hallName: string; startTime: string; reason: string; seatLabels: string;
  attemptedAt: string; reservationId: string | null;
}
export async function reportFailedAttempts(filters: { from?: string; to?: string; reason?: number; showtimeId?: string; userId?: string; movieId?: string } = {}): Promise<FailedAttempt[]> {
  const { data } = await api.get<FailedAttempt[]>('/reports/failed-booking-attempts', { params: filters });
  return data;
}

// ---------- CSV export (Sprint 12) ----------
export async function downloadReportCsv(path: string, params: Record<string, unknown> = {}): Promise<string> {
  const { data } = await api.get<string>(path, { params: { ...params, format: 'csv' }, responseType: 'text' });
  return data;
}

// ---------- Admin seat map (Sprint 13 / U6) ----------
export interface SeatMapSeat {
  id: string;
  label: string;
  number: number;
  status: string; // Available | Held | Booked
  reservationId: string | null;
  username: string | null;
}
export interface SeatMapRow {
  rowLabel: string;
  seats: SeatMapSeat[];
}
export interface SeatMapResponse {
  showtimeId: string;
  hallId: string;
  capacity: number;
  rows: SeatMapRow[];
}
export async function getSeatMap(showtimeId: string): Promise<SeatMapResponse> {
  const { data } = await api.get<SeatMapResponse>(`/showtimes/${showtimeId}/seat-map`);
  return data;
}