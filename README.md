# Resource Reservation Management

## Evaluación: un solo comando

Solo necesitas Docker con Compose v2 arrancado. Desde la raíz del repositorio:

```bash
docker compose up -d --build --wait
```

 Construye y levanta Frontend, API, Worker de notificaciones, PostgreSQL, RabbitMQ,  
Realtime (Hub SignalR), Jaeger y pgAdmin. Las migraciones se aplican automáticamente. La primera ejecución
puede tardar varios minutos mientras descarga las imágenes y compila.

| Servicio | URL / acceso |
| --- | --- |
| Frontend | http://localhost:5173 |
| Swagger (API) | http://localhost:5080/swagger |
| Estado de API y dependencias | http://localhost:5080/health |
| Realtime / Hub SignalR | http://localhost:5081/health · `http://localhost:5081/hubs/bookings` |
| RabbitMQ Management | http://localhost:15672 · `guest` / `guest` |
| Jaeger (trazas) | http://localhost:16686 |
| pgAdmin (administración de PostgreSQL) | http://localhost:5050 · `admin@example.com` / `admin` |
| PostgreSQL (cliente SQL) | `localhost:5433` · base, usuario y contraseña: `bookings` |

En pgAdmin ya aparece el servidor **Bookings (Docker)**; al abrirlo, introduce
la contraseña `bookings`. En Jaeger, confirma o cancela una reserva y busca
el servicio `Bookings.Api` para ver la traza hasta el worker.
Las credenciales incluidas son para esta demo local.

Opcional: cargar reservas de ejemplo y consultar logs:

```bash
docker compose run --rm seed
docker compose logs -f api worker realtime
```

Para detener todo conservando los datos:

```bash
docker compose down
```

## Estructura

```text
src/
  Bookings.Domain/                 Agregado, Value Objects, State y Specification
  Bookings.Application/
  Bookings.Infrastructure/
  Bookings.Api/
  Bookings.Contracts/
  Bookings.Observability/          Instrumentación compartida y propagación W3C
  Bookings.Notifications.Worker/
  Bookings.Realtime/               Hub SignalR y consumidor de eventos de reservas
web/src/
  app/ components/ features/bookings/ lib/ pages/ test/
web/e2e/                         Flujo E2E con Playwright
tests/
  Bookings.ArchitectureTests/      Reglas de dependencia entre capas
scripts/                        Seed y ejecución E2E
.github/workflows/ci.yml
docker-compose.yml
docker-compose.e2e.yml
NuGet.Config
```

`features/bookings` agrupa el negocio, `components` la UI compartida y `lib`
el cliente HTTP, los errores y las fechas.

## Tecnologías

| Área | Stack |
| --- | --- |
| Backend | .NET 8, C# 12, ASP.NET Core, FluentValidation |
| Aplicación | DDD, CQRS y MediatR 12.4.1 (Apache-2.0) |
| Persistencia y eventos | PostgreSQL 16, EF Core/Npgsql, RabbitMQ.Client |
| Frontend | React 18, TypeScript strict, Vite, Tailwind CSS, SignalR |
| Navegación, datos y formularios | React Router, TanStack Query, React Hook Form y Zod |
| Observabilidad | OpenTelemetry, OTLP y Jaeger opcional |
| Tests | xUnit, NetArchTest, WebApplicationFactory, Testcontainers; Vitest, Testing Library y Playwright |

React facilita la composición y el tipado. El servidor es la fuente de verdad:
las acciones actualizan el cliente cuando la API confirma el cambio.

## Desarrollo local (opcional)

Requisitos: SDK de .NET 8, Node 24.15+ y Docker con Compose v2 arrancado.
Colima en macOS, ejecutar primero `colima start`.

Si tenías la demo Docker levantada, ejecuta `docker compose down` antes de usar
los mismos puertos en desarrollo. Comandos desde la raíz, salvo el frontal.
**API — terminal 1:**

```bash
docker compose up -d --wait postgres rabbitmq
dotnet restore Bookings.sln
dotnet run --project src/Bookings.Api --launch-profile http
```

**Worker — terminal 2:**

```bash
dotnet run --project src/Bookings.Notifications.Worker
```

**Realtime — terminal 3:**

```bash
dotnet run --project src/Bookings.Realtime
```

**Frontend — terminal 4:**

```bash
cd web
npm ci
npm run dev
```

Con nvm, ejecutar `nvm install` y `nvm use` dentro de `web/` antes de `npm ci`.
Migraciones en Development, activado por el perfil `http`;
Worker aplica las suyas en el arranque.

