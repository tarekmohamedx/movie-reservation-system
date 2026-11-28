import api from './client';

export interface SeatInfo {
  seatId: string;
  label: string;
  isAvailable: boolean;
}

export interface SeatsResponse {
  showtimeId: string;
  hallId: string;
  capacity: number;
  available: number;
  seats: SeatInfo[];
}

export async function getSeats(showtimeId: string): Promise<SeatsResponse> {
  const { data } = await api.get<SeatsResponse>(`/showtimes/${showtimeId}/seats`);
  return data;
}