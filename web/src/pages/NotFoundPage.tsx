import { Link } from 'react-router-dom';

export function NotFoundPage() {
    return (
        <main className="mx-auto flex min-h-screen max-w-3xl flex-col justify-center px-6 py-16">
            <p className="mb-6 text-sm font-semibold uppercase tracking-widest text-teal-800">404</p>
            <h1 className="font-serif text-4xl leading-tight">Página no encontrada</h1>
            <Link
                to="/"
                className="mt-8 w-fit text-teal-800 underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
            >
                Volver al inicio
            </Link>
        </main>
    );
}