Frontend, Swagger, RabbitMQ y PostgreSQL usan las mismas direcciones de la tabla
de evaluación.

### Configuración y API

En los `appsettings.json`: `ConnectionStrings:Bookings` (API),
`ConnectionStrings:Notifications` (Worker) y `RabbitMq:ConnectionString` (API, Worker y Realtime).
Las variables .NET sustituyen `:` por `__`.

El frontal usa `VITE_API_BASE_URL` y `VITE_REALTIME_HUB_URL` en
`web/.env.local` (ver `web/.env.example`); CORS se configura mediante
`Cors:AllowedOrigins` en API y Realtime.

| Método | Endpoint | Resultado |
| --- | --- | --- |
| POST | `/api/bookings` | 201 y Location |
| GET | `/api/bookings` | items, page, pageSize y totalCount |
| GET | `/api/bookings/{id}` | Detalle o 404 |
| POST | `/api/bookings/{id}/confirm` | 200; 409 por solape; 422 por transición inválida |
| POST | `/api/bookings/{id}/cancel` | 200; 409 por concurrencia; 422 por transición inválida |

Listado: `resourceId` busca coincidencias parciales sin distinguir mayúsculas;
`from`/`to` filtran intervalos que intersectan. Admite `page`, `pageSize`
(máximo 100) y `sort`: `start`, `end`, `createdAt` o sus variantes con `-`.

Fechas: ISO 8601 con offset, persistidas en UTC y mostradas en hora local.
Los errores usan ProblemDetails con `code` y `errors` por campo en validación.
`X-Correlation-Id` llega a eventos y logs del Worker.
`/health` comprueba PostgreSQL y RabbitMQ y devuelve 503 si alguno falla.

Rutas SPA: `/bookings`, `/bookings/new` y `/bookings/:id`.
Filtros, orden y paginación se conservan en la URL.

### Actualización en tiempo real (SignalR)

El listado y el detalle se actualizan automáticamente tras confirmar o cancelar
una reserva desde otra sesión. El flujo es:
API → reserva + Outbox → commit → despertar publicador → RabbitMQ → Realtime → SignalR → frontend.

## Datos de ejemplo

Docker arrancada:

```bash
docker compose run --rm seed
```

O con API y Worker en desarrollo local, desde la raíz:

```bash
node scripts/seed.mjs
```

Crea un recurso `Sala Demo <sufijo>` nuevo y estas reservas para mañana, en UTC:

| Reserva | Horario | Estado inicial |
| --- | --- | --- |
| Confirmada | 10:00–11:00 | Confirmed |
| Solapada | 10:30–11:30 | Pending |
| Adyacente | 11:00–12:00 | Pending |

Buscar `Sala Demo` en la UI: confirmar la solapada devuelve 409 y conserva Pending;
la adyacente puede confirmarse. El Worker registra la primera notificación.

## Arquitectura y eventos

El porqué de las decisiones principales está en los ADR:
[validación](docs/adr/001-validation.md), [MediatR](docs/adr/002-mediator.md),
[concurrencia](docs/adr/003-booking-concurrency.md),
[Outbox y eventos](docs/adr/004-outbox-publication.md) y
[tabla genérica](docs/adr/005-generic-table.md).

```mermaid
flowchart LR
    Web["React / Vite"] -->|HTTP| API["Bookings.Api"]
    API --> App["Bookings.Application"]
    API --> Infra["Bookings.Infrastructure"]
    App --> Domain["Bookings.Domain"]
    Infra -. implementa puertos .-> App
    Infra --> PG["PostgreSQL: booking / notifications"]
    Infra --> MQ["RabbitMQ"]
    Infra -. contratos V1 .-> Contracts["Bookings.Contracts"]
    MQ --> Worker["Notifications.Worker"]
    Worker -. contratos V1 .-> Contracts
    Worker --> PG
    MQ --> Realtime["Bookings.Realtime"]
    Realtime -->|SignalR| Web
```

Domain no depende de infraestructura; Application solo referencia Domain.
El Worker referencia Contracts y Observability; esta última comparte configuración
y propagación de trazas con API e Infrastructure.

Unit of Work guarda reserva y Outbox en una transacción y despierta al publicador
después del commit. Este lee pendientes con `FOR UPDATE SKIP LOCKED` y los marca
tras el publisher confirm. Un sondeo de recuperación de 2 s cubre avisos perdidos.
Reintenta con espera exponencial hasta 60 s; la API puede confirmar con el broker caído.

La entrega es al menos una vez. El Worker deduplica por `EventId` único en
`notifications.notifications` y envía el ACK después de persistir.

