// Seeds demo data (cinema, halls, movies, showtimes) through the public admin API.
// Needs Node 18+. Nothing is hard-coded: the admin password comes from the environment.
//
//   API_URL=https://yoursite.runasp.net ADMIN_USER=admin ADMIN_PASSWORD=... node scripts/seed-demo.mjs
//
// Optional: SEED_USE_TMDB=1 pulls title, poster, runtime and genres from TMDB (the API must
// have Tmdb__ApiKey set). Without it, movies are created with a fixed duration and no poster.
// Safe to re-run only on an empty database: it always creates new records.

const API = (process.env.API_URL ?? '').replace(/\/$/, '');
const USER = process.env.ADMIN_USER ?? 'admin';
const PASSWORD = process.env.ADMIN_PASSWORD;
const USE_TMDB = process.env.SEED_USE_TMDB === '1';
if (!API || !PASSWORD) {
  console.error('Set API_URL and ADMIN_PASSWORD (and optionally ADMIN_USER).');
  process.exit(1);
}

let token = '';
async function call(method, path, body) {
  const res = await fetch(API + path, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  const data = text ? JSON.parse(text) : null;
  if (!res.ok) throw new Error(`${method} ${path} -> ${res.status} ${text}`);
  return data;
}

const login = await call('POST', '/account/login', { usernameOrEmail: USER, password: PASSWORD });
token = login.token;
console.log('Logged in as', login.user.username);

const cinema = await call('POST', '/cinemas', { name: 'Grand Cinema', address: 'Cairo, Egypt' });
console.log('Cinema', cinema.id);

// One hall per movie, so showtimes never overlap (movie + 25 min break must fit in the gap).
const movies = [
  { tmdbId: 550, title: 'Fight Club', durationMinutes: 139, genres: ['Drama'] },
  { tmdbId: 155, title: 'The Dark Knight', durationMinutes: 152, genres: ['Action', 'Crime'] },
  { tmdbId: 157336, title: 'Interstellar', durationMinutes: 169, genres: ['Science Fiction', 'Drama'] },
  { tmdbId: 27205, title: 'Inception', durationMinutes: 148, genres: ['Action', 'Science Fiction'] },
];

const from = new Date(Date.now() - 24 * 3600 * 1000).toISOString();
const until = new Date(Date.now() + 60 * 24 * 3600 * 1000).toISOString();
const slotsUtc = [[10, 0], [13, 30], [17, 0], [20, 30]]; // 3.5 h apart

let n = 1;
for (const m of movies) {
  const hall = await call('POST', `/cinemas/${cinema.id}/halls`, { name: `Hall ${n}`, rows: 8, seatsPerRow: 10 });
  const payload = USE_TMDB
    ? { tmdbId: m.tmdbId }
    : { title: m.title, description: `${m.title} (demo data)`, durationMinutes: m.durationMinutes, genres: m.genres };
  payload.availability = [{ cinemaId: cinema.id, availableFrom: from, availableUntil: until }];
  const movie = await call('POST', '/movies', payload);
  console.log('Movie', movie.title ?? m.title);

  for (let day = 0; day < 7; day++) {
    for (const [h, min] of slotsUtc) {
      const start = new Date();
      start.setUTCDate(start.getUTCDate() + day);
      start.setUTCHours(h, min, 0, 0);
      if (start.getTime() < Date.now()) continue;
      await call('POST', '/showtimes', {
        movieId: movie.id, hallId: hall.id, startTime: start.toISOString(), price: 120, currency: 'EGP',
      });
    }
  }
  n++;
}
console.log('Done. Open the site and check the movies page.');
