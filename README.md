# Resource Reservation Management

## Estructura

```text
src/
  Bookings.Domain/
    Common/
    Bookings/
      Events/
      Rules/
      Specifications/
      States/
  Bookings.Application/
    Abstractions/
    Behaviors/
    Bookings/
      Commands/
      Queries/
      Models/
    DomainEvents/
  Bookings.Infrastructure/
    Persistence/
      Migrations/
    Messaging/
      Outbox/
      RabbitMq/
  Bookings.Api/
    Contracts/
    Endpoints/
    Errors/
    Extensions/
    HealthChecks/
    Serialization/
  Bookings.Contracts/
  Bookings.Notifications.Worker/
    Messaging/
    Persistence/
      Migrations/
web/
  src/
    app/
    components/
    features/bookings/
      components/
    lib/
    pages/
    test/
tests/
  Bookings.Domain.Tests/
  Bookings.Application.Tests/
  Bookings.Api.IntegrationTests/
  Bookings.Infrastructure.IntegrationTests/
  Bookings.Notifications.Worker.IntegrationTests/
docker-compose.yml
```

### Relaciones del backend

| Proyecto | Referencias |
| --- | --- |
| Domain | Ninguna |
| Application | Domain |
| Infrastructure | Application, Contracts |
| Api | Application, Infrastructure |
| Contracts | Ninguna |
| Notifications.Worker | Contracts |

`Domain/Common` incluye `Entity<TId>`, `AggregateRoot<TId>`, `IAggregateRoot`,
`ValueObject`, `IDomainEvent`, `DomainEvent`, `IBusinessRule` y `DomainException`.
`Entity.CheckRule` comprueba la regla y lanza `DomainException` si se incumple.


## Tecnologías

| Área | Stack |
| --- | --- |
| Backend | .NET 8, C# 12, ASP.NET Core Web API |
| Aplicación | CQRS, FluentValidation, Logging con correlación |
| Persistencia | PostgreSQL 16, EF Core y Npgsql |
| Mensajería | RabbitMQ.Client |
| Documentación API | Swagger / OpenAPI |
| Tests backend | xUnit, WebApplicationFactory, Testcontainers |
| Frontend | React 18, TypeScript estricto, Vite, Tailwind CSS |
| Navegación y datos | React Router, TanStack Query |
| Formularios | React Hook Form, Zod |
| Tests frontend | Vitest, Testing Library, jsdom |

## Lanzar el backend

Requisitos: SDK de .NET 8, Docker Compose y Colima en macOS. Desde la raíz:

```bash
colima start
docker compose up -d --wait
dotnet restore Bookings.sln
dotnet run --project src/Bookings.Api --launch-profile http
```

- Swagger: http://localhost:5080/swagger
- Health (PostgreSQL y RabbitMQ): http://localhost:5080/health
- RabbitMQ Management: http://localhost:15672 (guest / guest)

| Método | Endpoint | Respuesta |
| --- | --- | --- |
| POST | `/api/bookings` | 201 y cabecera Location |
| GET | `/api/bookings` | 200 con items, page, pageSize y totalCount |
| GET | `/api/bookings/{id}` | 200 o 404 |
| POST | `/api/bookings/{id}/confirm` | 200, 404, 409 o 422 |
| POST | `/api/bookings/{id}/cancel` | 200, 404, 409 o 422 |

Listado: `resourceId`, `from`, `to`, `page`, `pageSize` y `sort`.
El recurso se busca por coincidencia parcial, sin distinguir mayúsculas y minúsculas.
Orden: `start`, `-start`, `end`, `-end`, `createdAt`, `-createdAt`.
Las fechas requieren ISO 8601 con offset, por ejemplo `2030-01-15T10:00:00+02:00`.
Los errores usan ProblemDetails con `code` y, en validación, `errors` por campo.
`X-Correlation-Id` se propaga en petición, respuesta y eventos.
CORS se configura mediante `Cors:AllowedOrigins`.

PostgreSQL: `localhost:5433`, base `bookings` y usuario/contraseña local `bookings`.
La API aplica las migraciones automáticamente en Development.

Aplicar migraciones manualmente:

```bash
dotnet tool restore
dotnet ef database update --project src/Bookings.Infrastructure
```

Worker:

```bash
dotnet run --project src/Bookings.Notifications.Worker
```

Aplica sus migraciones al arrancar. Guarda las notificaciones en
`notifications.notifications` y deduplica por `EventId`. Configurado 3 intentos
(con esperas de 1 y 2 segundos); rechazo de mensaje hacia la DLQ.
Configuración: `ConnectionStrings:Notifications` y `RabbitMq` en su `appsettings.json`.

Topología: `bookings.events` (topic) → `bookings.notifications`, bindings
`booking.confirmed.v1` y `booking.cancelled.v1`. Rechazos pasan por
`bookings.events.dlx` (direct), key `bookings.notifications.failed`,
to `bookings.notifications.dlq`.

Tests del dominio y Application:

```bash
dotnet test tests/Bookings.Domain.Tests/Bookings.Domain.Tests.csproj
dotnet test tests/Bookings.Application.Tests/Bookings.Application.Tests.csproj
```

Test de Integración:

```bash
export DOCKER_HOST="unix://${HOME}/.colima/default/docker.sock"
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
dotnet test tests/Bookings.Infrastructure.IntegrationTests/Bookings.Infrastructure.IntegrationTests.csproj
dotnet test tests/Bookings.Api.IntegrationTests/Bookings.Api.IntegrationTests.csproj
dotnet test tests/Bookings.Notifications.Worker.IntegrationTests/Bookings.Notifications.Worker.IntegrationTests.csproj
```

## Lanzar el frontend

Requisito: Node 24 (`web/.nvmrc`). Con nvm, ejecuta `nvm use` dentro de `web/`:

```bash
cd web
npm ci
npm run dev
```

Frontend: http://localhost:5173

URL de API configurable mediante `VITE_API_BASE_URL` en `web/.env.local`
(ver `web/.env.example`).

Rutas: `/bookings`, `/bookings/new` y `/bookings/:id`.
Filtros, orden y paginación se conservan en la URL.

`features/bookings` agrupa tipos, cliente, hooks y componentes de reservas.
`lib` centraliza HTTP, ProblemDetails y fechas; `components` contiene las piezas
reutilizables. TanStack Query gestiona la caché; React Hook Form y Zod validan el alta.

Tests y build del frontend (dentro de `web/`):

```bash
npm test
npm run build
```
