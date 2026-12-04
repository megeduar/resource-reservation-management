import { Link } from 'react-router-dom';

export function NotFoundPage() {
    return (
        <section className="panel empty-page">
            <p className="muted">404</p>
            <h1>Página no encontrada</h1>
            <Link className="back-link" to="/bookings">Volver a reservas</Link>
        </section>
    );
}
