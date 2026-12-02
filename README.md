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
  Bookings.Infrastructure/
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
| Aplicación | MediatR, FluentValidation |
| Persistencia | PostgreSQL 16, EF Core y Npgsql |
| Mensajería | RabbitMQ.Client |
| Documentación API | Swagger / OpenAPI |
| Tests backend | xUnit, WebApplicationFactory |
| Frontend | React 18, TypeScript estricto, Vite, Tailwind CSS |
| Navegación y datos | React Router, TanStack Query |
| Formularios | React Hook Form, Zod |
| Tests frontend | Vitest, Testing Library, jsdom |

## Lanzar el backend

Requisitos: SDK de .NET 8 y Docker Compose. Desde la raíz:

```bash
docker compose up -d postgres
dotnet restore Bookings.sln
dotnet run --project src/Bookings.Api --launch-profile http
```

- Swagger: http://localhost:5080/swagger
- Health: http://localhost:5080/health

PostgreSQL: `localhost:5432`, base `bookings` y usuario/contraseña local
`bookings`. Las conexiones están preparadas en los `appsettings.json`;
el DbContext y las migraciones se añadirán con la persistencia.

Worker:

```bash
dotnet run --project src/Bookings.Notifications.Worker
```

Tests del dominio:

```bash
dotnet test tests/Bookings.Domain.Tests/Bookings.Domain.Tests.csproj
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
