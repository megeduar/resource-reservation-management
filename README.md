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
  Bookings.Contracts/
  Bookings.Notifications.Worker/
web/
  src/
    app/
    pages/
    test/
tests/
  Bookings.Domain.Tests/
  Bookings.Application.Tests/
  Bookings.Api.IntegrationTests/
  Bookings.Infrastructure.IntegrationTests/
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
| Aplicación | CQRS con MediatR, FluentValidation y logging con correlación |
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
```

## Lanzar el frontend

Requisito: Node 24:

```bash
cd web
npm ci
npm run dev
```

Frontend: http://localhost:5173

URL de API configurable mediante `VITE_API_BASE_URL` en `web/.env.local`
(ver `web/.env.example`).
