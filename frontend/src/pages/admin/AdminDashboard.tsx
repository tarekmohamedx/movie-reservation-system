import { Link } from 'react-router-dom';
import { PageHeader, SectionHeader } from '../../components/ui';

const sections = [
  { to: '/admin/genres', title: 'Genres', description: 'Create and remove movie genres.' },
  { to: '/admin/cinemas', title: 'Cinemas', description: 'Locations and their halls.' },
  { to: '/admin/halls', title: 'Halls', description: 'Seat layouts per cinema.' },
  { to: '/admin/movies', title: 'Movies', description: 'Add movies and set availability.' },
  { to: '/admin/showtimes', title: 'Showtimes', description: 'Schedule, cancel and delete showtimes.' },
  { to: '/admin/reservations', title: 'Reservations', description: 'All reservations across users.' },
  { to: '/admin/payments', title: 'Payments', description: 'Refunds and payment disputes.' },
  { to: '/admin/reports', title: 'Reports', description: 'Capacity, revenue and failed attempts.' },
];

export function AdminDashboard() {
  return (
    <div className="page">
      <PageHeader
        eyebrow="Control room"
        title="Admin dashboard"
        subtitle="Manage the catalogue, schedule, bookings and reports from one place."
      />
      <SectionHeader title="Manage" hint="Choose a section" />
      <div className="movie-grid">
        {sections.map((s) => (
          <Link key={s.to} to={s.to} className="card" style={{ textDecoration: 'none' }}>
            <h2 className="card-title">{s.title}</h2>
            <p className="muted" style={{ marginTop: 8 }}>{s.description}</p>
          </Link>
        ))}
      </div>
    </div>
  );
}
