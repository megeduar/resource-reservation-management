import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';

export function Layout() {
    const pathname = useLocation().pathname.replace(/\/$/, '');
    const bookingsActive = (pathname === '/bookings' || pathname.startsWith('/bookings/'))
        && pathname !== '/bookings/new';

    return (
        <>
            <a className="skip-link" href="#main">Ir al contenido</a>
            <header className="site-header">
                <div className="shell header-content">
                    <Link className="brand" to="/bookings">Reservas de recursos</Link>
                    <nav aria-label="Navegación principal">
                        <Link to="/bookings" aria-current={bookingsActive ? 'page' : undefined}>Reservas</Link>
                        <NavLink to="/bookings/new">Crear reserva</NavLink>
                    </nav>
                </div>
            </header>
            <main id="main" tabIndex={-1} className="shell main-content"><Outlet /></main>
        </>
    );
}
