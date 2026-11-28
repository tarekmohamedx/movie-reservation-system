import api from './client';

export interface ReservationSeat {
  seatId: string;
  seatLabel: string;
  priceLocked: number;
  released: boolean;
}

export interface Reservation {
  id: string;
  showtimeId: string;
  startTime: string;
  movieTitle: string;
  cinemaId: string;
  cinemaName: string;
  hallId: string;
  hallName: string;
  status: number; // 0 Pending 1 Confirmed 2 Cancelled 3 Expired 4 ShowtimeCancelled
  createdAt: string;
  expiresAt: string | null;
  totalPrice: number;
  currency: string;
  seats: ReservationSeat[];
}

export async function listReservations(status?: number): Promise<Reservation[]> {
  const { data } = await api.get<Reservation[]>('/reservations', { params: status !== undefined ? { status } : {} });
  return data;
}

export async function createReservation(showtimeId: string, seatIds: string[]): Promise<Reservation> {
  const { data } = await api.post<Reservation>('/reservations', { showtimeId, seatIds });
  return data;
}

export async function cancelReservation(id: string): Promise<void> {
  await api.delete(`/reservations/${id}`);
}

export const STATUS_LABELS: Record<number, string> = {
  0: 'Pending',
  1: 'Confirmed',
  2: 'Cancelled',
  3: 'Expired',
  4: 'Showtime cancelled',
};