```mermaid
sequenceDiagram
    participant UI as React
    participant API as API / Application
    participant DB as PostgreSQL
    participant Pub as Publicador Outbox
    participant MQ as RabbitMQ
    participant W as Worker
    participant RT as Realtime
    UI->>API: POST /api/bookings/{id}/confirm
    API->>API: ConfirmBookingCommand y Booking.Confirm()
    API->>API: Handler: BookingConfirmed a BookingConfirmedV1
    API->>DB: Unit of Work: reserva + Outbox, commit único
    API-->>Pub: Aviso local tras commit
    API-->>UI: 200 Confirmed
    Pub->>DB: Leer pendientes con bloqueo
    Pub->>MQ: Publicar evento persistente
    par Publicador
        MQ-->>Pub: Publisher confirm
        Pub->>DB: Marcar procesado y commit
    and Notificaciones
        MQ->>W: BookingConfirmedV1
        W->>DB: Insertar notificación o detectar duplicado
        DB-->>W: Resultado persistido
        W->>W: Log solo si es nueva
        W-->>MQ: ACK
    and Tiempo real
        MQ->>RT: Copia de BookingConfirmedV1 en su propia cola
        RT-->>UI: SignalR BookingChanged (aviso mínimo)
        RT-->>MQ: ACK
        UI->>API: Refrescar listado y detalle afectados
    end
```

La cancelación sigue el mismo flujo con `BookingCancelledV1`.

### Topología de RabbitMQ

| Elemento | Tipo / binding |
| --- | --- |
| `bookings.events` | Exchange topic |
| `bookings.notifications` | Cola; `booking.confirmed.v1` y `booking.cancelled.v1` |
| `bookings.events.dlx` | Exchange direct para rechazos |
| `bookings.notifications.dlq` | Cola de error; `bookings.notifications.failed` |
| `bookings.realtime` | Cola durable; `booking.confirmed.v1` y `booking.cancelled.v1` |
| `bookings.realtime.dlq` | Cola de error de Realtime; `bookings.realtime.failed` |

Exchanges y colas son durables; los mensajes son persistentes.
La publicación usa mandatory y publisher confirms.

### Trazas distribuidas

La demo Docker ya envía las trazas de API, Worker y Realtime a Jaeger. Para desarrollo local:

```bash
docker compose up -d --wait jaeger

# En las terminales de API, Worker y Realtime, antes de arrancarlos:
export OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
export OTEL_EXPORTER_OTLP_PROTOCOL=grpc
```

Arrancar o reiniciar API, Worker y Realtime con las variables en sus terminales.
Confirmar una reserva y buscar el servicio `Bookings.Api` en 
[Jaeger](http://localhost:16686): la traza contiene la petición HTTP,
la publicación en RabbitMQ y los consumos independientes en
`Bookings.Notifications.Worker` y `Bookings.Realtime`.

## Tests

Con Docker arrancado y las dependencias instaladas, desde la raíz:

```bash
dotnet test Bookings.sln -m:1
npm --prefix web test
npm --prefix web run build
```
`-m:1` limita el consumo de recursos. Los tests de arquitectura se ejecutan sin Docker:

```bash
dotnet test tests/Bookings.ArchitectureTests
```

Verifican Domain y Contracts limitados a la BCL; Application solo hacia Domain;
Observability sin dependencias de negocio; Infrastructure sin API/Worker;
y Worker y Realtime solo hacia Contracts/Observability entre nuestros proyectos;
el Worker no depende de ASP.NET Core y Realtime no depende de persistencia.

Si Testcontainers no detecta Docker con Colima:

```bash
export DOCKER_HOST="unix://${HOME}/.colima/default/docker.sock"
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
```

### E2E y CI

```bash
cd web
npx playwright install chromium
npm run test:e2e
```
Informe con `npm run test:e2e:report` desde `web/`.

El E2E arranca API, Realtime y frontend con el Worker apagado y configura el
sondeo de recuperación de la API a 120 s. Comprueba que listado y detalle se
actualizan por el despertar tras commit, sin esperar ese intervalo.

GitHub Actions ejecuta build, tests de backend/frontend y E2E en cada PR y push
a `main` o `develop`.

Los informes descargables de los tests se conservan **1 día** por defecto.
Para cambiarlo sin editar el workflow, crear la variable de repositorio
`CI_ARTIFACT_RETENTION_DAYS` en **Settings → Secrets and variables → Actions →
Variables**, con un número entero de días (por ejemplo, `3`). También se puede
configurar con GitHub CLI en el repositorio que se vaya a evaluar:

```bash
gh variable set CI_ARTIFACT_RETENTION_DAYS --body "3"
```
