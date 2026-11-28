import api from './client';

export interface AuthUser {
  id: string;
  username: string;
  email: string;
  role: string;
}

export interface LoginResponse {
  token: string;
  user: AuthUser;
}

export async function signup(username: string, email: string, password: string): Promise<AuthUser> {
  const { data } = await api.post<AuthUser>('/account/signup', { username, email, password });
  return data;
}

export async function login(usernameOrEmail: string, password: string): Promise<LoginResponse> {
  const { data } = await api.post<LoginResponse>('/account/login', { usernameOrEmail, password });
  return data;
}