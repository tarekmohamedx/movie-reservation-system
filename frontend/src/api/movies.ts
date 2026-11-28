import api from './client';

export interface MovieAvailability {
  cinemaId: string;
  cinema: string;
  availableFrom: string;
  availableUntil: string;
}

export interface ShowtimeSummary {
  id: string;
  startTime: string;
  price: number;
  currency: string;
  hallId: string;
  hallName: string;
  cinemaId: string;
  cinemaName: string;
  isCancelled: boolean;
}

export interface Movie {
  id: string;
  title: string;
  description: string;
  posterUrl: string;
  durationMinutes: number;
  releaseDate: string | null;
  genres: string[];
  availability: MovieAvailability[];
  showtimes?: ShowtimeSummary[];
}

export async function listMovies(date?: string): Promise<Movie[]> {
  const { data } = await api.get<Movie[]>('/movies', { params: date ? { date } : {} });
  return data;
}

export async function getMovie(id: string): Promise<Movie> {
  const { data } = await api.get<Movie>(`/movies/${id}`);
  return data;
}